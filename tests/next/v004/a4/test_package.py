"""Portable controls; no real editor, Windows or inference implied."""
import importlib.util, json, shutil, struct, tempfile, unittest
from pathlib import Path
from unittest.mock import patch
ROOT=Path(__file__).resolve().parents[4]
s=importlib.util.spec_from_file_location('package_windows',ROOT/'tools/package-windows/package.py')
p=importlib.util.module_from_spec(s);s.loader.exec_module(p)


def synthetic_pck(target,values):
    base=96; data=bytearray(); directory=bytearray(struct.pack('<I',len(values)))
    for name,b in values.items():
        name=name.encode();n=(len(name)+3)//4*4
        directory+=struct.pack('<I',n)+name.ljust(n,b'\0')+struct.pack('<QQ16sI',len(data),len(b),bytes(16),0)
        data+=b
    pre=struct.pack('<4s5I2Q',b'GDPC',4,4,7,2,2,base,base+len(data))
    target.write_bytes(pre.ljust(base,b'\0')+data+directory)


class Packaging(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory(prefix='Fronglet Açúcar 測試 ')
        self.root=Path(self.temp.name);self.pck=self.root/'Resources.pck'
        self.payload={k:b'x' for k in [*p.RAW,*p.RES]}
    def tearDown(self):self.temp.cleanup()
    def probe(self):synthetic_pck(self.pck,self.payload);return p.indexed_pck(self.pck)
    def test_good_pck(self):self.assertEqual(self.probe(),len(self.payload))
    def test_missing_project_binary(self):
        del self.payload['project.binary']
        with self.assertRaisesRegex(ValueError,'project.binary'):self.probe()
    def test_import_reference(self):
        k='assets/gui/fonts/ReedPixel.ttf';del self.payload[k]
        self.payload[k+'.import']=b'path="res://.godot/imported/reed.fontdata"\n';self.payload['.godot/imported/reed.fontdata']=b'abcd'
        self.assertGreater(self.probe(),0)
    def test_missing_font_target(self):
        k='assets/gui/fonts/ReedPixel.ttf';del self.payload[k];self.payload[k+'.import']=b'path="res://.godot/imported/gone"\n'
        with self.assertRaisesRegex(ValueError,'Dangling'):self.probe()
    def test_missing_mesh_kit(self):
        del self.payload[p.RAW[0]]
        with self.assertRaisesRegex(ValueError,'Missing packed data'):self.probe()
    def test_private_config_in_pack(self):
        self.payload['config/model-settings.json']=b'{}'
        with self.assertRaisesRegex(ValueError,'Unexpected packed data'):self.probe()
    def test_escaped_name(self):
        self.payload['../extra']=b'none'
        with self.assertRaisesRegex(ValueError,'Invalid PCK entry'):self.probe()
    def test_truncated_dir(self):
        self.probe(); self.pck.write_bytes(self.pck.read_bytes()[:-7])
        with self.assertRaisesRegex(ValueError,'Truncated'):p.indexed_pck(self.pck)
    def test_config_contract(self):
        for f,h in p.CONFIG.items():self.assertEqual(p.digest(ROOT/f),h,f)
        self.assertNotIn('config/model-settings.json',p.CONFIG)
    def test_allowlist(self):
        for f in ('bin/Fronglet.dll','config/model-settings.json','art-src/prop-kits/.gdignore','work/user.gguf',
                  'tools/private-setup.json','reports/capture.png','assets/local.gguf'):
            self.assertFalse(p.source_entry(f),f)
        self.assertTrue(p.source_entry('assets/gui/fonts/ReedPixel.ttf'))
    def test_missing_runtime(self):
        with patch.object(p,'CONFIG',{}),patch.object(p,'NOTICES',{}),patch.object(p,'TEMPLATE',p.digest(ROOT/'project.godot')):
            (self.root/'config').mkdir();l=self.root/'licenses';l.mkdir()
            for n in ('Reed-LICENSE.txt','THIRD_PARTY_NOTICES.md'):(l/n).touch()
            shutil.copyfile(ROOT/'project.godot',self.root/'Fronglet.exe')
            synthetic_pck(self.root/'Fronglet.pck',self.payload);data=self.root/'data_game';data.mkdir()
            (data/'Fronglet.dll').write_bytes(b'fake')
            with self.assertRaisesRegex(ValueError,'Missing managed/native'):p.shape(self.root)
    def fake_runtime(self):
        d=self.root/'dependencies';d.mkdir()
        target='.NETCoreApp,Version=v11.0/win-x64'
        runtime={'System.Text.Json.dll':{},'coreclr.dll':{},'createdump.exe':{}}
        for name in sorted(p.APP_DLLS|set(runtime)):(d/name).write_bytes(name.encode())
        deps={'runtimeTarget':{'name':target},'targets':{target:{'App/1':{'runtime':dict.fromkeys(p.APP_DLLS,{})},
                               'Runtime/11.0.1':{'runtime':runtime}}}}
        return d,deps,{n:p.digest(d/n) for n in runtime}
    def test_runtime_accepts_only_pinned_executable(self):
        d,deps,assets=self.fake_runtime()
        with patch.object(p,'GODOT_BINDINGS_SHA256',p.digest(d/'GodotSharp.dll')):
            self.assertEqual(p.inspect_runtime(d,deps,assets),8)
            (d/'unexpected.exe').write_bytes(b'wrong')
            with self.assertRaisesRegex(ValueError,'Unexpected file'):p.inspect_runtime(d,deps,assets)
    def test_incomplete_dep_manifest_cannot_hide_missing_json_runtime(self):
        d,deps,assets=self.fake_runtime()
        target=deps['runtimeTarget']['name']
        del deps['targets'][target]['Runtime/11.0.1']['runtime']['System.Text.Json.dll']
        (d/'System.Text.Json.dll').unlink()
        with self.assertRaisesRegex(ValueError,'Missing pinned runtime member: System.Text.Json.dll'):p.inspect_runtime(d,deps,assets)
    def test_substituted_createdump_rejected(self):
        d,deps,assets=self.fake_runtime()
        (d/'createdump.exe').write_bytes(b'wrong')
        with self.assertRaisesRegex(ValueError,'Changed pinned runtime member: createdump.exe'):p.inspect_runtime(d,deps,assets)
    def test_declared_unknown_dll_fails(self):
        d,deps,assets=self.fake_runtime()
        deps['targets'][deps['runtimeTarget']['name']]['Runtime/11.0.1']['native']={'other.dll':{}}
        with self.assertRaisesRegex(ValueError,'Unknown declared runtime dependency'):p.inspect_runtime(d,deps,assets)
    def test_symlink_rejected(self):
        if not hasattr(Path,'symlink_to'): self.skipTest('no symlink support')
        try:(self.root/'a').symlink_to(self.pck)
        except OSError:self.skipTest('no symlink permission')
        with self.assertRaisesRegex(ValueError,'Symlink'):p.files(self.root)
    def test_notices(self):
        for n,h in p.NOTICES.items():self.assertEqual(p.digest(ROOT/'tools/package-windows/licenses'/n),h)
    def test_wrong_frame_size(self):
        from unittest.mock import MagicMock
        audit=MagicMock();audit.inspect.return_value={'client':(960,640),'pixels':(960,600),'renderer':'Godot viewport'}
        with patch('importlib.util.module_from_spec',return_value=audit),patch('importlib.util.spec_from_file_location',return_value=MagicMock()):
            with self.assertRaisesRegex(ValueError,'size'):p.check_frames(self.root,'1440x900')
    def test_missing_fresh_frames(self):
        q=self.root/'no-new-output'
        with self.assertRaises(FileNotFoundError):p.check_frames(q,'960x640')


SMOKE_STAGES=['01-menu','02-world-form','03-model-form','04-personality','05-preview-empty',
              '06-preview-result','07-graphics','08-actual-mock-boot','09-world-events','10-world-captions',
              '10b-close-captions','11-pause','12-backups','13-returned-menu']

def test_route_png(width,height,index):
    # Small encoded fixture, different for every stage. Simulated frames only.
    import zlib
    def chunk(tag,body):
        return struct.pack('>I',len(body))+tag+body+struct.pack('>I',zlib.crc32(tag+body))
    rows=(b'\0'+bytes([index,index,16])*width)*height
    return (b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',width,height,8,2,0,0,0))+
            chunk(b'IDAT',zlib.compress(rows))+chunk(b'IEND',b''))

class WindowsSmoke(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory(prefix='Smoke fixture Açúcar ')
        self.root=Path(self.temp.name)
        self.pkg=self.root/'immutable';self.pkg.mkdir()
        (self.pkg/'Fronglet.exe').write_bytes(b'fake release exe, never executed')
        self.out=self.root/'proof';self.calls=[];self.slugs=set()
        self.behavior={}
        self.manifest={'source':{'commit':'a'*40,'tree':'b'*40}}
        p.jsonfile(self.pkg/p.META,self.manifest)
        self.before=p.files(self.pkg)
    def tearDown(self):
        self.assertEqual(p.files(self.pkg),self.before)
        self.temp.cleanup()
    def mock_frames(self,app,width,height,count=14):
        marker=f'{width:x}'
        folder=app/'work'/('p6-interface-'+marker.zfill(32))/'pixel-gui'
        folder.mkdir(parents=True,exist_ok=True)
        for i,k in enumerate(SMOKE_STAGES[:count]):
            (folder/(k+'.png')).write_bytes(test_route_png(width,width*10//16,i))
        if count==14:p.jsonfile(folder/'receipt.json',dict(mode='mock',nativePixels=True,realModelLoads=0,
            stages=SMOKE_STAGES,crtPixelGuard=True,offscreenAudience=True,imageWidth=width,imageHeight=width*10//16,
            width=width,height=height,captureMethod='Godot viewport',closeWidth=253,normalWidth=251,usedMesh=False))
    def run_release_template(self,cmd,*,cwd,stdout,stderr,env,timeout):
        # The supplied Windows receipt reports this exact restriction in the
        # official template. A CLI res:// path would raise before any marker.
        if any(str(arg).startswith('res://') for arg in cmd):
            stdout.write(b'ERROR: Scene path was specified on the command line, but this Godot binary was compiled without support for path overrides. Aborting.\n')
            raise p.sp.CalledProcessError(1,cmd)
        log=Path(cmd[2]);tag=log.stem
        self.calls.append(tag)
        self.assertEqual(cmd[0],cwd/'Fronglet.exe')
        self.assertNotEqual(cwd,self.pkg)
        self.assertRegex(str(cwd.parent),'Açúcar')
        self.assertEqual(cmd[1],'--log-file')
        self.assertEqual(timeout,240)
        text=(cwd/'override.cfg').read_text(encoding='utf-8')
        self.assertIn('config/use_custom_user_dir=true',text)
        slug=text.split('config/custom_user_dir_name="',1)[1].split('"',1)[0]
        self.assertRegex(slug,'^Fronglet-v004-smoke-[0-9a-f]{32}$')
        self.slugs.add(slug)
        self.assertTrue(env['DOTNET_ROOT'].endswith('no-installed-dotnet'))
        if tag=='resources':
            self.assertIn('run/main_scene="'+p.SMOKE_SCENE+'"',text)
            self.assertEqual(cmd[3:],['--headless','--','--package-user='+slug])
        else:
            self.assertNotIn('run/main_scene',text)
            self.assertNotIn('--package-user='+slug,cmd)
        marker=dict((t,m) for t,_,m in p.SMOKE_ROUTES)[tag]
        how=self.behavior.get(tag,'pass')
        if tag[0].isdigit():
            if how!='no-fresh-frames':
                width,height=map(int,tag.split('x'))
                if how=='wrong-size':width,height=1024,640
                self.mock_frames(cwd,width,height,count=2 if how=='partial-nonzero' else 14)
        trace='Clipboard not used; fixture log\n'
        if how=='wrong-resource-marker':marker='text containing '+p.SMOKE_RESOURCE_OK
        log.write_text(trace+marker+'\nERROR detail from '+str(cwd/'logs'/'stack.txt')+'\n'+
                       'Call stack C:\\Users\\Unknown\\local.txt\n',encoding='utf-8')
        stdout.write(b'Process diagnostic.\nAuthorization: Bearer synthetic-do-not-return\n')
        if how in ('nonzero','partial-nonzero'):raise p.sp.CalledProcessError(17,cmd)
        if how=='timeout':raise p.sp.TimeoutExpired(cmd,timeout)
        if how=='cancelled':raise KeyboardInterrupt
        if how=='tamper':(cwd/'override.cfg').write_text('[application]\n')
        return p.sp.CompletedProcess(cmd,0)
    def smoke(self):
        with patch.object(p,'verify',return_value=self.manifest),patch.object(p,'run',side_effect=self.run_release_template):
            p._smoke_routes(self.pkg,self.out,self.manifest)
    def receipt(self):return json.loads((self.out/'smoke.json').read_text(encoding='utf-8'))
    def check_safe_evidence(self):
        for f in self.out.rglob('*'):
            if f.suffix not in ('.log','.json','.txt'):continue
            log=f.read_text(encoding='utf-8')
            for forbidden in ('Unknown\\local.txt','synthetic-do-not-return','Fronglet Açúcar 測試',str(self.root),*self.slugs):
                self.assertNotIn(forbidden,log)
    def test_only_resource_scene_overridden_then_normal_main(self):
        self.smoke()
        r=self.receipt()
        self.assertEqual(self.calls,['resources','hub-offline','960x640','1440x900'])
        self.assertEqual(len(self.slugs),1)
        self.assertEqual(r['status'],'PASS')
        self.assertTrue(r['userDataVerifiedBeforeMain'])
        self.assertTrue(r['normalMainRestored'])
        self.assertEqual(r['steps'][2]['frameCheck']['pixels'],[960,600])
        self.assertEqual(r['steps'][3]['frameCheck']['pixels'],[1440,900])
        self.check_safe_evidence()
    def test_nonzero_even_with_marker_stops_before_main(self):
        self.behavior['resources']='nonzero'
        with self.assertRaisesRegex(ValueError,'nonzero-exit'):self.smoke()
        self.assertEqual(self.calls,['resources'])
        r=self.receipt();self.assertEqual(r['status'],'FAIL')
        self.assertFalse(r['userDataVerifiedBeforeMain'])
        self.assertEqual(r['steps'][0]['exitCode'],17)
        self.assertIn('ERROR detail', (self.out/'resources.log').read_text(encoding='utf-8'))
        self.assertTrue((self.out/'resources.process.log').is_file())
        self.check_safe_evidence()
    def test_resource_marker_must_be_an_exact_line(self):
        self.behavior['resources']='wrong-resource-marker'
        with self.assertRaisesRegex(ValueError,'missing-success-marker'):self.smoke()
        self.assertEqual(self.calls,['resources'])
        self.assertFalse(self.receipt()['normalMainRestored'])
    def test_process_timeout_keeps_evidence_and_cannot_start_main(self):
        self.behavior['resources']='timeout'
        with self.assertRaisesRegex(ValueError,'timeout'):self.smoke()
        self.assertEqual(self.calls,['resources'])
        self.assertTrue((self.out/'resources.log').is_file())
        self.assertEqual(self.receipt()['steps'][0]['failure'],'timeout')
    def test_interrupt_keeps_route_receipt_and_output(self):
        self.behavior['resources']='cancelled'
        with self.assertRaises(KeyboardInterrupt):self.smoke()
        self.assertEqual(self.calls,['resources'])
        self.assertTrue((self.out/'resources.log').is_file())
        self.assertEqual(self.receipt()['steps'][0]['failure'],'cancelled')
    def test_tampered_copy_never_runs_normal_main(self):
        self.behavior['resources']='tamper'
        with self.assertRaisesRegex(ValueError,'settings missing or changed'):self.smoke()
        self.assertEqual(self.calls,['resources'])
        self.assertEqual(self.receipt()['failedPhase'],'restore-Main')
        self.assertFalse(self.receipt()['normalMainRestored'])
    def test_late_frame_failure_preserves_captures_without_promoting_pass(self):
        self.behavior['960x640']='partial-nonzero'
        with self.assertRaisesRegex(ValueError,'nonzero-exit'):self.smoke()
        r=self.receipt()
        self.assertEqual(self.calls,['resources','hub-offline','960x640'])
        self.assertEqual(r['status'],'FAIL')
        self.assertEqual(r['steps'][2]['captures'],['960x640/01-menu.png','960x640/02-world-form.png'])
        self.assertFalse((self.out/'1440x900').exists())
        self.check_safe_evidence()
    def test_stale_smaller_frames_cannot_satisfy_second_route(self):
        self.behavior['1440x900']='no-fresh-frames'
        with self.assertRaisesRegex(ValueError,'missing-or-invalid-native-frames'):self.smoke()
        r=self.receipt()
        self.assertEqual(r['steps'][2]['result'],'PASS')
        self.assertEqual(r['steps'][3]['result'],'FAIL')
        self.assertFalse(r['steps'][3]['captures'])
    def test_wrong_resolution_keeps_invalid_captures(self):
        self.behavior['960x640']='wrong-size'
        with self.assertRaisesRegex(ValueError,'missing-or-invalid-native-frames'):self.smoke()
        r=self.receipt()
        self.assertEqual(len(r['steps'][2]['captures']),15)
        self.assertEqual(r['steps'][2]['result'],'FAIL')
    def test_output_must_not_mutate_package(self):
        with self.assertRaisesRegex(ValueError,'outside the original package'):
            p._smoke_routes(self.pkg,self.pkg/'proof',self.manifest)

if __name__=='__main__':unittest.main()
