"""Run guarded native source fixtures and the real copied-save Continue/close route."""
import argparse
import base64
from contextlib import closing, contextmanager
import hashlib
import io
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import signal
import sqlite3
import stat
import subprocess
import sys
import tarfile
import tempfile
import time
import uuid
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[2]
SCRIPT = "res://tools/v004/a6/native-save.gd"
MARKER = ".fronglet-a6-fixture"
PROBED = "FRONGLET_A6_PATH_PROBED"
VERIFIED = "FRONGLET_A6_USER_DIR_VERIFIED"
MAIN = "FRONGLET_A6_MAIN_STARTED"
BUILD_FLAGS = ["-m:1", "-nr:false", "-p:BuildInParallel=false"]
CONFIG = tuple("config/" + p for p in (
    "world.json", "Models/ground.json", "Models/sun.json", "Presets/genesis.json",
    "Species/ground.json", "Species/sun.json",
))
INPUTS = ("project.godot", "Main.tscn", "Fronglet.csproj", "src", "assets", "art-src", "tests", "tools", *CONFIG)


class FixtureError(RuntimeError):
    """Fixed, safe-to-share message; never include command output or machine paths."""


def need(condition, message):
    if not condition:
        raise FixtureError(message)


def digest(path):
    with path.open("rb") as file:
        return hashlib.file_digest(file, "sha256").hexdigest() if hasattr(hashlib, "file_digest") else _sha(file)


def _sha(file):
    sha = hashlib.sha256()
    for block in iter(lambda: file.read(128 * 1024), b""):
        sha.update(block)
    return sha.hexdigest()


def write_json(path, payload):
    path.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")


def linked(path):
    info = path.lstat()
    return stat.S_ISLNK(info.st_mode) or bool(getattr(info, "st_file_attributes", 0) & 0x400)  # Windows reparse point


def checked_root(raw_user, raw_data, slug):
    """Accept only a physical, existing direct child of the Godot-reported data directory."""
    need(isinstance(raw_user, str) and isinstance(raw_data, str), "Invalid Godot path proof.")
    user, data = Path(raw_user), Path(raw_data)
    need(user.is_absolute() and data.is_absolute() and user.name == slug,
         "Godot did not resolve the unique test directory.")
    need(user.parent.resolve(strict=True) == data.resolve(strict=True)
         and ".." not in user.parts and not linked(user) and user.is_dir()
         and user.resolve(strict=True) == data.resolve(strict=True) / slug,
         "Godot test directory is not a real child of its data directory.")
    return user


def project_files(source, commit, dest):
    """Stage only pinned Git blobs; do not copy any working source, config or build cache."""
    raw = subprocess.check_output(["git", "archive", "--format=tar", commit, "--", *INPUTS],
                                  cwd=source, stderr=subprocess.PIPE)
    seen = set()
    with tarfile.open(fileobj=io.BytesIO(raw), mode="r:") as archive:
        for item in archive:
            posix = PurePosixPath(item.name)
            need(posix.parts and not posix.is_absolute()
                 and not any(p in (".", "..") or "\\" in p or ":" in p for p in posix.parts),
                 "Unsafe path in committed native fixture projection.")
            if item.isdir():
                continue
            need(item.isfile() and item.name.casefold() not in seen,
                 "Unexpected linked/duplicate input in committed native fixture projection.")
            seen.add(item.name.casefold())
            file = dest.joinpath(*posix.parts)
            file.parent.mkdir(parents=True, exist_ok=True)
            with archive.extractfile(item) as f, file.open("xb") as target:
                shutil.copyfileobj(f, target)
    need((dest / "tools/v004/a6/native-save.gd").is_file() and all((dest / p).is_file() for p in CONFIG),
         "Committed fixture script or shipped config is missing.")


