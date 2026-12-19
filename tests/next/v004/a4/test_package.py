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

if __name__=='__main__':unittest.main()
