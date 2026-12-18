"""Negative controls for the offline image/receipt auditor; no Godot or third-party dependency."""
import hashlib, json, struct, sys, tempfile, unittest, zlib
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[3]/"tools"/"hd2d-world-acceptance"))
from audit import audit,png

def chunk(tag,b):
    return struct.pack(">I",len(b))+tag+b+struct.pack(">I",zlib.crc32(tag+b)&0xffffffff)
def encode(w,h,extra=b""):
    raw=b"".join(b"\x00"+bytes((70,84,31,255))*w for _ in range(h))+extra
    return (b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",w,h,8,6,0,0,0))+
            chunk(b"IDAT",zlib.compress(raw))+chunk(b"IEND",b""))
class ImageAudit(unittest.TestCase):
    def setUp(self):
        self.t=tempfile.TemporaryDirectory();self.root=Path(self.t.name);self.f=self.root/"unit.png";self.f.write_bytes(encode(3,2))
    def tearDown(self): self.t.cleanup()
    def test_hash_exact_file(self):self.assertEqual(png(self.f,(3,2)),hashlib.sha256(self.f.read_bytes()).hexdigest())
    def test_size_not_scaled(self):
        with self.assertRaises(ValueError): png(self.f,(6,4))
    def test_reject_invalid_crc(self):
        b=bytearray(self.f.read_bytes());b[-1]^=1;self.f.write_bytes(b)
        with self.assertRaisesRegex(ValueError,"CRC"): png(self.f,(3,2))
    def test_reject_trailing_pixel_inflate(self):
        self.f.write_bytes(encode(3,2,b"X"))
        with self.assertRaisesRegex(ValueError,"length"): png(self.f,(3,2))
    def test_reject_synthetic_or_headless_receipt(self):
        dir=self.root/"original-960x640-n6";dir.mkdir();(dir/"receipt.json").write_text(json.dumps(dict(schema="fronglet-hd2d-six-proof/1", arm="original",pop=6,seed=4317,actualModelCalls=0,evidence="headless-mechanics-no-pixels")))
        with self.assertRaisesRegex(ValueError,"native"): audit(self.root,"960x640",6)
if __name__=="__main__":unittest.main()