def configure_project(project, slug):
    path = project / "project.godot"
    source = path.read_bytes()
    text = source.decode("utf-8")
    version = re.findall(r'(?m)^config/version="([0-9.]+)"\r?$', text)
    need(len(version) == 1 and not re.search(r"(?m)^\s*\[\s*autoload\s*\]", text),
         "Unexpected project version or automatic script startup in source.")
    # Defense in depth: if the override is absent/ignored/malformed, the copied
    # project still cannot start the real Main or select ordinary Fronglet user://.
    fallback, names = re.subn(r'(?m)^config/name="Fronglet"\r?$', f'config/name="FgtBase-{slug[8:]}"', text)
    fallback, scenes = re.subn(r'(?m)^run/main_scene="res://Main\.tscn"\r?\n', "", fallback)
    need(names == scenes == 1 and not re.search(r"(?m)^\s*(run/main_scene|config/(use_custom_user_dir|custom_user_dir_name))\s*=", fallback),
         "Unexpected project settings for a disposable launch.")
    content = fallback.encode("utf-8")
    with (project / "override.cfg").open("xb") as f:
        settings = f'[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name="{slug}"\n'.encode("ascii")
        f.write(settings)
    path.write_bytes(content)  # Staged copy only.
    return version[0], content, settings


def safe_out(out, source):
    out = out.resolve()
    need(not out.is_relative_to(source.resolve()), "Use a fresh --out directory outside the source checkout.")
    out.mkdir(parents=True, exist_ok=False)
    return out


