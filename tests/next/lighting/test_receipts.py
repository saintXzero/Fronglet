"""Synthetic *negative validator tests*, not native rendering evidence."""
import hashlib, importlib.util, json, struct, tempfile, unittest, zlib
from pathlib import Path
root=Path(__file__).resolve().parents[3]
spec=importlib.util.spec_from_file_location("light_audit", root/"tools"/"hd2d-light-budget"/"audit_lighting.py")
audit=importlib.util.module_from_spec(spec); spec.loader.exec_module(audit)
class Controls(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup);self.p=Path(self.temp.name)
        (self.p/"frozen-world.json").write_bytes(b"synthetic audit fixture, NOT render")
        for arm in ("light-control","light-next"):
            f=self.p/"2x1"/arm; f.mkdir(parents=True)
            data=b"\0"+(b"\x55\x22\x33"*2 if arm=="light-control" else b"\x11\x55\x33"*2)
            def chunk(k,v):return struct.pack(">I",len(v))+k+v+struct.pack(">I",zlib.crc32(k+v))
            png=b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",2,1,8,2,0,0,0))+chunk(b"IDAT",zlib.compress(data))+chunk(b"IEND",b"")
            caps=[]
            for n in ("meadow-normal","night","pan-zoom","stone-lift","actor-behind-tree","hub-cleanup"):
                (f/(n+".png")).write_bytes(png)
                caps.append(dict(filename=n+".png",width=2,height=1,actualRenderer="forward_plus",sha256=hashlib.sha256(png).hexdigest(),
                                 preview=n!="hub-cleanup",worldTime=0,zoom=1.45,cameraX=1,cameraY=1))
            (f/"receipt.json").write_text(json.dumps(dict(arm="candidate",fixtureSha256=audit.digest(self.p/"frozen-world.json"),
                renderer="forward_plus",captures=caps,timings=[dict(stage="frozen",warmup=30,frames=60,frameMsP95=1,graphics=dict(Available=False))],checks=["synthetic"])))
            (self.p/("2x1-"+arm+".log")).write_text("FRONGLET_HD2D_WORLD_PROOF_OK\n"+("FRONGLET_LIGHT_NEXT_MOUNT" if arm=="light-next" else ""))
    def test_matched_format(self):self.assertIsNone(audit.compare(self.p,"2x1")[0]["control_engine_tracked_bytes"])
    def test_missing_mount(self):
        (self.p/"2x1-light-next.log").write_text("FRONGLET_HD2D_WORLD_PROOF_OK")
        with self.assertRaisesRegex(ValueError,"marker"):audit.compare(self.p,"2x1")
    def test_changed_world_time(self):
        p=self.p/"2x1/light-next/receipt.json";r=json.loads(p.read_text());r["captures"][0]["worldTime"]=35;p.write_text(json.dumps(r))
        with self.assertRaisesRegex(ValueError,"unmatched worldTime"):audit.compare(self.p,"2x1")
    def test_modified_capture(self):
        (self.p/"2x1/light-control/meadow-normal.png").write_bytes(b"wrong")
        with self.assertRaisesRegex(ValueError,"altered PNG"):audit.compare(self.p,"2x1")
if __name__=="__main__":unittest.main()
