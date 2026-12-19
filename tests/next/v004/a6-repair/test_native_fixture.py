"""A6 negative controls: no real player worlds, models or credentials."""
import os
from pathlib import Path
import runpy
import subprocess
import sys
import tempfile
import unittest

SOURCE = Path(__file__).resolve().parents[4]
fixture_code = runpy.run_path(str(SOURCE / "tools/v004/a6/native-save.py"))
Fixture = fixture_code["NativeFixture"]
Refused = fixture_code["FixtureError"]
SLUG = "FgtTest-" + "0" * 24


class NativeFixtureControls(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.base = Path(tmp.name)

    def test_committed_inputs_only(self):
        source = self.base / "source"
        source.mkdir()
        for name in fixture_code["INPUTS"]:
            file = source / name
            if "." not in file.name:
                file /= "synthetic.txt"
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_bytes(b"public sanitized fixture")
        guard = source / "tools/v004/a6/native-save.gd"
        guard.parent.mkdir(parents=True)
        guard.write_bytes(b"guard")
        subprocess.run(["git", "init", "-q", source], check=True)
        subprocess.run(["git", "add", "."], cwd=source, check=True)
        subprocess.run(["git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid",
                        "commit", "-qm", "Synthetic public input"], cwd=source, check=True)
        protected = source / "config/world.json"
        protected.write_bytes(b"private test canary")
        model = source / "config/model-settings.json"
        model.write_bytes(b"untracked model test canary")
        override = source / "override.cfg"
        override.write_bytes(b"working override test canary")
        projection = self.base / "copy"
        projection.mkdir()
        fixture_code["project_files"](source, "HEAD", projection)
        self.assertEqual((projection / "config/world.json").read_bytes(), b"public sanitized fixture")
        self.assertFalse((projection / "config/model-settings.json").exists())
        self.assertFalse((projection / "override.cfg").exists())
        self.assertEqual(protected.read_bytes(), b"private test canary")
        self.assertEqual(model.read_bytes(), b"untracked model test canary")
        self.assertEqual(override.read_bytes(), b"working override test canary")

    def test_stage_has_unique_safe_fallback_and_exclusive_override(self):
        project = self.base
        source = b'[application]\nconfig/name="Fronglet"\nconfig/version="0.04"\nrun/main_scene="res://Main.tscn"\n'
        (project / "project.godot").write_bytes(source)
        override = project / "override.cfg"
        override.write_bytes(b"unrelated overrides must not be clobbered")
        with self.assertRaises(FileExistsError):
            fixture_code["configure_project"](project, SLUG)
        self.assertEqual((project / "project.godot").read_bytes(), source)
        self.assertEqual(override.read_bytes(), b"unrelated overrides must not be clobbered")
        override.unlink()
        version, metadata, settings = fixture_code["configure_project"](project, SLUG)
        self.assertEqual(version, "0.04")
        self.assertNotIn(b"run/main_scene", metadata)
        self.assertIn(b'config/name="FgtBase-', metadata)
        self.assertIn(SLUG.encode(), settings)

    def test_unverified_fallback_and_interposed_link_refused(self):
        ordinary = self.base / "Fronglet"
        ordinary.mkdir()
        with self.assertRaises(Refused):
            fixture_code["checked_root"](str(ordinary), str(self.base), SLUG)
        target = self.base / SLUG
        try:
            target.symlink_to(ordinary, target_is_directory=True)
        except OSError:
            self.skipTest("local filesystem/user does not support symlinking directories")
        with self.assertRaises(Refused):
            fixture_code["checked_root"](str(target), str(self.base), SLUG)
        self.assertTrue(ordinary.is_dir())

    def test_no_synthetic_pass_without_real_marker(self):
        with Fixture(scratch=self.base) as run:
            with self.assertRaises(Refused):
                run.run("missing-marker", [sys.executable, "-c", "print('private placeholder path')"], cwd=self.base,
                        markers=(fixture_code["VERIFIED"],))
            self.assertEqual(run.checks[-1]["exit"], 1)
            self.assertFalse(run.checks[-1]["markers"][fixture_code["VERIFIED"]])
            self.assertNotIn("private placeholder", repr(run.checks))
            self.assertFalse(run.isolation_receipt()["projectMainRemoved"])
        self.assertFalse(run.root.exists())

    def test_failed_process_and_timeout_retained_without_raw_output(self):
        with Fixture(scratch=self.base) as run:
            with self.assertRaises(Refused):
                run.run("failed-spawn", [sys.executable, "-c", "print('ERROR: private placeholder'); exit(9)"], cwd=self.base)
            with self.assertRaises(Refused):
                run.run("timed-child", [sys.executable, "-c", "import time; time.sleep(60)"], cwd=self.base, timeout=.2)
            self.assertEqual([x["exit"] for x in run.checks], [9, 124])
            self.assertIn("native-error", run.checks[0]["diagnostics"])
            self.assertNotIn("private placeholder", repr(run.checks))
        self.assertFalse(run.root.exists())

    def test_cancel_reaps_only_launched_process_and_records_receipt(self):
        with Fixture(scratch=self.base) as run:
            with self.assertRaises(KeyboardInterrupt):
                with run.process("cancel-child", [sys.executable, "-c", "import time; time.sleep(60)"], cwd=self.base) as (proc, _):
                    raise KeyboardInterrupt
            self.assertIsNotNone(proc.poll())
            self.assertEqual(run.checks[-1]["status"], "CANCELLED")
            self.assertEqual(run.checks[-1]["exit"], 130)
        self.assertFalse(run.root.exists())

    def test_two_overlapping_fixtures_never_share_source_overrides(self):
        with Fixture(scratch=self.base) as first, Fixture(scratch=self.base) as other:
            self.assertNotEqual(first.slug, other.slug)
            self.assertNotEqual(first.project, other.project)
            self.assertNotEqual(first.env["APPDATA"], other.env["APPDATA"])
            self.assertNotEqual(first.env["NUGET_PACKAGES"], other.env["NUGET_PACKAGES"])


if __name__ == "__main__":
    unittest.main()