class NativeFixture:
    def __init__(self, source=PROJECT, *, scratch=None, timeout=300):
        self.source = source.resolve()
        self.timeout = timeout
        self.scratch = scratch.resolve(strict=True) if scratch else None
        need(not self.scratch or (self.scratch.is_dir() and not self.scratch.is_relative_to(self.source)),
             "Use an existing --scratch directory outside the source checkout.")
        self.checks = []
        self.proof_ok = False
        self.staged = False
        self.configured = False
        self.user = None
        self.user_cleanup = "not-claimed"
        self.scratch_cleanup = "not-created"
        self.slug = "FgtTest-" + uuid.uuid4().hex[:24]

    def __enter__(self):
        # The Windows system Known Folder is not derived from this environment.
        # These values isolate other cooperative libraries, editor caches and seed temp files.
        self.temp = tempfile.TemporaryDirectory(prefix="fgt-", dir=self.scratch)
        self.root = Path(self.temp.name).resolve()
        self.project = self.root / "p"
        self.logdir = self.root / "logs"
        self.logdir.mkdir()
        self.env = {k: v for k, v in os.environ.items() if not k.upper().startswith(("FRONGLET_", "LLAMA_"))}
        for variable, leaf in {
            "XDG_DATA_HOME": "d", "XDG_CONFIG_HOME": "c", "XDG_STATE_HOME": "s", "XDG_CACHE_HOME": "h",
            "APPDATA": "a", "LOCALAPPDATA": "l", "TEMP": "t", "TMP": "t", "TMPDIR": "t",
        }.items():
            path = self.root / leaf
            path.mkdir(exist_ok=True)
            self.env[variable] = str(path)
        self.env.update(DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", MSBUILDDISABLENODEREUSE="1",
                        DOTNET_CLI_HOME=str(self.root / "dotnet"), NUGET_PACKAGES=str(self.root / "nuget"),
                        DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1", DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER="1")
        for key in list(self.env):
            if key.casefold() == "restoreconfigfile":
                self.env.pop(key)
        self.scratch_cleanup = "pending"
        return self

    def __exit__(self, *_):
        try:
            if self.user is not None:
                # Never remove an unclaimed, replaced, redirected or normal Fronglet directory.
                self.verify_owned()
                shutil.rmtree(self.user)
                self.user_cleanup = "removed-owned-test-directory"
        except (FixtureError, OSError):
            self.user_cleanup = "refused-or-failed-cleanup"
        finally:
            try:
                self.temp.cleanup()
                self.scratch_cleanup = "removed"
            except OSError:
                self.scratch_cleanup = "failed"

    def stage(self, commit):
        self.project.mkdir()
        project_files(self.source, commit, self.project)
        self.staged = True
        self.configure()

    def configure(self):
        self.version, self.project_bytes, self.override_bytes = configure_project(self.project, self.slug)
        self.guard_hash = digest(self.project / SCRIPT.removeprefix("res://"))
        self.configured = True
        self.env.update(FRONGLET_A6_ROOT=str(self.root), FRONGLET_A6_PROJECT=str(self.project),
                        FRONGLET_A6_SLUG=self.slug, FRONGLET_A6_VERSION=self.version)

    def verify_project(self):
        for path, want in ((self.project / "project.godot", self.project_bytes),
                           (self.project / "override.cfg", self.override_bytes)):
            need(path.is_file() and not linked(path) and path.read_bytes() == want,
                 "Disposable project settings changed; no new native launch was started.")
        guard = self.project / SCRIPT.removeprefix("res://")
        need(guard.is_file() and not linked(guard) and digest(guard) == self.guard_hash,
             "Disposable native guard changed; no new native launch was started.")

    def verify_owned(self):
        need(self.user is not None and checked_root(str(self.user), self.data, self.slug) == self.user,
             "No verified Godot fixture ownership.")
        marker = self.user / MARKER
        need(marker.is_file() and not linked(marker) and marker.read_bytes() == self.slug.encode("ascii"),
             "Missing exact ownership marker for the unique Godot test directory.")

    def godot_command(self, godot, label, mode, flags=()):
        self.verify_project()
        if mode != "probe":
            self.verify_owned()
        self.env["FRONGLET_A6_MODE"] = mode
        log = self.logdir / (label + ".native")
        args = [str(godot), "--headless", "--path", str(self.project), "--log-file", str(log)]
        if mode == "import":
            return [*args, "--editor", "--import"]
        return [*args, "--audio-driver", "Dummy", "--max-fps", "60", "--script", SCRIPT, "--", *flags]

    def probe(self, godot):
        need(not self.proof_ok, "The same disposable directory cannot be claimed twice.")
        proof = self.root / "path-proof.json"
        need(not proof.exists(), "A stale Godot path proof cannot be reused.")
        self.run("user-route-probe", self.godot_command(godot, "user-route-probe", "probe"), markers=(PROBED,))
        need(proof.is_file() and not linked(proof) and proof.stat().st_size <= 8192, "Godot path proof is missing.")
        row = json.loads(proof.read_text(encoding="utf-8"))
        self.data = row["data"]
        # The engine normally creates this directory before running a script. If
        # not, create only the single verified named child, never its parents.
        user = Path(row["user"])
        data = Path(self.data)
        need(user.is_absolute() and data.is_absolute() and user.name == self.slug and user.parent == data
             and ".." not in user.parts and row["version"] == self.version, "Unexpected Godot path or project version proof.")
        if not user.exists():
            user.mkdir()
        user = checked_root(str(user), self.data, self.slug)
        need(not any(user.iterdir()), "Godot test directory was not new and empty.")
        with (user / MARKER).open("xb") as f:
            f.write(self.slug.encode("ascii"))
        self.user = user
        self.proof_ok = True
        self.env["FRONGLET_A6_USER"] = str(user)
        proof.unlink()

    @staticmethod
    def stop(proc):
        if proc.poll() is not None:
            return
        try:
            if os.name == "nt":
                proc.send_signal(signal.CTRL_BREAK_EVENT)
            else:
                os.killpg(proc.pid, signal.SIGTERM)
        except (OSError, ValueError):
            proc.terminate()
        try:
            proc.wait(timeout=3)
        except subprocess.TimeoutExpired:
            if os.name == "nt":
                proc.kill()  # only this exact spawned handle
            else:
                os.killpg(proc.pid, signal.SIGKILL)
            proc.wait(timeout=10)

    @contextmanager
    def process(self, label, argv, *, cwd=None, markers=()):
        need(re.fullmatch(r"[a-z0-9-]+", label), "Bad fixture stage label.")
        path = self.logdir / (label + ".stdout")
        started = time.monotonic()
        entry = {"label": label, "status": "FAILED"}
        error = None
        proc = None
        try:
            with path.open("xb") as log:
                with subprocess.Popen(argv, cwd=cwd or self.project, env=self.env, stdout=log, stderr=subprocess.STDOUT,
                                      start_new_session=os.name != "nt",
                                      creationflags=subprocess.CREATE_NEW_PROCESS_GROUP if os.name == "nt" else 0) as proc:
                    try:
                        yield proc, path
                        need(proc.poll() == 0, "Fixture subprocess failed.")
                    except BaseException:
                        self.stop(proc)
                        raise
            details = self.log_summary(label, markers)
            need(all(details["markers"][tag] for tag in markers)
                 and not details["markers"]["FRONGLET_A6_ISOLATION_REFUSED"],
                 "Fixture exited without its required native marker.")
            entry.update(status="PASS", exit=0)
        except KeyboardInterrupt:
            error = "cancelled"
            entry.update(status="CANCELLED", exit=130)
            raise
        except subprocess.TimeoutExpired as exc:
            error = "timeout"
            entry["exit"] = 124
            raise FixtureError("Fixture subprocess timed out.") from exc
        except (OSError, FixtureError, ValueError, sqlite3.Error) as exc:
            error = str(exc) if isinstance(exc, FixtureError) else type(exc).__name__
            entry["exit"] = (proc.returncode or 1) if proc else 1
            raise
        finally:
            entry.update(self.log_summary(label, markers), elapsedSeconds=round(time.monotonic() - started, 3))
            if error:
                entry["reason"] = error
            self.checks.append(entry)

    def log_summary(self, label, markers):
        # Successfully failed cases need useful receipts but raw paths, settings and
        # payloads don't belong in the shareable output. Retain only fixed tokens,
        # explicit categories, counts and exit codes, never quoted subprocess lines.
        payload = ""
        for suffix in ("stdout", "native"):
            path = self.logdir / f"{label}.{suffix}"
            if path.is_file():
                with path.open("rb") as f:
                    f.seek(max(0, path.stat().st_size - 2 * 1024**2))
                    payload += "\n" + f.read().decode("utf-8", errors="replace")
        names = dict.fromkeys((*markers, "FRONGLET_A6_ISOLATION_REFUSED"))
        seen = {tag: bool(re.search(r"(?m)^" + re.escape(tag) + r"(?:\s|$)", payload)) for tag in names}
        categories = [name for name, pattern in {
            "gdscript-parse": r"SCRIPT ERROR: Parse Error|Failed to load script",
            "managed-build": r"(?i)\berror (?:CS|MSB|NU)\d+",
            "native-error": r"(?m)^(?:ERROR:|SCRIPT ERROR:)",
            "sqlite": r"(?i)\b(?:winsqlite3|SQLite error|Unable to open database)\b",
        }.items() if re.search(pattern, payload)]
        return {"markers": seen, "diagnostics": categories}

    def run(self, label, argv, *, cwd=None, markers=(), timeout=None):
        with self.process(label, argv, cwd=cwd, markers=markers) as (proc, path):
            proc.wait(timeout=timeout or self.timeout)
        return path  # Raw scratch log, never placed in the evidence directory.

    def prepare_dotnet(self, godot):
        packages = godot.parent / "GodotSharp/Tools/nupkgs"
        need(packages.is_dir(), "Use the complete pinned Godot .NET editor, not just its executable.")
        config = ET.Element("configuration")
        sources = ET.SubElement(config, "packageSources")
        ET.SubElement(sources, "clear")
        ET.SubElement(sources, "add", key="Godot .NET editor", value=str(packages))
        path = self.root / "NuGet.Config"
        with path.open("xb") as file:
            ET.ElementTree(config).write(file, encoding="utf-8", xml_declaration=True)
        self.env["RestoreConfigFile"] = str(path)

    def build(self, godot, dotnet, *, compatibility=False):
        target = "tools/v004/a6/Compatibility.csproj" if compatibility else "Fronglet.csproj"
        label = "compatibility" if compatibility else "fronglet"
        if "RestoreConfigFile" not in self.env:
            self.prepare_dotnet(godot)
        self.run(label + "-restore", [dotnet, "restore", target, "--configfile", self.env["RestoreConfigFile"], *BUILD_FLAGS])
        config = ["-c", "Release"] if compatibility else []
        self.run(label + "-build", [dotnet, "build", target, "--no-restore", *config, *BUILD_FLAGS])

    def isolation_receipt(self):
        return {"sourceProjection": "committed-public-inputs" if self.staged else None,
                "projectMainRemoved": self.configured,
                "godotOsPathVerified": self.proof_ok, "userDirectoryCleanup": self.user_cleanup,
                "temporaryProjectCleanup": self.scratch_cleanup}


def read_world(db):
    with closing(sqlite3.connect(db.resolve().as_uri() + "?mode=ro", uri=True, timeout=1)) as cn:
        return json.loads(cn.execute("select payload from world_save where slot='world'").fetchone()[0])


def prepare_save(fixture, dotnet, label, timer_only):
    dll = fixture.project / "tools/v004/a6/bin/Release/net11.0/Compatibility.dll"
    path = fixture.run(label + "-seed", [dotnet, str(dll), "--native-seed"], timeout=30)
    seed = json.loads(path.read_text(encoding="utf-8"))
    need(re.fullmatch("[a-f0-9]{32}", seed["id"]), "Synthetic fixture has an invalid ID.")
    # Keep the generated input separate; only the second file is opened by the game.
    original = fixture.root / (label + ".sqlite")
    original.write_bytes(base64.b64decode(seed["snapshot"], validate=True))
    seed_sha = digest(original)
    world = fixture.user / "worlds" / seed["id"]
    world.mkdir(parents=True)
    db = world / "world.sqlite"
    shutil.copyfile(original, db)
    before = read_world(db)
    need(before["Settings"]["Mode"] == "mock" and len(before["Creatures"]) == 2, "Expected a generated mock seed.")
    if timer_only:
        # Valid saved actorless state (not a change to minimum new-world defaults).
        # Without active actors, no conversation/knowledge revision can mask a broken timer.
        before["Creatures"] = []
        before["Gameplay"]["Frongs"] = []
        before["Economy"]["Creatures"] = []
        before["Awareness"] = None
        before["Lifecycle"]["Frongs"] = []
        with closing(sqlite3.connect(db)) as cn, cn:
            cn.execute("update world_save set payload=? where slot='world'", (json.dumps(before),))
    need(before["SaveId"] == seed["id"] and before["Settings"]["AutosaveEnabled"], "Expected an autosave test snapshot.")
    return original, seed_sha, world, before


def copied_case(fixture, godot, dotnet, *, timer_only):
    label = "timer-only" if timer_only else "populated-copy"
    original, seed_sha, world, before = prepare_save(fixture, dotnet, label, timer_only)
    db, active = world / "world.sqlite", fixture.root / "request-close"
    argv = fixture.godot_command(godot, label, "save")
    with fixture.process(label, argv, markers=(VERIFIED, MAIN, "FRONGLET_A6_CONTINUE", "FRONGLET_A6_CLOSE_REQUESTED")) as (proc, _):
        stop = time.monotonic() + 50
        auto = None
        while proc.poll() is None and time.monotonic() < stop:
            time.sleep(.15)
            try:
                sample = read_world(db)
            except (sqlite3.Error, ValueError):
                continue
            # A rotated backup proves the changed snapshot was a second committed write.
            if sample["Time"] > before["Time"] and any((world / "backups").glob("*.sqlite")):
                auto = sample
                break
        need(auto is not None, "No automatic SQLite checkpoint was observed before requesting close.")
        if timer_only:
            interval = before["Settings"]["AutosaveIntervalSeconds"]
            elapsed = auto["Time"] - before["Time"]
            need(interval - 1e-6 <= elapsed <= interval + .85
                 and auto["Gameplay"]["SaveRevision"] == before["Gameplay"]["SaveRevision"],
                 "First checkpoint was not attributable to the timer alone.")
        time.sleep(.65)  # Let a little unsaved simulation advance past its checkpoint.
        with active.open("xb"):
            pass
        proc.wait(timeout=15)
    final = read_world(db)
    backups = [read_world(p) for p in (world / "backups").glob("*.sqlite")]
    original_actors = [c["Id"] for c in before["Creatures"]]
    for v in [auto, final, *backups]:
        need(v["SaveId"] == before["SaveId"] and v["ModelProfiles"] == before["ModelProfiles"]
             and v["TerrainVersion"] == before["TerrainVersion"] == 2
             and v["Plots"] == before["Plots"] and [c["Id"] for c in v["Creatures"]] == original_actors,
             "Identity, portable profiles, actors or geography changed.")
    need(final["Time"] > auto["Time"] and any(b["Time"] == auto["Time"] for b in backups),
         "Close did not preserve newer progress and the previous automatic checkpoint.")
    need(digest(original) == seed_sha, "Untouched generated input bytes changed.")
    active.unlink()
    shutil.rmtree(world)  # Known generated world beneath the owned directory, never a caller's path.
    return {"checkpointTrigger": "timer (unchanged gameplay revision)" if timer_only else "timer-or-revision-coalesced",
            "persistedAutoSeconds": auto["Time"], "persistedCloseSeconds": final["Time"],
            "copiedSourceUnchanged": True, "actorCount": len(original_actors)}


def run_copied_saves(fixture, godot, dotnet):
    fixture.verify_project()
    fixture.verify_owned()
    fixture.build(godot, dotnet, compatibility=True)
    game = fixture.project / ".godot/mono/temp/bin/Debug/Fronglet.dll"
    need(game.is_file(), "No managed game DLL was produced by the isolated source build.")
    populated = copied_case(fixture, godot, dotnet, timer_only=False)
    timer = copied_case(fixture, godot, dotnet, timer_only=True)
    return {"gate": "G6", "scope": "Godot-headless-mock-copied-save", "timedAutosave": True, "wmClose": True,
            "populated": populated, "timerOnly": timer, "buildDllSha256": digest(game),
            "applicationVersion": fixture.version, "mock": True, "realModel": "NOT RUN"}


def source_identity(source):
    def git(*args):
        return subprocess.check_output(["git", *args], cwd=source, text=True, stderr=subprocess.PIPE).strip()
    commit = git("rev-parse", "HEAD")
    return {"commit": commit, "tree": git("rev-parse", commit + "^{tree}")}


def engine_identity(fixture, godot):
    path = fixture.run("godot-identity", [str(godot), "--version"], cwd=fixture.root)
    version = re.search(r"(?m)^(\d+\.\d+(?:\.\d+)?\.[a-zA-Z0-9.]+)\s*$", path.read_text(encoding="utf-8", errors="replace"))
    need(version is not None, "Could not identify the Godot executable.")
    return {"version": version[1], "sha256": digest(godot)}


def failure_reason(exc):
    return str(exc) if isinstance(exc, FixtureError) else type(exc).__name__


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True, help="Complete Godot .NET editor (Windows console executable preferred)")
    parser.add_argument("--dotnet", default="dotnet")
    parser.add_argument("--scratch", type=Path, help="Existing short external directory for disposable test project")
    parser.add_argument("--out", type=Path, help="Fresh evidence-only directory, outside source")
    args = parser.parse_args()
    receipt = {"gate": "G6", "platform": sys.platform, "status": "FAIL", "realModel": "NOT RUN"}
    out = fixture = None
    code = 1
    try:
        if args.out:
            out = safe_out(args.out, PROJECT)
        godot = args.godot.resolve(strict=True)
        executable = shutil.which(args.dotnet)
        need(executable is not None, "Could not find dotnet.")
        dotnet = str(Path(executable).resolve(strict=True))
        receipt.update(source_identity(PROJECT))
        with NativeFixture(scratch=args.scratch) as fixture:
            fixture.stage(receipt["commit"])
            receipt["godot"] = engine_identity(fixture, godot)
            fixture.probe(godot)  # Before seeding, resource import or any Main run.
            fixture.build(godot, dotnet)
            fixture.run("resource-import", fixture.godot_command(godot, "resource-import", "import"))
            receipt.update(run_copied_saves(fixture, godot, dotnet))
        need(fixture.user_cleanup.startswith("removed") and fixture.scratch_cleanup == "removed",
             "Could not safely remove the disposable fixture.")
        receipt["status"], code = "PASS", 0
    except KeyboardInterrupt:
        receipt.update(status="CANCELLED", reason="Operator cancelled.")
        code = 130
    except (OSError, FixtureError, ValueError, KeyError, TypeError, sqlite3.Error, subprocess.SubprocessError) as exc:
        receipt["reason"] = failure_reason(exc)
    finally:
        if fixture is not None:
            receipt.update(isolation=fixture.isolation_receipt(), checks=fixture.checks)
        if out is not None:
            write_json(out / "receipt.json", receipt)
        print(json.dumps(receipt), file=sys.stdout if code == 0 else sys.stderr)
    return code


if __name__ == "__main__":
    sys.exit(main())
