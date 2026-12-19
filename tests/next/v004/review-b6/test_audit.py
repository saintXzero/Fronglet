"""Mutation checks for full outer coverage and cross-checking the shipped artifact's own claims."""
import hashlib, importlib.util, io,json,unittest,zipfile
from pathlib import Path
src=Path(__file__).resolve().parents[4]/'tools/v004/review-b6/audit.py'
spec=importlib.util.spec_from_file_location('b6_audit',src); mod=importlib.util.module_from_spec(spec);spec.loader.exec_module(mod)
H='a'*40;T='b'*40
def dump(x): return json.dumps(x).encode()
def pack(mapping,checksum=True,omit=None):
    files=dict(mapping)
    if checksum:
        files[mod.SHA]=(''.join(f'{mod.digest(v)}  {k}\n' for k,v in files.items() if k!=omit)).encode()
    b=io.BytesIO()
    with zipfile.ZipFile(b,'w') as z:
        for k,v in files.items():z.writestr(k,v)
    return b.getvalue()
def package_nested(commit=H,tree=T,orphan=False):
    data={'Fronglet.exe':b'fixture e','Fronglet.pck':b'fixture p'}
    man={'source':{'commit':commit,'tree':tree},'version':'0.04','files':{n:mod.digest(v) for n,v in data.items()}}
    if orphan:data['orphan.txt']=b'missing inventory'
    return pack(dict(data,**{'PACKAGE.json':dump(man)}),checksum=False)
def envelope(nested=None,**change):
    obj={'source':{'commit':H,'tree':T},'overall':'PARTIAL','gates':{
         'G'+str(i):{'status':'NOT RUN','evidence':[],'limitations':['synthetic envelope']} for i in range(9)}}
    files={}
    if nested is None:
        obj['artifact']={'status':'NOT BUILT','path':None,'sha256':None,'sourceCommit':None}
    else:
        ap='artifacts/Fronglet.zip';files[ap]=nested
        obj['artifact']={'status':'BUILT','sourceCommit':H,'path':ap,'sha256':mod.digest(nested)}
    obj.update(change)
    files['release/READINESS.json']=dump(obj)
    return files
class Coverage(unittest.TestCase):
    def cover(self,data):
        with zipfile.ZipFile(io.BytesIO(data)) as z:return mod.coverage(z)
    def live(self,data):
        with zipfile.ZipFile(io.BytesIO(pack(data))) as z:return mod.live_proof(z,'release/READINESS.json',H,T)
    def test_complete(self):self.assertEqual(self.cover(pack({'data/a':b'OK'})),{'data/a',mod.SHA})
    def test_omitted_member(self):
        with self.assertRaises(ValueError):self.cover(pack({'data/a':b'OK'},omit='data/a'))
    def test_wrong_digest(self):
        with self.assertRaises(ValueError):self.cover(pack({'data/a':b'NEW',mod.SHA:('1'*64+'  data/a\n').encode()},False))
    def test_invalid_relative(self):self.assertFalse(mod.rel('../elsewhere'))
    def test_duplicate_json_field(self):
        with self.assertRaises(ValueError):mod.obj(b'{"G0":"pass","G0":"fail"}')
    def test_correct_inner_source(self):self.assertTrue(self.live(envelope(package_nested())))
    def test_outer_label_hides_old_inner_commit(self):
        with self.assertRaises(ValueError):self.live(envelope(package_nested(commit='d'*40)))
    def test_outer_label_hides_old_inner_tree(self):
        with self.assertRaises(ValueError):self.live(envelope(package_nested(tree='f'*40)))
    def test_nested_orphan(self):
        with self.assertRaises(ValueError):self.live(envelope(package_nested(orphan=True)))
    def test_absence(self):self.assertFalse(self.live(envelope()))
    def test_hidden_artifact(self):
        f=envelope();f['artifacts/old.zip']=b'unlisted'
        with self.assertRaises(ValueError):self.live(f)
    def test_ready_absence(self):
        with self.assertRaises(ValueError):self.live(envelope(overall='READY'))
    def test_readiness_wrong_commit(self):
        with self.assertRaises(ValueError):self.live(envelope(source={'tree':T,'commit':'0'*40}))
if __name__=='__main__':unittest.main()
