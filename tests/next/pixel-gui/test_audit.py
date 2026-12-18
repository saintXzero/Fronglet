"""Negative controls for accepting only renderer evidence with honest sizing."""
import importlib.util
import json
from pathlib import Path
import struct
import tempfile
import unittest
import zlib

MOD=Path(__file__).resolve().parents[3]/"tools/pixel-gui-acceptance/audit.py"
spec=importlib.util.spec_from_file_location("pixel_gui_route_audit", MOD)
audit=importlib.util.module_from_spec(spec); spec.loader.exec_module(audit)

def png(w,h,value):
    def chunk(tag,data):
        return struct.pack(">I",len(data))+tag+data+struct.pack(">I",zlib.crc32(tag+data))
    return (b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",w,h,8,2,0,0,0))
            +chunk(b"tEXt",b"fixture\0"+b"x"*250)
            +chunk(b"IDAT",zlib.compress((b"\0"+bytes([value,0,0])*w)*h))+chunk(b"IEND",b""))

class PixelAudit(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup);self.p=Path(self.temp.name)
        self.r=dict(mode="mock",nativePixels=True,realModelLoads=0,stages=audit.STAGES,imageWidth=12,imageHeight=8,width=12,height=8,
                    captureMethod="dedicated X11 client rectangle",closeWidth=200,normalWidth=150,usedMesh=False,crtPixelGuard=True,offscreenAudience=True)
        self.write();self.img=[self.p/(s+".png") for s in audit.STAGES]
        for n,f in enumerate(self.img):f.write_bytes(png(12,8,n))
    def write(self): (self.p/"receipt.json").write_text(json.dumps(self.r))
    def test_synthetic_auditor_only(self):
        self.assertEqual(audit.inspect(self.p,True)["frames"],14)
    def test_missing_frame(self):
        self.img[-1].unlink()
        with self.assertRaises((ValueError,FileNotFoundError)):audit.inspect(self.p)
    def test_duplicate(self):
        self.img[-1].write_bytes(self.img[0].read_bytes())
        with self.assertRaisesRegex(ValueError,"Duplicate"):audit.inspect(self.p)
    def test_larger_or_reframed_payload(self):
        self.img[-1].write_bytes(png(16,8,0))
        with self.assertRaisesRegex(ValueError,"image"):audit.inspect(self.p)
    def test_letterbox(self):
        self.r.update(width=14,captureMethod="Godot viewport");self.write()
        self.assertEqual(audit.inspect(self.p)["client"],(14,8))
        with self.assertRaisesRegex(ValueError,"framing"):audit.inspect(self.p,True)
    def test_faked_headless_or_eager(self):
        for changes in (dict(nativePixels=False),dict(realModelLoads=1),dict(stages=audit.STAGES[:-1]),dict(mode="live")):
            saved=dict(self.r);self.r.update(changes);self.write()
            with self.assertRaises(ValueError):audit.inspect(self.p)
            self.r=saved
    def test_bare_unique_frames_do_not_verify_crt(self):
        for key in ("crtPixelGuard","offscreenAudience"):
            self.r[key]=False;self.write()
            with self.assertRaisesRegex(ValueError,"control"):audit.inspect(self.p)
            self.r[key]=True
    def test_oversize_caption(self):
        self.r.update(closeWidth=1000);self.write()
        with self.assertRaisesRegex(ValueError,"width"):audit.inspect(self.p)

if __name__=="__main__":unittest.main()
