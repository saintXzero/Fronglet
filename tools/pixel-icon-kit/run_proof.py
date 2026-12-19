#!/usr/bin/env python3
"""Exercise the committed native gallery, using isolated Git, Godot and SDK state."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
KIT = Path("tools/pixel-icon-kit")
EXPORT = "assets/gui/icons/FieldNoteGlyphs.cs"
SCENE = "res://tools/pixel-icon-kit/NativeIconProof.tscn"
SIZES = ("960x640", "1440x900")
TYPE = b"NativeIconProof\0"
# Omitted report blobs are neither read nor materialized. All names here are
# committed paths; the owner's uncommitted settings and ignored saves cannot enter.
INPUTS = [".gitattributes", "Fronglet.csproj", "project.godot", "Main.tscn",
          "assets", "src", "config", "tools", "tests"]


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


# Do not lazily fetch missing objects in a partial clone. A missing input is
# a precise gate failure, not permission to contact an origin.
OFFLINE_GIT = {"GIT_ALLOW_PROTOCOL": "", "GIT_NO_LAZY_FETCH": "1", "GIT_TERMINAL_PROMPT": "0"}


def git_at(root, *args):
    env = {k: v for k, v in os.environ.items() if not k.startswith("GIT_")}
    return subprocess.check_output(["git", "-C", str(root), *args], env={**env, **OFFLINE_GIT})


def isolate(work):
    env = {k: v for k, v in os.environ.items() if not k.startswith(("GIT_", "MSBUILD", "NUGET_"))}
    # Preserve the configured display's authentication mechanism, not the
    # owner's Godot user data. Some X11 clients do not export XAUTHORITY.
    if env.get("DISPLAY") and "XAUTHORITY" not in env and (Path.home() / ".Xauthority").is_file():
        env["XAUTHORITY"] = str(Path.home() / ".Xauthority")
    env.update(OFFLINE_GIT)
    for key in ("HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME", "XDG_CONFIG_HOME",
                "XDG_CACHE_HOME", "DOTNET_CLI_HOME", "NUGET_PACKAGES", "TMP", "TEMP", "TMPDIR"):
        folder = work / key
        folder.mkdir()
        env[key] = str(folder)
    env.update(GIT_CONFIG_NOSYSTEM="1", GIT_CONFIG_GLOBAL=os.devnull, GIT_ATTR_NOSYSTEM="1",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true", DOTNET_NOLOGO="1",
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH="false", DOTNET_EnableDiagnostics="0",
               MSBUILDDISABLENODEREUSE="1", PYTHONDONTWRITEBYTECODE="1")
    return env


def run(args, output, report, replacements, portable):
    rev = git_at(ROOT, "rev-parse", "HEAD").decode().strip()
    report.update(sourceCommit=rev, sourceTree=git_at(ROOT, "rev-parse", rev + "^{tree}").decode().strip())
    committed = git_at(ROOT, "show", rev + ":tools/pixel-icon-kit/run_proof.py")
    require(Path(__file__).read_bytes().replace(b"\r\n", b"\n") == committed.replace(b"\r\n", b"\n"),
            "The runner differs from the committed version. Commit the reviewed tools before running.")

    with tempfile.TemporaryDirectory(prefix="fronglet-icon-proof-") as tmp:
        work = Path(tmp).resolve()
        replacements[str(work)] = "<staging>"
        src = work / "source"
        src.mkdir()
        env = isolate(work)
        def step(name, cmd, timeout=180, env_override=None):
            cmd = list(map(str, cmd))
            record = {"step": name, "argv": [portable(x) for x in cmd]}
            report["steps"].append(record)
            print(name, flush=True)
            result = subprocess.run(cmd, cwd=src, env=env if env_override is None else env_override,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=timeout,
                                    encoding="utf-8", errors="replace")
            record["exit"] = result.returncode
            logs = output / "logs"
            logs.mkdir(exist_ok=True)
            (logs / (name + ".log")).write_text(portable(result.stdout), encoding="utf-8")
            if result.returncode:
                raise RuntimeError(f"{name} exited {result.returncode}; see logs/{name}.log\n{result.stdout[-1200:]}")
            return result.stdout.strip()

        # New independent index, no clone, checkout or write against the user's
        # own worktree. Borrow only local committed objects; do not copy .git/info.
        objects = git_at(ROOT, "rev-parse", "--path-format=absolute", "--git-path", "objects").decode().strip()
        genv = {**env, "GIT_ALTERNATE_OBJECT_DIRECTORIES": objects}
        empty = work / "empty-git-template"
        empty.mkdir()
        step("fresh-git", ["git", "init", "-q", "--template=" + str(empty)])
        step("checkout-committed", ["git", "-c", "core.longpaths=true", "-c", "core.autocrlf=true",
                                    "checkout", "-q", rev, "--", *INPUTS], env_override=genv)
        attr = step("generated-eol", ["git", "check-attr", "text", "eol", "--", EXPORT])
        generated = (src / EXPORT).read_bytes()
        control = (src / KIT / "bake.py").read_bytes()
        require(f"{EXPORT}: eol: lf" in attr and f"{EXPORT}: text: set" in attr, "Generated-file attributes were lost.")
        require(b"\r" not in generated and generated == git_at(ROOT, "show", rev + ":" + EXPORT),
                "Fresh autocrlf=true checkout lost exact committed managed-export bytes.")
        require(b"\r\n" in control, "Expected CRLF on an ordinary text file in the control checkout.")
        report["checkout"] = {"coreAutoCrlf": True, "exportSha256": hashlib.sha256(generated).hexdigest(),
                              "exportExact": True, "unrelatedFileHasCRLF": True}
        py = [sys.executable, "-B"]
        step("bake", [*py, KIT / "bake.py", "--check"])
        step("inventory", [*py, KIT / "inventory.py", "--check"])
        if args.checkout_only:
            return "CHECKOUT_ONLY"

        gd = Path(shutil.which(args.godot) or args.godot).expanduser().resolve(strict=True)
        dot = Path(shutil.which(args.dotnet) or args.dotnet).expanduser().resolve(strict=True)
        for exe, tag in ((gd, "godot"), (dot, "dotnet")):
            replacements[str(exe)] = "<" + tag + ">"
            replacements[str(exe.parent)] = "<" + tag + "-root>"
        feed = gd.parent / "GodotSharp" / "Tools" / "nupkgs"
        require((feed / "Godot.NET.Sdk.4.7.2.nupkg").is_file(), "Pass the complete Godot 4.7.2 .NET installation.")
        env.update(DOTNET_ROOT=str(dot.parent), PATH=str(dot.parent) + os.pathsep + env["PATH"])
        # The MSBuild SDK resolver itself consults NuGet.Config, even before restore.
        config = ET.Element("configuration")
        sources = ET.SubElement(config, "packageSources")
        ET.SubElement(sources, "clear")
        ET.SubElement(sources, "add", key="engine", value=str(feed))
        cfg = src / "NuGet.Config"
        ET.ElementTree(config).write(cfg, encoding="utf-8", xml_declaration=True)
        report["sdk"] = step("dotnet-version", [dot, "--version"])
        report["engine"] = step("godot-version", [gd, "--version"])
        require(report["sdk"].split(".")[0] == "11" and "4.7.2.stable.mono" in report["engine"],
                "Expected .NET SDK 11 and Godot 4.7.2 stable .NET; see version logs.")
        step("gallery-unit-tests", [*py, "-m", "unittest", "discover", "-s", "tests/next/pixel-icon-gallery", "-v"])
        build = [dot, "build", "Fronglet.csproj", "--no-restore", "-t:Rebuild", "--nologo", "--disable-build-servers",
                 "-m:1", "-nr:false", "-p:UseSharedCompilation=false", "-p:BuildInParallel=false"]
        step("offline-restore", [dot, "restore", "Fronglet.csproj", "--configfile", cfg, "--disable-parallel",
                                 "--disable-build-servers", "-m:1", "-nr:false", "-p:BuildInParallel=false",
                                 "-p:NuGetAudit=false"], timeout=90)
        step("import-only", [gd, "--headless", "--audio-driver", "Dummy", "--path", ".", "--editor", "--import"])
        dll = src / ".godot/mono/temp/bin/Debug/Fronglet.dll"
        # Always force a fresh ordinary assembly when leaving the instrumented build;
        # incremental 'build' without changed source may keep a prior fixture assembly.
        report["ordinaryBuildRestored"] = False
        try:
            step("build-proof", [*build, "-p:CustomAfterMicrosoftCommonTargets=" + str(src / KIT / "Proof.targets")],
                 timeout=240)
            proof = dll.read_bytes()
            require(TYPE in proof, "Proof type name absent from instrumented game assembly.")
            report["instrumentedAssemblySha256"] = hashlib.sha256(proof).hexdigest()
            for size in SIZES:
                folder = output / size
                folder.mkdir()
                display = ["--display-driver", args.display_driver] if args.display_driver else []
                log = step("render-" + size, [gd, *display, "--path", ".", "--rendering-method", "gl_compatibility",
                           "--audio-driver", "Dummy", "--resolution", size, SCENE, "--",
                           "--icons-output-dir=" + str(folder)], timeout=120)
                require(any(line.startswith("FRONGLET_PIXEL_ICONS_OK") for line in log.splitlines()),
                        "Native rendering success marker was not emitted: " + size)
                result = step("audit-" + size, [*py, KIT / "audit_plate.py", folder,
                              "--size", size, "--negative-controls"], timeout=240)
                write_json(folder / "audit.json", json.loads(result))
        finally:
            step("restore-ordinary-build", build, timeout=240)
            ordinary = dll.read_bytes()
            require(TYPE not in ordinary, "The ordinary rebuilt assembly still contains the proof type name.")
            report["ordinaryAssemblySha256"] = hashlib.sha256(ordinary).hexdigest()
            report["ordinaryBuildRestored"] = True
        return "PASS"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", default=os.environ.get("FRONGLET_GODOT_PATH", "godot"), help="4.7.2 .NET executable")
    parser.add_argument("--dotnet", default="dotnet", help=".NET 11 SDK executable")
    parser.add_argument("--display-driver", choices=("x11", "wayland", "windows", "macos"),
                        help="Optional native display driver; headless capture is not supported")
    parser.add_argument("--output", type=Path, required=True, help="New evidence directory outside the source checkout")
    parser.add_argument("--checkout-only", action="store_true", help="Exercise Git line endings/bake only; no native pass")
    args = parser.parse_args()
    output = args.output.resolve()
    if output == ROOT or ROOT in output.parents or output.exists():
        parser.error("--output must be a NEW path outside the source checkout; will not reuse or delete evidence")
    output.mkdir(parents=True)
    report = {"schema": "fronglet-icon-run/v1", "status": "FAILED", "platform": platform.system(),
              "python": platform.python_version(), "arch": platform.machine(), "steps": []}
    replacements = {str(ROOT): "<checkout>", str(output): "<output>", str(sys.executable): "<python>"}
    def portable(text):
        for path, tag in sorted(replacements.items(), key=lambda item: -len(item[0])):
            text = text.replace(path, tag)
        return text
    try:
        report["status"] = run(args, output, report, replacements, portable)
    except (OSError, RuntimeError, subprocess.SubprocessError, ValueError) as err:
        report["failure"] = portable(str(err))
        print(report["failure"], file=sys.stderr)
    finally:
        write_json(output / "run.json", report)
    print(report["status"], "—", output / "run.json")
    return 0 if report["status"] in ("PASS", "CHECKOUT_ONLY") else 1


if __name__ == "__main__":
    sys.exit(main())
