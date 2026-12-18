"""Mutation controls for the optional native PNG palette audit; no synthetic image is shipping proof."""
from pathlib import Path
import sys,tempfile,unittest
try: from PIL import Image,ImageDraw
except ImportError: Image=None
sys.path.insert(0,str(Path(__file__).resolve().parents[3]/'tools/pixel-gui-acceptance'))
if Image is not None: import audit_sky

@unittest.skipIf(Image is None,'Native color audit uses optional test-only Pillow')
class SkyMaskControls(unittest.TestCase):
    def test_paper_with_ink_only_inside_text_region(self):
        im=Image.new('RGB',(960,600),'#E7F4FB')
        with self.assertRaisesRegex(ValueError,'text ink'):audit_sky.check_region(im,'02-world-form')
        d=ImageDraw.Draw(im);d.rectangle((0,0,110,110),fill='#20374A')
        with self.assertRaisesRegex(ValueError,'text ink'):audit_sky.check_region(im,'02-world-form')
        d.rectangle((345,195,500,200),fill='#20374A')
        self.assertGreater(audit_sky.check_region(im,'02-world-form')['ink'],0)
    def test_old_dark_panel_even_with_valid_ink_fails(self):
        im=Image.new('RGB',(1440,900),'#17372C')
        ImageDraw.Draw(im).rectangle((490,300,800,312),fill='#20374A')
        with self.assertRaisesRegex(ValueError,'light panel'):audit_sky.check_region(im,'03-model-form')
    def test_low_contrast_cream_on_light_fails(self):
        im=Image.new('RGB',(960,600),'#E7F4FB')
        ImageDraw.Draw(im).rectangle((370,230,550,240),fill='#FFF5DF')
        with self.assertRaisesRegex(ValueError,'text ink'):audit_sky.check_region(im,'02-world-form')
    def test_letterbox_samples_same_pixels(self):
        im=Image.new('RGB',(960,600),'#E7F4FB')
        ImageDraw.Draw(im).rectangle((345,195,500,200),fill='#20374A')
        outer=Image.new('RGB',(960,640));outer.paste(im,(0,20))
        a=audit_sky.check_region(im,'02-world-form');b=audit_sky.check_region(outer,'02-world-form')
        for k in ('ink','light','samples'):self.assertEqual(a[k],b[k])
        self.assertEqual(a['region'][1]+20,b['region'][1])
    def test_unrecognized_framing_fails(self):
        with self.assertRaisesRegex(ValueError,'framing'):audit_sky.viewport_box((1920,1080))

    def make_cues(self):
        tmp=tempfile.TemporaryDirectory();self.addCleanup(tmp.cleanup);p=Path(tmp.name)
        rest=Image.new('RGB',(140,36),'#F9FDFF');rest.save(p/'cue-name-rest.png')
        sel=rest.copy();d=ImageDraw.Draw(sel)
        d.rectangle((15,12,65,21),fill='#375A73');d.rectangle((20,13,30,18),fill='#FFF5DF')
        d.rectangle((3,4,5,12),fill='#154D78');sel.save(p/'cue-name-selection.png')
        num=Image.new('RGB',(140,36),'#C6DCE7')
        ImageDraw.Draw(num).rectangle((12,13,16,19),fill='#4B5C69');num.save(p/'cue-adults-readonly.png')
        return p
    def test_selected_fill_without_glyphs_is_not_proof(self):
        p=self.make_cues();self.assertGreater(audit_sky.cue_counts(p)['selectedTextPixels'],2)
        f=p/'cue-name-selection.png'
        with Image.open(f) as im: a=im.copy()
        ImageDraw.Draw(a).rectangle((20,13,30,18),fill='#375A73');a.save(f)
        with self.assertRaisesRegex(ValueError,'selected name'):audit_sky.cue_counts(p)
    def test_focus_brackets_are_required_beyond_selection_fill(self):
        p=self.make_cues();f=p/'cue-name-selection.png'
        with Image.open(f) as im:a=im.copy()
        ImageDraw.Draw(a).rectangle((3,4,5,12),fill='#F9FDFF');a.save(f)
        with self.assertRaisesRegex(ValueError,'focus'):audit_sky.cue_counts(p)
    def test_uneditable_digit_cannot_disappear_into_its_plate(self):
        p=self.make_cues();f=p/'cue-adults-readonly.png'
        with Image.open(f) as im:a=im.copy()
        ImageDraw.Draw(a).rectangle((12,13,16,19),fill='#E7F4FB');a.save(f)
        with self.assertRaisesRegex(ValueError,'read-only digit'):audit_sky.cue_counts(p)

    def test_erasing_last_s_or_ellipsis_breaks_the_native_pixel_check(self):
        for removed in (0,1):
            im=Image.new('RGB',(140,70),'#FFF5DF');d=ImageDraw.Draw(im);probes=[]
            for j,glyph in enumerate(('hint_final_s','body_ellipsis','hint_final_s','body_ellipsis')):
                x,y=3+27*j,14
                d.rectangle((x+1,y+3,x+3,y+5),fill='#20374A')
                probes.append(dict(glyph=glyph,x=x,y=y,w=9,h=12,ink=9,paper=99))
            self.assertEqual(len(audit_sky.caption_tails(im,probes)),4)
            x=probes[removed]['x'];d.rectangle((x,14,x+8,25),fill='#FFF5DF')
            with self.assertRaisesRegex(ValueError,'terminal glyph'):audit_sky.caption_tails(im,probes)

    def test_tiny_status_cannot_pass_on_a_large_plate(self):
        im=Image.new('RGB',(140,70),'#FFF5DF');d=ImageDraw.Draw(im)
        d.rectangle((19,22,65,27),fill='#20374A')
        # A reported 14 px font is not evidence that the actual letters survived.
        with self.assertRaisesRegex(ValueError,'glyph height'):
            audit_sky.notice_rows(im,dict(x=12,y=12,w=100,h=32,nominal=14,tallest=6,occupied=6,paper=3200-47*6))
        d.rectangle((19,22,65,31),fill='#20374A')
        self.assertEqual(audit_sky.notice_rows(im,dict(x=12,y=12,w=100,h=32,nominal=14,tallest=10,occupied=10,paper=3200-47*10))['longestInkBand'],10)


    def test_expired_status_cannot_certify_lake_or_terrain(self):
        # The old ink-only check called every row here text. Even a plausible receipt
        # and a dark band surrounded by bright scenery must not replace the paper.
        im=Image.new('RGB',(140,70),'#2E4D55')
        probe=dict(x=12,y=12,w=100,h=32,nominal=14,tallest=32,occupied=32,paper=0)
        with self.assertRaisesRegex(ValueError,'paper missing'):
            audit_sky.notice_rows(im,probe)
        d=ImageDraw.Draw(im);d.rectangle((12,12,111,43),fill='#A4AF74')
        d.rectangle((19,22,65,31),fill='#20374A')
        with self.assertRaisesRegex(ValueError,'paper missing'):
            audit_sky.notice_rows(im,dict(probe,tallest=10,occupied=10))

    def test_paper_plate_needs_a_text_sized_band(self):
        im=Image.new('RGB',(140,70),'#FFF5DF');d=ImageDraw.Draw(im)
        probe=dict(x=12,y=12,w=100,h=32,nominal=14,tallest=0,occupied=0,paper=3200)
        with self.assertRaisesRegex(ValueError,'glyph height'):
            audit_sky.notice_rows(im,probe)
        d.rectangle((19,17,25,38),fill='#20374A')
        with self.assertRaisesRegex(ValueError,'glyph height'):
            audit_sky.notice_rows(im,dict(probe,tallest=22,occupied=22,paper=3200-7*22))
