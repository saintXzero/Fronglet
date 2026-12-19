"""Small oracle self-tests, not rendered-game evidence. Real mutations run with --negative-controls."""
import copy
from pathlib import Path
import sys
import tempfile
import unittest

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "tools/pixel-icon-kit"))
import audit_plate as a


class GalleryAudit(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.src = a.source()
        cls.size = (960,640)
        cls.specs = a.page_spec(cls.size, cls.src.keys)
        cls.files = {f["file"] for f in cls.specs}
        cls.receipt = dict(schema=a.SCHEMA, client=list(cls.size), viewport=list(cls.size),
                           symbols=list(cls.src.keys), aliases=cls.src.aliases, items=len(cls.src.items),
                           frames=copy.deepcopy(cls.specs))

    def refused(self, code, fn, detail=""):
        with self.assertRaises(a.AuditError) as e:
            fn()
        self.assertEqual(e.exception.code, code)
        self.assertIn(detail,str(e.exception))

    def check_meta(self, rec=None, size=None, files=None):
        return a.check_receipt(self.receipt if rec is None else rec,
                               self.size if size is None else size,
                               self.src,self.files if files is None else files)

    def test_complete_metadata(self):
        self.assertEqual(self.check_meta(),self.specs)
        # Another legitimate surface order is not a failure; identity and slot
        # are established by explicit spec, not iteration order in receipts.
        r=copy.deepcopy(self.receipt)
        r["frames"].reverse()
        self.assertEqual(self.check_meta(r),self.specs)

    def test_wrong_expected_resolution_and_letterbox(self):
        self.refused("framing",lambda:self.check_meta(size=(1440,900)))
        for k in ("viewport","client"):
            r=copy.deepcopy(self.receipt); r[k]=[960,600]
            self.refused("framing",lambda:self.check_meta(r))

    def test_wrong_surface_or_count(self):
        for k,v in (("surface","sky"),("kind","controls"),("count",71),("first",1),("page",0)):
            r=copy.deepcopy(self.receipt);r["frames"][0][k]=v
            self.refused("pages",lambda:self.check_meta(r))

    def test_duplicate_or_missing_page(self):
        r=copy.deepcopy(self.receipt);r["frames"][0]=dict(r["frames"][1])
        self.refused("pages",lambda:self.check_meta(r))
        self.refused("pages",lambda:self.check_meta(files=self.files-{"controls.png"}))
        self.refused("pages",lambda:self.check_meta(files=self.files|{"unknown.png"}))

    def test_duplicate_and_swapped_ids(self):
        r=copy.deepcopy(self.receipt);r["symbols"][-1]=r["symbols"][-2]
        self.refused("receipt",lambda:self.check_meta(r))
        r["symbols"][-2:] = [self.src.keys[-1],self.src.keys[-2]]
        self.refused("receipt",lambda:self.check_meta(r))

    def test_future_pages_not_fixed_to_77(self):
        keys=list(range(217))
        for size in a.SIZES.values():
            specs=a.page_spec(size,keys)
            for bg in a.SURFACES:
                pages=[p for p in specs if p["surface"]==bg]
                self.assertEqual([i for p in pages for i in range(p["first"],p["first"]+p["count"])],keys)
                self.assertGreater(len(pages),1)
                for p in pages:
                    x,y=a.cell(size,p["count"]-1)
                    self.assertLessEqual(x+108,size[0])
                    self.assertLessEqual(y+48,size[1])

    def test_alpha_and_physical_dimensions(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"small.png"
            tile=Image.new("RGBA",(4,3),"#203c34")
            tile.save(p)
            self.assertEqual(a.read_frame(p,(4,3)).mode,"RGB")
            self.refused("framing",lambda:a.read_frame(p,(5,3)))
            tile.putpixel((3,2),(32,60,52,254));tile.save(p)
            self.refused("opacity",lambda:a.read_frame(p,(4,3)))

    def test_exact_pixel_cell_rejects_repeated_or_filtered_zoom(self):
        key="preset_island";size=(32,32);bg=a.SURFACES["paper"]
        def sample(key,method):
            t=self.src.glyphs[key]
            mixed=Image.new("RGB",t.size,bg)
            mixed.paste(t,(0,0),t)
            return mixed.resize(size,method)
        right=sample(key,Image.Resampling.NEAREST)
        self.assertEqual(a.check_sprite(right,(0,0),key,self.src,2,bg),0)
        for wrong in (sample("preset_woodland",Image.Resampling.NEAREST),
                      sample(key,Image.Resampling.BILINEAR), Image.new("RGB",size,bg)):
            self.refused("sprite",lambda:a.check_sprite(wrong,(0,0),key,self.src,2,bg),key)
        right.putpixel((3,4),(1,2,3))
        self.refused("sprite",lambda:a.check_sprite(right,(0,0),key,self.src,2,bg),key)

    def test_background_tolerance_has_boundary(self):
        # Transparent corner should equal the underlying physical surface.
        key="new_world";tile=self.src.glyphs[key]
        bg=a.SURFACES["dark"];img=Image.new("RGB",tile.size,bg);img.paste(tile,(0,0),tile)
        pos=next((x,y) for y in range(16) for x in range(16) if tile.getpixel((x,y))[3]==0)
        r,g,b=a.rgb(bg)
        img.putpixel(pos,(r+2,g,b))
        self.assertEqual(a.check_sprite(img,(0,0),key,self.src,1,bg),2)
        img.putpixel(pos,(r+3,g,b));self.refused("sprite",lambda:a.check_sprite(img,(0,0),key,self.src,1,bg))

    def test_nonuniform_clumps_cannot_replace_control_glyphs(self):
        for size in a.SIZES.values():
            blank=Image.new("RGB",size,a.SURFACES["sky"])
            self.refused("sprite",lambda:a.controls_frame(blank,size,self.src),"apple")

    def test_all_controls_in_bounds_and_nonoverlapping(self):
        for size in a.SIZES.values():
            cards=a.control_geometry(size,self.src)
            self.assertEqual(len(cards),len(self.src.items)+len(self.src.actions)+1)
            for i,(_,_,x,y,w,h) in enumerate(cards):
                self.assertTrue(0<=x<x+w<=size[0] and 0<=y<y+h<=size[1])
                for _,_,u,v,p,q in cards[:i]:
                    self.assertFalse(max(u,x)<min(u+p,x+w) and max(v,y)<min(v+q,y+h))


if __name__=="__main__":
    unittest.main()
