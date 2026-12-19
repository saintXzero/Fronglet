"""Independent portable tests for release-template smoke orchestration.

Only the driver runs. The launch callback observes real argv/overlay/output handling
and writes synthetic engine logs and fixture images. No Windows program runs here.
"""
import configparser
import hashlib
import io
import importlib.util
import json
import os
import re
import struct
import subprocess
import tempfile
import unittest
import zlib
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch

ROOT=Path(__file__).resolve().parents[4]
spec=importlib.util.spec_from_file_location('reviewed_package_driver',ROOT/'tools/package-windows/package.py')
p=importlib.util.module_from_spec(spec);spec.loader.exec_module(p)
DIAGNOSTIC='res://tools/package-windows/ExportSmoke.tscn'
MAIN='res://Main.tscn'
EXPECTED=['resources','hub-offline','960x640','1440x900']
RESOURCE_MARKER='FRONGLET_EXPORT_RESOURCES_OK version=0.04 font=Reed icons=77 shaders=true sqlite=true pcm=true'
ROUTE_MARKER='FRONGLET_PIXEL_GUI_ROUTE_OK frames=14 full_history=true rollback=true mock=true'
FAKE_PROCESS_LINE='B4 portable process diagnostic'
FAKE_GODOT_LINE='B4 portable Godot diagnostic'
STAGES='01-menu 02-world-form 03-model-form 04-personality 05-preview-empty 06-preview-result 07-graphics 08-actual-mock-boot 09-world-events 10-world-captions 10b-close-captions 11-pause 12-backups 13-returned-menu'.split()
IDENTITY={'commit':'7'*40,'tree':'8'*40}
def files(d):
    return {f.relative_to(d).as_posix():hashlib.sha256(f.read_bytes()).hexdigest() for f in d.rglob('*') if f.is_file()}

def png(w, h, marker):
    def chunk(key,b):return struct.pack('>I',len(b))+key+b+struct.pack('>I',zlib.crc32(key+b))
    return (b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2,0,0,0))+
            chunk(b'IDAT',zlib.compress((b'\0'+bytes([marker,64,96])*w)*h,1))+chunk(b'IEND',b''))

