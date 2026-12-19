"""Independent hermetic tests of the repaired native fixture Python process/projection boundary."""
import contextlib, importlib.util, json, os, re, subprocess, sys, tempfile, time, unittest
from pathlib import Path

REPO=Path(__file__).resolve().parents[4]
DRIVER=Path(os.environ.get('FRONGLET_B6_A6_DRIVER',REPO/'tools/v004/a6/native-save.py')).resolve(strict=True)
spec=importlib.util.spec_from_file_location('b6_test_driver',DRIVER)
native=importlib.util.module_from_spec(spec);spec.loader.exec_module(native)

class NativeWrapper(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory(prefix='fronglet-b6-driver-')
        self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name).resolve()
        self.source=self.root/'source';self.source.mkdir()
        def put(name,data):
            p=self.source/name; p.parent.mkdir(parents=True,exist_ok=True);p.write_text(data,encoding='utf-8')
        put('project.godot','config_version=5\n[application]\nconfig/name="Fronglet"\nconfig/version="0.04"\nrun/main_scene="res://Main.tscn"\n')
        put('Main.tscn','[gd_scene format=3]\n[node name="B6NeverLaunch" type="Node"]\n')
        put('Fronglet.csproj','synthetic unbuilt project')
        for d in ('src','assets','art-src','tests'):
            put(d+'/control.txt','synthetic Git input for projection')
        for path in native.CONFIG:put(path,'public tracked '+path)
        put('tools/v004/a6/native-save.gd',DRIVER.with_suffix('.gd').read_text(encoding='utf-8'))
        def git(*args):
            return subprocess.check_output(['git','-C',str(self.source),*args],stderr=subprocess.PIPE)
        git('init','-q')
        git('config','user.name','B6 test fixture')
        git('config','user.email','b6-fixture@fronglet.invalid')
        git('config','commit.gpgsign','false')
        git('config','core.hooksPath',str(self.root/'disabled-hooks'))
        git('add','--','project.godot','Main.tscn','Fronglet.csproj','src','assets','art-src','tests','tools','config')
        git('commit','-qm','Hermetic B6 projection control')
        self.commit=git('rev-parse','HEAD').decode().strip()
        put('config/model-settings.json','synthetic private working override canary')
        put('config/world.json','synthetic private working change')
        put('override.cfg','synthetic distinctive original config that must stay untouched')
        put('project.godot','synthetic modified working project that must not be read as the game source')
        self.protected={
            p:(self.source/p).read_bytes() for p in ('override.cfg','project.godot','config/model-settings.json','config/world.json')}
    def fixture(self):
        return native.NativeFixture(self.source,scratch=self.root,timeout=10)
    def source_intact(self):
        self.assertEqual(self.protected,{p:(self.source/p).read_bytes() for p in self.protected})
    def test_project_uses_committed_blobs_only(self):
        f=self.fixture()
        with f:
            f.stage(self.commit)
            self.assertFalse((f.project/'config/model-settings.json').exists())
            self.assertEqual((f.project/'config/world.json').read_text(),'public tracked config/world.json')
            settings=(f.project/'project.godot').read_text()
            self.assertNotIn('run/main_scene',settings)
            self.assertIn('config/name="FgtBase-',settings)
            self.assertIn(f.slug,(f.project/'override.cfg').read_text())
            f.verify_project()
        self.assertFalse(f.root.exists())
        self.source_intact()
    def test_simultaneous_fixtures_have_no_shared_overrides(self):
        with contextlib.ExitStack() as stack:
            a=stack.enter_context(self.fixture())
            b=stack.enter_context(self.fixture())
            a.stage(self.commit)
            b.stage(self.commit)
            self.assertNotEqual(a.root,b.root)
            self.assertNotEqual(a.slug,b.slug)
            self.assertNotEqual(a.env['XDG_DATA_HOME'],b.env['XDG_DATA_HOME'])
            self.assertNotEqual(a.override_bytes,b.override_bytes)
            a.verify_project();b.verify_project()
        self.source_intact()
    def test_staged_settings_mutation_stops_before_new_child(self):
        with self.fixture() as f:
            f.stage(self.commit)
            (f.project/'override.cfg').write_text('[application]\nconfig/name="Fronglet"\n')
            with self.assertRaisesRegex(native.FixtureError,'settings changed'):
                f.godot_command(Path('must-not-launch'), 'route', 'probe')
            self.assertEqual(f.checks,[])
        self.source_intact()
    def test_failed_handle_retains_categories_but_no_raw_log(self):
        with self.fixture() as f:
            f.stage(self.commit)
            # Known failure with an intentionally path-like synthetic canary.
            cmd=[sys.executable,'-c',
                 'import sys; print("FRONGLET_A6_ISOLATION_REFUSED"); print("ERROR: private-line-canary") ; sys.exit(7)']
            with self.assertRaises(native.FixtureError):f.run('mock-failed',cmd,markers=('FRONGLET_A6_MAIN_STARTED',))
            row=f.checks[-1]
            self.assertEqual((row['status'],row['exit']),('FAILED',7))
            self.assertTrue(row['markers']['FRONGLET_A6_ISOLATION_REFUSED'])
            self.assertFalse(row['markers']['FRONGLET_A6_MAIN_STARTED'])
            self.assertEqual(row['diagnostics'],['native-error'])
            self.assertNotIn('private-line-canary',json.dumps(row))
        self.assertEqual(f.scratch_cleanup,'removed')
        self.source_intact()
    def test_cancellation_reaps_the_exact_spawn_and_keeps_safe_receipt(self):
        with self.fixture() as f:
            f.stage(self.commit)
            started=f.root/'child-started'
            cmd=[sys.executable,'-c','import pathlib,sys,time; pathlib.Path(sys.argv[1]).touch(); time.sleep(60)',str(started)]
            with self.assertRaises(KeyboardInterrupt):
                with f.process('mock-cancelled',cmd) as (proc,_):
                    until=time.monotonic()+3
                    while not started.exists() and proc.poll() is None and time.monotonic()<until:time.sleep(.02)
                    self.assertTrue(started.exists())
                    raise KeyboardInterrupt
            self.assertIsNotNone(proc.poll())
            row=f.checks[-1]
            self.assertEqual((row['status'],row['exit'],row['reason']),('CANCELLED',130,'cancelled'))
            self.assertNotIn(str(f.root),json.dumps(row))
        self.assertFalse(f.root.exists())
        self.source_intact()
    @unittest.skipIf(os.name=='nt','Linux fixture checks physical redirection without Windows symlink privilege.')
    def test_symlink_named_as_owned_user_path_is_not_claimed_or_deleted(self):
        data=self.root/'synthetic-data';data.mkdir()
        selected='FgtTest-'+'a'*24
        normal=data/'Fronglet';normal.mkdir()
        (normal/'protected').write_text('must stay')
        suspect=data/selected; suspect.symlink_to(normal,target_is_directory=True)
        with self.assertRaises(native.FixtureError):native.checked_root(str(suspect),str(data),selected)
        self.assertTrue(suspect.is_symlink())
        self.assertEqual((normal/'protected').read_text(),'must stay')

if __name__=='__main__':unittest.main()
