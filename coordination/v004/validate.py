#!/usr/bin/env python3
"""Run the v0.04 validation lanes; guarded native tests use no player-world input."""
import argparse
import datetime
import importlib.util
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("fronglet_native_fixture", ROOT / "tools/v004/a6/native-save.py")
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)

ROUTES = (
    ("world", ("--smoke-test",), ("FRONGLET_SMOKE_OK",)),
    ("hub", ("--hub-smoke",), ("FRONGLET_HUB_OK",)),
    ("close", ("--exit-smoke",), ("FRONGLET_EXIT_SAVE_OK",)),
    ("interaction", ("--interaction-smoke",), ("FRONGLET_INTERACTION_CHECKS_OK",)),
    ("menus", ("--p6-menu-smoke", "--p6-keyboard-review"), ("FRONGLET_P6_MENU_OK", "FRONGLET_P6_KEYBOARD_OK")),
    ("hub-exit", ("--p6-hub-exit-smoke",), ("FRONGLET_P6_HUB_EXIT_OK",)),
    ("creation-preview", ("--creation-hub-preview-check",), ("FRONGLET_MAIN_MENU_CHAT_OK",)),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("lane", choices=("synthetic", "native", "real", "export"))
    parser.add_argument("--godot", type=Path)
    parser.add_argument("--dotnet", default="dotnet")
    parser.add_argument("--package", type=Path)
    parser.add_argument("--out", type=Path, required=True, help="Fresh evidence-only directory, outside source")
    parser.add_argument("--scratch", type=Path, help="Existing short external directory for disposable test project")
    parser.add_argument("--seconds", type=int, default=300, help="Per-command timeout; allow at least 1800 for real")
    parser.add_argument("--disposable-windows-account", action="store_true",
                        help="Assert Windows test account/VM has no player saves, settings or credentials; required for real/export")
    parser.add_argument("--verified-real-command", nargs=argparse.REMAINDER,
                        help="Explicit reviewed real workload command; never guessed")
    a = parser.parse_args()
    if a.seconds < 1:
        parser.error("--seconds must be positive")
    if os.name == "nt" and a.lane in ("real", "export") and not a.disposable_windows_account:
        parser.error("Use a disposable Windows account/VM for this lane and pass --disposable-windows-account; APPDATA alone is not isolation")
    if a.lane == "native" and not a.godot:
        parser.error("native requires --godot (complete Godot .NET source editor)")
    if a.lane == "real" and (not a.verified_real_command or a.seconds < 1800):
        parser.error("real requires a reviewed explicit --verified-real-command and --seconds of at least 1800")
    if a.lane == "export" and not a.package:
        parser.error("export requires a real extracted --package directory")
    payload = {"lane": a.lane, "status": "FAIL", "platform": sys.platform,
               "utc": datetime.datetime.now(datetime.timezone.utc).isoformat(),
               "note": "Command completion does not certify G4, G5, G7, or readiness."}
    fixture = out = None
    code = 1
    try:
        out = native.safe_out(a.out, ROOT)
        payload.update(native.source_identity(ROOT))
        with native.NativeFixture(ROOT, scratch=a.scratch, timeout=a.seconds) as fixture:
            py = sys.executable
            if a.lane in ("synthetic", "native"):
                fixture.stage(payload["commit"])
                (fixture.project / "work" / "creation-ui").mkdir(parents=True)
                executable = shutil.which(a.dotnet)
                native.need(executable is not None, "Could not find dotnet.")
                dotnet = str(Path(executable).resolve(strict=True))
            if a.lane == "synthetic":
                fixture.run("core", [dotnet, "run", "--project", "tests/Fronglet.Tests.csproj"])
                fixture.run("backend", [dotnet, "run", "--project", "tools/llama-backend/BackendChecks.csproj", "--", "self-test"])
                fixture.run("icons", [py, "-B", "tools/pixel-icon-kit/bake.py", "--check"])
                fixture.run("icon-inventory", [py, "-B", "tools/pixel-icon-kit/inventory.py", "--check"])
            elif a.lane == "native":
                godot = a.godot.resolve(strict=True)
                payload["godot"] = native.engine_identity(fixture, godot)
                fixture.probe(godot)
                fixture.prepare_dotnet(godot)
                if os.name == "nt":
                    # Retain Test-Fronglet.ps1's resolver/core checks. Its direct,
                    # unguarded Main launches are executed below through the guard.
                    fixture.run("windows-runtime-resolution", ["powershell", "-NoProfile", "-File", "tools/Test-GodotResolver.ps1"])
                    fixture.run("windows-core", [dotnet, "run", "--project", "tests/Fronglet.Tests.csproj"])
                fixture.build(godot, dotnet)
                fixture.run("resource-import", fixture.godot_command(godot, "resource-import", "import"))
                for label, flags, markers in ROUTES:
                    fixture.run(label, fixture.godot_command(godot, label, "route", flags),
                                markers=(native.VERIFIED, native.MAIN, *markers))
                payload["copiedSave"] = native.run_copied_saves(fixture, godot, dotnet)
            elif a.lane == "real":
                # No arbitrary caller-provided command can inherit a claim that the
                # native mock guard covered it.
                fixture.run("real-caller-workload", a.verified_real_command, cwd=ROOT)
            else:
                package = a.package.resolve(strict=True)
                native.need(package.is_dir(), "Export validation requires an extracted package directory.")
                identity = ["--expect-commit", payload["commit"], "--expect-tree", payload["tree"]]
                fixture.run("export-verify", [py, "tools/package-windows/package.py", "verify",
                                             "--package", str(package), *identity], cwd=ROOT)
                if os.name == "nt":
                    fixture.run("export-smoke", [py, "tools/package-windows/package.py", "smoke", "--package", str(package),
                                                "--out", str(out / "windows-smoke"), *identity], cwd=ROOT)
                else:
                    fixture.checks.append({"label": "windows-native", "status": "NOT RUN", "reason": "Windows execution is required"})
        native.need(fixture.scratch_cleanup == "removed"
                    and (a.lane != "native" or fixture.user_cleanup.startswith("removed")),
                    "Could not safely remove the disposable fixture.")
        payload["status"], code = "PASS", 0
    except KeyboardInterrupt:
        payload.update(status="CANCELLED", reason="Operator cancelled.")
        code = 130
    except (OSError, native.FixtureError, ValueError, KeyError, TypeError, sqlite3.Error, subprocess.SubprocessError) as exc:
        payload["reason"] = native.failure_reason(exc)
    finally:
        if fixture is not None:
            payload["checks"] = fixture.checks
            if a.lane in ("native", "synthetic"):
                payload["isolation"] = fixture.isolation_receipt()
        if out is not None:
            native.write_json(out / "receipt.json", payload)
        print(json.dumps(payload), file=sys.stdout if code == 0 else sys.stderr)
    return code


if __name__ == "__main__":
    sys.exit(main())