class ReviewSmoke(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory(prefix='B4 review isolate ')
        self.dir=Path(self.temp.name)
        self.root=self.dir/'Original archive copy'
        self.root.mkdir();c=self.root/'config';c.mkdir()
        (self.root/'Fronglet.exe').write_bytes(b'inert fixture Windows launcher')
        (self.root/'Fronglet.pck').write_bytes(b'inert fixture pack')
        (c/'world.json').write_bytes(b'{"mode":"fixture"}\r\n')
        fixture_payload=files(self.root)
        self.fixture_manifest={'source':IDENTITY,'format':1,'version':'0.04','files':fixture_payload}
        (self.root/'PACKAGE.json').write_text(json.dumps(self.fixture_manifest),encoding='utf-8')
        self.original=files(self.root)
        env={'FRONGLET_TEST_DO_NOT_FORWARD':'redacted fixture','LLAMA_API_KEY':'not a credential; fixture'}
        self.patch=patch.dict(os.environ,env);self.patch.start()
        self.out=self.dir/'Independently collected output'
        self.calls=[]
        self.verify_calls=[]
        self.copy_paths=set()
    def tearDown(self):
        self.patch.stop()
        self.temp.cleanup()
    def strict_fixture_verify(self, target):
        self.verify_calls.append(target)
        if files(target)!=self.original:
            raise ValueError('Synthetic independent package manifest byte mismatch')
        return json.loads((target/'PACKAGE.json').read_text(encoding='utf-8'))
    def images(self, cwd, tag, invalid=False):
        w,h=map(int,tag.split('x'))
        vw,vh=w,w*10//16
        fixture_id=hashlib.sha256(tag.encode()).hexdigest()[:32]
        d=cwd/'work'/('p6-interface-'+fixture_id)/'pixel-gui'
        d.mkdir(parents=True)
        for i,k in enumerate(STAGES):(d/(k+'.png')).write_bytes(png(vw,vh,i+2))
        receipt=dict(mode='mock',nativePixels=True,realModelLoads=0,stages=STAGES,
                     crtPixelGuard=True,offscreenAudience=True,imageWidth=vw,imageHeight=vh,
                     width=w,height=h,captureMethod='Godot viewport',usedMesh=False,
                     closeWidth=100,normalWidth=100)
        if invalid:receipt['imageHeight']=vh-1
        (d/'receipt.json').write_text(json.dumps(receipt),encoding='utf-8')
    def simulate(self, kind=None, failure_tag='resources'):
        def launch(argv, **kwargs):
            a=list(map(str,argv));cwd=Path(kwargs['cwd'])
            self.copy_paths.add(str(cwd))
            self.assertNotEqual(cwd,self.root)
            self.assertTrue('Açúcar 測試' in str(cwd), 'preserve non-ASCII and spaces in isolation test')
            self.assertEqual(Path(a[0]),cwd/'Fronglet.exe')
            self.assertIn('--',a)
            engine=a[1:a.index('--')]; user=a[a.index('--')+1:]
            self.assertFalse(any(x.startswith('res://') for x in engine),'no release-template scene path override in argv')
            self.assertIn('--log-file',engine)
            log=Path(engine[engine.index('--log-file')+1])
            conf=configparser.ConfigParser(interpolation=None)
            conf.read(cwd/'override.cfg',encoding='utf-8')
            opt=conf['application'];slug=json.loads(opt['config/custom_user_dir_name'])
            self.assertIs(opt.getboolean('config/use_custom_user_dir'),True)
            self.assertRegex(slug,r'^Fronglet-v004-smoke-[0-9a-f]{32}$')
            if '--package-user='+slug in user:
                tag='resources';self.assertIn('--headless',engine)
                self.assertEqual(json.loads(opt['run/main_scene']),DIAGNOSTIC)
                self.assertEqual(user,['--package-user='+slug])
                marker=RESOURCE_MARKER
            elif '--hub-smoke' in user:
                tag='hub-offline'
                self.assertEqual(json.loads(opt.get('run/main_scene','"'+MAIN+'"')),MAIN)
                self.assertIn('--headless',engine)
                marker='FRONGLET_HUB_OK world_loaded=False'
            else:
                self.assertEqual(user,['--pixel-gui-route'])
                self.assertIn('--resolution',engine)
                tag=engine[engine.index('--resolution')+1]
                self.assertIn(tag,('960x640','1440x900'))
                self.assertNotIn('--headless',engine)
                self.assertEqual(json.loads(opt.get('run/main_scene','"'+MAIN+'"')),MAIN)
                marker=ROUTE_MARKER
                self.images(cwd,tag,kind=='frames' and tag==failure_tag)
            env=kwargs['env'];self.assertNotIn('FRONGLET_TEST_DO_NOT_FORWARD',env);self.assertNotIn('LLAMA_API_KEY',env)
            self.assertFalse(Path(env['DOTNET_ROOT']).exists())
            self.calls.append((tag,slug))
            attempt_kind=kind if tag==failure_tag else None
            if attempt_kind=='missing':
                # Prefix-only and incomplete diagnostics must not be accepted.
                marker='FRONGLET_EXPORT_RESOURCES_OK version=0.04 font=Reed icons=76'
            log.parent.mkdir(parents=True,exist_ok=True)
            log.write_text(f'{FAKE_GODOT_LINE} at {cwd}\n{marker}\n'+r'Other absolute path: C:\Users\SyntheticReviewer\Worlds\save.sqlite'+'\nAuthorization: inert fixture value\n',encoding='utf-8')
            output=(f'{FAKE_PROCESS_LINE} at {cwd}\n').encode()
            stdout=kwargs.get('stdout')
            if stdout is not None and hasattr(stdout,'write'):
                try:stdout.write(output)
                except TypeError:stdout.write(output.decode())
                stdout.flush()
            if attempt_kind=='tamper':(cwd/'override.cfg').write_text('[application]\nconfig/use_custom_user_dir=false\n')
            if attempt_kind=='process':raise subprocess.CalledProcessError(7,a,output=output)
            if attempt_kind=='timeout':raise subprocess.TimeoutExpired(a,2,output=output)
            return subprocess.CompletedProcess(a,0,stdout=output,stderr=b'')
        return launch
    def exercise(self, kind=None, failure_tag='resources', copy_side_effect=None):
        with redirect_stdout(io.StringIO()), patch.object(p.sys,'platform','win32'), patch.object(p,'verify',side_effect=self.strict_fixture_verify), patch.object(p,'run',side_effect=self.simulate(kind,failure_tag)):
            if copy_side_effect:
                original_copy=p.shutil.copytree
                def stage(src,dst,*a,**kw):
                    r=original_copy(src,dst,*a,**kw)
                    if Path(src)==self.root:copy_side_effect(Path(dst))
                    return r
                with patch.object(p.shutil,'copytree',side_effect=stage):p.smoke(self.root,self.out)
            else:p.smoke(self.root,self.out)
    def after(self):
        self.assertEqual(files(self.root),self.original)
        self.assertFalse((self.root/'override.cfg').exists())
        self.assertGreaterEqual(len(self.verify_calls),2)
        for tmp in self.copy_paths:self.assertFalse(Path(tmp).exists())
        meta=json.loads((self.out/'smoke.json').read_text(encoding='utf-8-sig'))
        self.assertEqual(meta['source'],IDENTITY)
        # Main runner's output may have sanitized diagnostics but no path into this temporary fixture.
        for f in self.out.rglob('*'):
            if f.is_file() and f.suffix in ('.log','.json'):
                b=f.read_bytes()
                for path in [str(self.root),*self.copy_paths,'SyntheticReviewer','inert fixture value']:
                    self.assertNotIn(path.encode(),b)
        return meta
    def assert_failed(self, tag, status_code=None, expect_godot=True):
        self.assertEqual([x[0] for x in self.calls],EXPECTED[:EXPECTED.index(tag)+1])
        meta=self.after()
        step=meta['steps'][-1]
        self.assertEqual(step['route'],tag);self.assertNotEqual(meta.get('status','').upper(),'PASS')
        self.assertTrue(any(x in str(step.get('result',step.get('status',''))).upper() for x in ('FAIL','ERROR','TIMEOUT')))
        if status_code is not None:self.assertEqual(step['exitCode'],status_code)
        log_text='\n'.join(f.read_text(errors='replace') for f in self.out.rglob('*.log'))
        if expect_godot:self.assertIn(FAKE_GODOT_LINE,log_text)
        self.assertIn(FAKE_PROCESS_LINE,log_text)
        return step
    def test_release_template_no_scene_argv_then_restore_main_and_package_bytes(self):
        self.exercise()
        self.assertEqual([x[0] for x in self.calls],EXPECTED)
        self.assertEqual(len(set(x[1] for x in self.calls)),1)
        meta=self.after()
        self.assertEqual([step['result'] for step in meta['steps']],['PASS']*4)
        self.assertEqual(len(list(self.out.rglob('*.png'))),28)
        self.assertIs(meta.get('userDataVerifiedBeforeMain'),True)
        self.assertIs(meta.get('normalMainRestored'),True)
    def test_nonzero_process_preserves_both_logs_and_fails_even_with_marker(self):
        with self.assertRaises((ValueError,subprocess.CalledProcessError)):self.exercise('process')
        self.assert_failed('resources',7)
    def test_incomplete_resource_marker_is_failure_despite_zero_exit(self):
        with self.assertRaises(ValueError):self.exercise('missing')
        self.assert_failed('resources',0)
    def test_timeout_preserves_partial_logs_and_no_later_routes(self):
        with self.assertRaises((ValueError,subprocess.TimeoutExpired)):self.exercise('timeout','hub-offline')
        self.assert_failed('hub-offline')
    def test_invalid_visual_receipt_retains_prior_results_and_failure_logs(self):
        with self.assertRaises(ValueError):self.exercise('frames','1440x900')
        self.assert_failed('1440x900',0)
        self.assertTrue((self.out/'960x640'/'receipt.json').is_file())
    def test_tampered_copy_overlay_cannot_start_main_after_resource_marker(self):
        with self.assertRaises(ValueError):self.exercise('tamper')
        self.assertEqual([x[0] for x in self.calls],['resources'])
        meta=self.after()
        self.assertEqual(meta['status'],'FAIL')
        self.assertIs(meta['normalMainRestored'],False)
        self.assertTrue((self.out/'resources.log').is_file())
    def test_output_inside_original_artifact_is_refused_without_writes(self):
        self.out=self.root/'Forbidden evidence'
        with self.assertRaises(ValueError):self.exercise()
        self.assertEqual(self.calls,[])
        self.assertEqual(files(self.root),self.original)
        self.assertFalse(self.out.exists())
    def test_mismatch_in_fresh_copied_package_rejected_before_launch(self):
        with self.assertRaisesRegex(ValueError,'manifest byte mismatch'):
            self.exercise(copy_side_effect=lambda d:(d/'Fronglet.pck').write_bytes(b'inert Windows copy damage'))
        self.assertEqual(self.calls,[])
        self.assertEqual(files(self.root),self.original)

if __name__=='__main__':unittest.main(verbosity=2)
