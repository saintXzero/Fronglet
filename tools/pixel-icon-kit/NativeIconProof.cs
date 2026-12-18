using Godot;
using Fronglet.UI;
using Fronglet.Simulation;
using System.Security.Cryptography;

namespace Fronglet.PixelProof;

// Instrumented build only. Headless checks deliberately do not claim a framebuffer.
public partial class NativeIconProof : Control
{
    private static void Assert(bool ok, string detail) { if (!ok) throw new Exception(detail); }

    public override async void _Ready()
    {
        try
        {
            string[] args = OS.GetCmdlineUserArgs();
            bool structural = args.Contains("--icons-structure-only"), gameScale = args.Contains("--icons-game-scale");
            if (!gameScale) GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.Disabled;
            TextureFilter = TextureFilterEnum.Nearest; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            // The headless display driver reports a fixed 64×64 window even
            // with --resolution. Lay out real controls at an explicit size,
            // without claiming a display capture or changing production settings.
            var (width,height) = DisplayServer.WindowGetSize();
            if (structural) {
                var layout = args.FirstOrDefault(x=>x.StartsWith("--icons-layout="));
                (width,height) = layout switch { "--icons-layout=960x640" => (960,640),
                    "--icons-layout=1440x900" => (1440,900), _ => throw new Exception("Choose --icons-layout=960x640 or 1440x900") };
                SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft); Size = new(width,height);
            }
            string stem = args.FirstOrDefault(s => s.StartsWith("--icons-output="))?[15..] ?? "";
            if (!structural && stem.Length == 0) throw new Exception("Pass -- --icons-output=<absolute temporary PNG>");
            var atlas = ((AtlasTexture)GameIcons.Get("apple")).Atlas;
            var seen = new HashSet<Rect2>();
            foreach (string k in FieldNoteGlyphs.Ids)
            {
                var t = (AtlasTexture)GameIcons.Ui(k);
                Assert(ReferenceEquals(GameIcons.Get(k),t) && ReferenceEquals(t.Atlas,atlas) && seen.Add(t.Region)
                    && t.Region.Size == new Vector2(16,16) && t.FilterClip, "Invalid region " + k);
            }
            var missing = GameIcons.Get("missing"); for (int i=0;i<1000;i++)
                Assert(ReferenceEquals(missing,GameIcons.Ui("unknown_"+i)), "Unbounded misses");
            // Use the editable public key map, rather than deriving expected targets
            // from the managed resolver that is being exercised.
            int aliases = 0;
            foreach (string line in Godot.FileAccess.GetFileAsString("res://assets/gui/icons/aliases.tsv").Split('\n'))
            {
                string text = line.Trim(); if (text.Length == 0 || text.StartsWith('#')) continue;
                var cols = text.Split('\t');
                Assert(cols.Length == 2 && !ReferenceEquals(missing, GameIcons.Get(cols[1]))
                    && ReferenceEquals(GameIcons.Ui(cols[0]), GameIcons.Get(cols[1])), "Alias drift " + text);
                aliases++;
            }
            Assert(aliases == 29 && seen.Count == 71 && ItemCatalog.Kinds.Length == 13, "Catalogue counts");
            var productionTiles = new List<ItemTile>(); var buildings = new List<ActionTile>();
            // Seven inventory columns plus two action columns. All two-line labels,
            // quantities and selected states now fit the real 640px proof client.
            int itemPitch = Math.Clamp((int)(width * .71f / 7f),86,125);
            int actionX = 12 + itemPitch*7, actionPitch = Math.Min(154,(width-actionX-8)/2);
            for (int i=0;i<ItemCatalog.Kinds.Length;i++)
            {
                Assert(!ReferenceEquals(missing,GameIcons.Get(ItemCatalog.Kinds[i])), "Unknown real item");
                var tile = new ItemTile {Kind=ItemCatalog.Kinds[i],Quantity=i==1 ? "∞" : i==8 ? "120" : (i+1).ToString(),
                    ReadOnly=i<7, Compact=true, Equipped=i==9};
                tile.Position = new(12+(i%7)*itemPitch,384+(i/7)*120);
                tile.Size = new(itemPitch-4,116); AddChild(tile); productionTiles.Add(tile);
                Assert(tile.AccessibilityName == tile.Kind.Replace('_',' ') && tile.TooltipText.Contains(tile.Quantity)
                    && tile.TextureFilter == TextureFilterEnum.Nearest && tile.FocusMode == (i<7?FocusModeEnum.None:FocusModeEnum.All),
                    "Item accessibility/focus/filter: " + tile.Kind);
                Assert(tile.AccessibilityDescription.Contains("equipped") == tile.Equipped, "Equipped accessibility state");
            }
            var future = new ItemTile { Kind="unlisted_relic", Quantity="0", Compact=true, Disabled=true,
                Position=new(12+6*itemPitch,504), Size=new(itemPitch-4,116) };
            AddChild(future); Assert(ReferenceEquals(missing,GameIcons.Get(future.Kind)) && future.AccessibilityName=="unlisted relic" &&
                future.TooltipText.Contains("unlisted relic"), "Future tile must keep its own intelligible name");
            int n=0; foreach (string s in new[]{"house","town_hall","workshop","restaurant"})
            {
                var a=new ActionTile { Glyph=s, Caption=s.Replace('_',' '), Detail="Place", Selected=n==1,
                    Position=new(actionX+(n%2)*actionPitch,384+(n/2)*120), Size=new(actionPitch-4,106) };
                n++; AddChild(a); buildings.Add(a);
                Assert(!ReferenceEquals(missing, GameIcons.Get(s)) && a.FocusMode==FocusModeEnum.All
                    && a.AccessibilityName == a.Caption && a.AccessibilityDescription.Contains("selected") == a.Selected,
                    "Building action accessibility mapping: " + s);
            }
            buildings[0].GrabFocus();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(buildings[0].HasFocus() && !buildings[0].Selected && buildings[1].Selected && !buildings[1].HasFocus(),
                "Focus and selected/comparison enrollment");
            productionTiles[0].Quantity="20";
            Assert(productionTiles[0].AccessibilityDescription.Contains("20") && productionTiles[0].TooltipText.Contains("20"), "Updated count");
            productionTiles[9].Equipped=false; Assert(!productionTiles[9].AccessibilityDescription.Contains("equipped"), "Equipped unset");
            productionTiles[9].Equipped=true;
            buildings[1].Selected=false; Assert(!buildings[1].AccessibilityDescription.Contains("selected"), "Action deselection");
            buildings[1].Selected=true;
            foreach (var t in productionTiles)
            {
                var name=t.GetNode<Label>("ItemNameLabel"); var q=t.GetNode<Label>("QuantityLabel");
                Assert(name.Text==t.Kind.Replace('_',' ') && q.Text==t.Quantity && name.GetThemeFontSize("font_size")>=16
                    && name.GetLineCount()<=2 && name.GetLineCount()>=1, "Full-size label lost: "+t.Kind);
                var f=name.GetThemeFont("font"); int fontSize=name.GetThemeFontSize("font_size");
                Assert(name.GetLineHeight()*name.GetLineCount() <= name.Size.Y+1 && name.Text.Split(' ').All(word =>
                    f.GetStringSize(word,fontSize:fontSize).X <= name.Size.X+1), "Label does not fit: "+t.Kind);
                Assert(q.Position.Y+q.Size.Y<=29 && name.Position.Y >= 61 && !t.GetGlobalRect().Intersects(buildings[0].GetGlobalRect()),
                    $"Overlapping tile regions: {t.Kind} tile={t.GetGlobalRect()} building={buildings[0].GetGlobalRect()} name={name.GetRect()} q={q.GetRect()} window={width}x{height}");
            }
            foreach (var a in buildings)
                Assert(a.GetNode<Label>("CaptionLabel").Text==a.Caption && a.GetNode<Label>("DetailLabel").Text==a.Detail
                    && a.Position.Y+a.Size.Y<=height && a.Position.X+a.Size.X<=width &&
                    a.GetThemeStylebox("focus")!=a.GetThemeStylebox("normal"), "Building labels/bounds/focus");
            if (structural)
                GD.Print($"FRONGLET_PIXEL_ICONS_STRUCTURE_OK layout={width}x{height} keys={seen.Count} aliases={aliases} items={productionTiles.Count} buildings={n} misses=1000 nativePixels=not-read");
            else
            {
                using var bits=atlas.GetImage();
                string hash=Convert.ToHexString(SHA256.HashData(bits.GetData())).ToLowerInvariant();
                Assert(hash==FieldNoteGlyphs.AtlasSha256,"Decoded runtime atlas mismatch: "+hash);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var shot=GetViewport().GetTexture().GetImage();
                int expectedHeight = gameScale && width==960 && height==640 ? 600 : height;
                Assert(shot.GetWidth()==width && shot.GetHeight()==expectedHeight && shot.SavePng(stem)==Error.Ok, "Native capture failed");
                Assert(future.GetNode<Label>("ItemNameLabel").GetThemeColor("font_color").IsEqualApprox(FieldTilePaint.DisabledInk),
                    "Disabled future tile ink");
                GD.Print($"FRONGLET_PIXEL_ICONS_OK actual={shot.GetWidth()}x{shot.GetHeight()} window={width}x{height} projectScale={gameScale} keys={seen.Count} aliases={aliases} misses=1000 items={productionTiles.Count} buildings={n} sha256={hash}");
            }
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero,Size),new Color(SkyPalette.Sky));
        int i=0,w=(int)GetViewportRect().Size.X; int pitch=Math.Min(145,(w-16)/8);
        foreach (string key in FieldNoteGlyphs.Ids)
        {
            int x=8+i%8*pitch, y=5+i/8*42;
            DrawRect(new(x,y,16,16),new Color("203c34")); // dark regression control
            DrawRect(new(x+19,y,16,16),new Color(SkyPalette.Cloud));
            DrawRect(new(x+38,y,16,16),new Color(SkyPalette.Honey));
            DrawRect(new(x+80,y,32,32),new Color(SkyPalette.Paper));
            var icon=GameIcons.Get(key);
            foreach (int d in new[]{0,19,38,57}) DrawTexture(icon,new(x+d,y));
            DrawTextureRect(icon,new(x+80,y,32,32),false);
            DrawString(ThemeDB.FallbackFont,new(x,y+38),key.Replace('_',' '),HorizontalAlignment.Left,108,11,new Color(SkyPalette.Ink)); i++;
        }
    }
}
