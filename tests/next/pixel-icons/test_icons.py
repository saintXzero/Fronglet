"""Pure data checks. Run: python -m unittest discover -s tests/next/pixel-icons -v"""
import hashlib,sys,unittest
from pathlib import Path
root=Path(__file__).resolve().parents[3];sys.path.insert(0,str(root/'tools/pixel-icon-kit'))
from bake import generate, read_masks, read_aliases
from inventory import build
class IconData(unittest.TestCase):
    def setUp(self):self.palette,self.tiles=read_masks()
    def test_art_identity_and_bakes(self):
        for path,expected in generate()[0].items():self.assertEqual(path.read_bytes(),expected,path.name)
    def test_all_item_and_building_ids(self):
        d=build()
        self.assertEqual(len(next(g['keys'] for g in d['routes'] if 'ItemCatalog.Kinds' in g['route'])),13)
        self.assertEqual(set(next(g['keys'] for g in d['routes'] if g['source'].endswith('/GameplaySystems.cs'))),{'house','town_hall','workshop','restaurant'})
        for k in ['weapon','knife','apple','mushroom','raw_fish','cooked_fish']:self.assertIn(k,self.tiles)
    def test_real_silhouette_differences(self):
        for a,b in [('weapon','knife'),('raw_fish','cooked_fish'),('mushroom','apple'),('town_hall','house'),('cooked_fish','stew')]:
            ra=''.join(self.tiles[a]); rb=''.join(self.tiles[b]); silhouette=sum((x=='.')!=(y=='.') for x,y in zip(ra,rb))
            self.assertGreaterEqual(silhouette,10,(a,b))
            self.assertGreaterEqual(sum(x!=y for x,y in zip(ra,rb)),40,(a,b))
    def test_contrast_on_both_panels(self):
        def luminance(rgb):
            srgb=[int(rgb[i:i+2],16)/255 for i in [0,2,4]]
            lin=[s/12.92 if s<=.04045 else ((s+.055)/1.055)**2.4 for s in srgb]
            return sum(c*w for c,w in zip(lin,[.2126,.7152,.0722]))
        for key,rr in self.tiles.items():
            fill=[luminance(self.palette[v]) for row in rr for v in row if v!='.']
            for bg in ['203c34','f2e6b9']:
                b=luminance(bg)
                count=sum((max(v,b)+.05)/(min(v,b)+.05)>=3 for v in fill)
                self.assertGreaterEqual(count,12,(key,bg,count))
    def test_bounded_aliases_and_fallback(self):
        aliases=read_aliases(self.tiles);self.assertEqual(aliases['models'],'cube');self.assertIn('missing',self.tiles);self.assertNotIn('weapon',aliases)
        self.assertTrue(all(v in self.tiles for v in aliases.values()))
if __name__=='__main__':unittest.main()
