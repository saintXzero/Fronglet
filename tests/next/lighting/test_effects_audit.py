from pathlib import Path
import importlib.util
import unittest
try:
    from PIL import Image
except ImportError:
    Image=None

@unittest.skipIf(Image is None,"native optical readback audit requires Pillow")
class OpticalPixels(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        p=Path(__file__).resolve().parents[3]/"tools/hd2d-light-budget/audit_effects.py"
        spec=importlib.util.spec_from_file_location("effects_audit",p);module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module);cls.delta=staticmethod(module.delta)
    def test_subthreshold_not_hidden(self):
        a=Image.new("RGB",(2,1));b=a.copy();b.putpixel((0,0),(0,2,0));b.putpixel((1,0),(0,0,9))
        self.assertEqual(self.delta(a,b),{"pixelsOver2":1,"sumLargestChannelDelta":11,"maxChannelDelta":9})
    def test_no_false_sealed_difference(self):
        image=Image.new("RGB",(3,4),(2,7,1));self.assertEqual(self.delta(image,image)["maxChannelDelta"],0)
    def test_wrong_size(self):
        with self.assertRaises(ValueError):self.delta(Image.new("RGB",(2,1)),Image.new("RGB",(1,2)))
