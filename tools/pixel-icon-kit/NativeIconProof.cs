using Godot;
using Fronglet.UI;
using Fronglet.Simulation;
using System.Security.Cryptography;

namespace Fronglet.PixelProof;

// This fixture runs only in an explicitly instrumented build, never from a game menu.
public partial class NativeIconProof : Control
{
    public override async void _Ready()
    {
        try
        {
            GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
            TextureFilter=TextureFilterEnum.Nearest; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var (width,height)=DisplayServer.WindowGetSize();
            string stem=OS.GetCmdlineUserArgs().FirstOrDefault(s=>s.StartsWith("--icons-output="))?[15..]
                ?? throw new Exception("Pass -- --icons-output=<absolute temporary PNG>");
            var atlas=((AtlasTexture)GameIcons.Get("apple")).Atlas;
            using var bits=atlas.GetImage();
            string hash=Convert.ToHexString(SHA256.HashData(bits.GetData())).ToLowerInvariant();
            if(hash!=FieldNoteGlyphs.AtlasSha256)throw new Exception($"Decoded runtime atlas mismatch: {hash}");
            var seen=new HashSet<Rect2>();
            foreach(string k in FieldNoteGlyphs.Ids)
            {
                var t=(AtlasTexture)GameIcons.Ui(k);
                if(!ReferenceEquals(GameIcons.Get(k),t)||!ReferenceEquals(t.Atlas,atlas)||!seen.Add(t.Region)||t.Region.Size!=new Vector2(16,16))throw new Exception("Invalid cached region: "+k);
            }
            var missing=GameIcons.Get("missing");for(int i=0;i<1000;i++)if(!ReferenceEquals(missing,GameIcons.Ui("unknown_"+i)))throw new Exception("Unbounded misses");
            for(int i=0;i<ItemCatalog.Kinds.Length;i++)
            {
                var tile=new ItemTile{Kind=ItemCatalog.Kinds[i],Quantity=i==1?"∞":(i+1).ToString(),ReadOnly=i<7,Compact=true,Equipped=i==9};
                tile.Position=new(12+(i%7)*Math.Min(125,(width-24)/7),392+(i/7)*72);
                tile.Size=new(96,68); AddChild(tile);
                if(tile.AccessibilityName!=tile.Kind.Replace('_',' ')||!tile.TooltipText.Contains(tile.Quantity)||tile.TextureFilter!=TextureFilterEnum.Nearest)throw new Exception("Tile accessibility/filter "+tile.Kind);
            }
            int n=0;foreach(string s in new[]{"house","town_hall","workshop","restaurant"})
            {
                var a=new ActionTile{Glyph=s,Caption=s.Replace('_',' '),Detail="Place",Position=new(12+n++*129,538)};
                AddChild(a);if(a.FocusMode!=FocusModeEnum.All||a.AccessibilityName!=a.Caption)throw new Exception("Action tile focus/name");
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var shot=GetViewport().GetTexture().GetImage();
            if(shot.GetWidth()!=width||shot.GetHeight()!=height||shot.SavePng(stem)!=Error.Ok)throw new Exception("Native capture failed");
            GD.Print($"FRONGLET_PIXEL_ICONS_OK actual={width}x{height} keys={seen.Count} misses=1000 items={ItemCatalog.Kinds.Length} sha256={hash}");
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero,Size),new Color("203c34"));
        int i=0,w=(int)GetViewportRect().Size.X; int pitch=Math.Min(145,(w-16)/8);
        foreach(string key in FieldNoteGlyphs.Ids)
        {
            int x=8+i%8*pitch,y=5+i/8*42;
            DrawRect(new(x+19,y,18,18),new Color("f2e6b9"));
            DrawTexture(GameIcons.Get(key),new(x,y+1));DrawTexture(GameIcons.Get(key),new(x+20,y+1));
            DrawTextureRect(GameIcons.Get(key),new(x+80,y,32,32),false);
            DrawString(ThemeDB.FallbackFont,new(x,y+39),key.Replace('_',' '),HorizontalAlignment.Left,108,10,new Color("fff3d4"));i++;
        }
    }
}
