import copy, hashlib, importlib.util, json, tempfile, unittest
from pathlib import Path
src=Path(__file__).resolve().parents[4]/'tools/v004/a6/validate-readiness.py'
spec=importlib.util.spec_from_file_location('validate_v004',src); mod=importlib.util.module_from_spec(spec);spec.loader.exec_module(mod)

class Readiness(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name);(self.root/'release').mkdir();(self.root/'validation').mkdir()
        (self.root/'validation/report.json').write_text('{"scope":"fixture"}');(self.root/'artifacts').mkdir()
        self.c='1'*40; self.t='2'*40
        self.v=dict(schema=1,version='0.04',overall='PARTIAL',source={'commit':self.c,'tree':self.t},platform={'os':'fixture','architecture':'x64'},
                    tools={'godot':'fixture','dotnet':'fixture'},runtime={'llama':'not available','models':'not measured'},
                    artifact={'status':'NOT BUILT','path':None,'sha256':None,'sourceCommit':None},
                    gates={f'G{i}':dict(status='NOT RUN',evidence=[],limitations=['no hardware']) for i in range(9)},blockers=['Windows'])
    def write(self): (self.root/'release/READINESS.json').write_text(json.dumps(self.v))
    def check(self): self.write();return mod.validate(self.root,self.c,self.t)
    def reject(self):self.write();self.assertRaises((ValueError,OSError),mod.validate,self.root,self.c,self.t)
    def test_partial(self): self.assertEqual(self.check()['gatesPassed'],0)
    def test_unknown_status(self): self.v['gates']['G5']['status']='seems good';self.reject()
    def test_pass_requires_evidence(self): self.v['gates']['G4']['status']='PASS';self.reject()
    def test_self_evidence(self): self.v['gates']['G4']['evidence']=['release/READINESS.json'];self.reject()
    def test_missing_evidence(self): self.v['gates']['G0']['evidence']=['validation/lost.json'];self.reject()
    def test_traversal(self): self.v['gates']['G0']['evidence']=['validation/../release/READINESS.json'];self.reject()
    def test_missing_gate(self): self.v['gates'].pop('G7');self.reject()
    def test_explicit_blockers(self): self.v['blockers']=[];self.reject()
    def test_mismatch(self): self.v['source']['tree']='0'*40;self.reject()
    def test_built_or_not(self): self.v['artifact']['sha256']='a'*64;self.reject()
    def test_ready_requires_all(self): self.v['overall']='READY';self.v['blockers']=[];self.reject()
    def test_artifact_hash(self):
        file=self.root/'artifacts/game.zip';file.write_bytes(b'fixture')
        self.v['artifact']=dict(status='BUILT',path='artifacts/game.zip',sha256='a'*64,sourceCommit=self.c);self.reject()
        self.v['artifact']['sha256']=hashlib.sha256(file.read_bytes()).hexdigest()
        self.v.update(overall='READY',blockers=[],gates={f'G{i}':dict(status='PASS',evidence=['validation/report.json'],limitations=[]) for i in range(9)})
        self.assertEqual(self.check()['gatesPassed'],9)
        file.write_bytes(b'changed');self.reject()
    def test_dedup_keys(self):
        self.write();file=self.root/'release/READINESS.json';file.write_text(file.read_text().replace('"G3":','"G1":',1));self.assertRaises(ValueError,mod.validate,self.root)
if __name__=='__main__':unittest.main()
