using Godot;
using Fronglet.UI;
using Fronglet.Simulation;
using System.Security.Cryptography;
using System.Text.Json;

namespace Fronglet.PixelProof;

// Instrumented build only. Headless checks deliberately do not claim a framebuffer.
public partial class NativeIconProof : Control
{
    private static void Assert(bool ok, string detail) { if (!ok) throw new Exception(detail); }

    private const int Columns = 8, RowHeight = 48;
    private static readonly (string Id, string Fill)[] Surfaces = [
        ("dark", "203c34"), ("cloud", SkyPalette.Cloud), ("honey", SkyPalette.Honey),
        ("sky", SkyPalette.Sky), ("paper", SkyPalette.Paper)
    ];
    private string[] _symbols = [];
    private int _first, _count, _pitch;
    private string _surface = "sky";
    private Color _fill = new(SkyPalette.Sky);
    private static string SourceText(string filename) =>
        Godot.FileAccess.GetFileAsString("res://assets/gui/icons/" + filename);
    private static string[] JsonStrings(JsonElement array) =>
        array.EnumerateArray().Select(e => e.GetString() ?? throw new Exception("Invalid source key")).ToArray();

    // Independent authorities: editable masks (ordered names), TSV (alias targets)
    // and source usage inventory (real callers). Do not learn expected counts or
    // order from the generated resolver being exercised.
    private (Texture2D Atlas, int Aliases) CheckCatalogue()
    {
        using var doc = JsonDocument.Parse(SourceText("usage.json"));
        var usage = doc.RootElement;
        _symbols = SourceText("field-notes.pixels").Split('\n').Select(l => l.TrimEnd('\r'))
            .Where(l => l.StartsWith('[') && l.EndsWith(']')).Select(l => l[1..^1]).ToArray();
        Assert(_symbols.Length > 0 && _symbols.Distinct().Count() == _symbols.Length &&
            _symbols.SequenceEqual(JsonStrings(usage.GetProperty("catalogue"))) &&
            _symbols.SequenceEqual(FieldNoteGlyphs.Ids), "Editable catalogue / usage / generated IDs disagree");
        int cell = usage.GetProperty("nativeCell").GetInt32();
        Assert(cell == 16 && usage.GetProperty("fallback").GetString() == "missing", "Native cell/fallback");
        var itemRoute = usage.GetProperty("routes").EnumerateArray().Single(r =>
            r.GetProperty("route").GetString()!.StartsWith("ItemCatalog.Kinds ", StringComparison.Ordinal));
        var realItems = JsonStrings(itemRoute.GetProperty("keys"));
        Assert(realItems.Length == 13 && realItems.Order(StringComparer.Ordinal)
            .SequenceEqual(ItemCatalog.Kinds.Order(StringComparer.Ordinal)), "Real source-backed item route");

        var atlas = ((AtlasTexture)GameIcons.Get("apple")).Atlas;
        var seen = new HashSet<Rect2>();
        for (int i = 0; i < _symbols.Length; i++)
        {
            string key = _symbols[i]; var t = (AtlasTexture)GameIcons.Ui(key);
            var expected = new Rect2(i % Columns * cell, i / Columns * cell, cell, cell);
            Assert(ReferenceEquals(GameIcons.Get(key), t) && ReferenceEquals(t.Atlas, atlas) &&
                seen.Add(t.Region) && t.Region == expected && t.FilterClip, "Invalid region " + key);
        }
        var missing = GameIcons.Get("missing");
        for (int i = 0; i < 1000; i++) Assert(ReferenceEquals(missing, GameIcons.Ui("unknown_"+i)), "Unbounded misses");

        var aliases = new HashSet<string>(StringComparer.Ordinal); var listed = usage.GetProperty("publicAliases");
        foreach (var line in SourceText("aliases.tsv").Split('\n'))
        {
            string text = line.Trim(); if (text.Length == 0 || text.StartsWith('#')) continue;
            var cols = text.Split('\t');
            Assert(cols.Length == 2 && aliases.Add(cols[0]) && listed.GetProperty(cols[0]).GetString() == cols[1] &&
                !ReferenceEquals(missing, GameIcons.Get(cols[1])) &&
                ReferenceEquals(GameIcons.Ui(cols[0]), GameIcons.Get(cols[1])), "Alias drift " + text);
        }
        Assert(aliases.Count == 29 && aliases.Count == listed.EnumerateObject().Count(), "Alias coverage");
        return (atlas, aliases.Count);
    }

    private Vector2I _client;
    private async Task Capture(string dir, string filename)
    {
        // QueueRedraw in the previous post-draw callback is not yet a new frame.
        // Wait for the next process tick AND completed draw, then read the live viewport.
        QueueRedraw();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Assert(DisplayServer.WindowGetSize() == _client && GetViewport().GetVisibleRect().Size == (Vector2)_client,
            "Window/viewport changed during capture");
        using var shot = GetViewport().GetTexture().GetImage();
        Assert(shot.GetSize() == _client && shot.SavePng(Path.Combine(dir, filename)) == Error.Ok,
            "Native capture failed: " + filename);
    }

    public override async void _Ready()
    {
        try
        {
            string[] args = OS.GetCmdlineUserArgs();
            bool structural = args.Contains("--icons-structure-only");
            Assert(!args.Contains("--icons-game-scale"), "This instrumented plate requires unscaled physical pixels");
            GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.Disabled;
            TextureFilter = TextureFilterEnum.Nearest; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            if (structural) {
                var layout = args.SingleOrDefault(x => x.StartsWith("--icons-layout="));
                _client = layout switch { "--icons-layout=960x640" => new(960,640),
                    "--icons-layout=1440x900" => new(1440,900), _ => throw new Exception("Choose --icons-layout=960x640 or 1440x900") };
                SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft); Size = _client;
            } else {
                Assert(!string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase),
                    "A real display and native framebuffer are required");
                _client = DisplayServer.WindowGetSize();
            }
            var (width, height) = _client;
            Assert(_client == new Vector2I(960,640) || _client == new Vector2I(1440,900),
                $"Expected 960x640 or 1440x900 physical client, got {width}x{height}");
            const string arg = "--icons-output-dir=";
            string? dir = args.SingleOrDefault(s => s.StartsWith(arg))?[arg.Length..];
            if (!structural) {
                Assert(dir != null && Path.IsPathFullyQualified(dir), "Pass --icons-output-dir=<absolute empty directory>");
                Directory.CreateDirectory(dir!);
                Assert(!Directory.EnumerateFileSystemEntries(dir!).Any(), "Capture directory must be empty");
            } else Assert(dir == null, "Structure-only checks do not produce frames");

            var (atlas, aliases) = CheckCatalogue();
            var missing = GameIcons.Get("missing");
            var deck = new Control { Name = "RealControls", MouseFilter = MouseFilterEnum.Ignore };
            AddChild(deck); deck.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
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
                tile.Size = new(itemPitch-4,116); deck.AddChild(tile); productionTiles.Add(tile);
                Assert(tile.AccessibilityName == tile.Kind.Replace('_',' ') && tile.TooltipText.Contains(tile.Quantity)
                    && tile.TextureFilter == TextureFilterEnum.Nearest && tile.FocusMode == (i<7?FocusModeEnum.None:FocusModeEnum.All),
                    "Item accessibility/focus/filter: " + tile.Kind);
                Assert(tile.AccessibilityDescription.Contains("equipped") == tile.Equipped, "Equipped accessibility state");
            }
            var future = new ItemTile { Kind="unlisted_relic", Quantity="0", Compact=true, Disabled=true,
                Position=new(12+6*itemPitch,504), Size=new(itemPitch-4,116) };
            deck.AddChild(future); Assert(ReferenceEquals(missing,GameIcons.Get(future.Kind)) && future.AccessibilityName=="unlisted relic" &&
                future.TooltipText.Contains("unlisted relic"), "Future tile must keep its own intelligible name");
            int n=0; foreach (string s in new[]{"house","town_hall","workshop","restaurant"})
            {
                var a=new ActionTile { Glyph=s, Caption=s.Replace('_',' '), Detail="Place", Selected=n==1,
                    Position=new(actionX+(n%2)*actionPitch,384+(n/2)*120), Size=new(actionPitch-4,106) };
                n++; deck.AddChild(a); buildings.Add(a);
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
            // Check every production rectangle, including the unknown item, not just
            // the first building. The catalogue occupies entirely different frames.
            var all = productionTiles.Cast<Control>().Append(future).Concat(buildings).ToArray();
            for (int i=0; i<all.Length; i++) {
                var rect = all[i].GetGlobalRect();
                Assert(new Rect2(Vector2.Zero, _client).Encloses(rect), "Clipped control: " + all[i].Name);
                for (int j=0; j<i; j++) Assert(!rect.Intersects(all[j].GetGlobalRect()), "Overlapping controls");
            }
            if (structural) {
                GD.Print($"FRONGLET_PIXEL_ICONS_STRUCTURE_OK layout={width}x{height} keys={_symbols.Length} aliases={aliases} items={productionTiles.Count} buildings={n} misses=1000 nativePixels=not-read");
            } else {
                using var bits = atlas.GetImage();
                string hash = Convert.ToHexString(SHA256.HashData(bits.GetData())).ToLowerInvariant();
                Assert(hash == FieldNoteGlyphs.AtlasSha256, "Decoded runtime atlas mismatch: " + hash);
                var frames = new List<object>();
                await Capture(dir!, "controls.png");
                Assert(future.GetNode<Label>("ItemNameLabel").GetThemeColor("font_color").IsEqualApprox(FieldTilePaint.DisabledInk),
                    "Disabled future tile ink");
                frames.Add(new { file = "controls.png", kind = "controls", surface = (string?)null, page = 0, first = 0, count = 0 });
                deck.Hide(); // Never render catalogue symbols over the real controls.
                _pitch = Math.Min(145, (width - 16) / Columns);
                int capacity = Columns * ((height - 16) / RowHeight);
                foreach ((string surface, string fill) in Surfaces) {
                    _surface = surface; _fill = new Color(fill);
                    for (int first = 0; first < _symbols.Length; first += capacity) {
                        _first = first; _count = Math.Min(capacity, _symbols.Length - first);
                        int page = first / capacity + 1;
                        string file = $"catalogue-{surface}-{page:D3}.png";
                        await Capture(dir!, file);
                        frames.Add(new { file, kind = "catalogue", surface, page, first, count = _count });
                    }
                }
                var size = new[] { width, height };
                var receipt = new { schema = "fronglet-icon-proof/v2", client = size, viewport = size, symbols = _symbols,
                    aliases, items = productionTiles.Count, frames, atlasSha256 = hash, displayDriver = DisplayServer.GetName(),
                    renderer = RenderingServer.GetCurrentRenderingMethod(), boundedMisses = 1000, buildings = n };
                File.WriteAllText(Path.Combine(dir!, "receipt.json"), JsonSerializer.Serialize(receipt,
                    new JsonSerializerOptions { WriteIndented = true }) + "\n");
                GD.Print($"FRONGLET_PIXEL_ICONS_OK actual={width}x{height} window={width}x{height} keys={_symbols.Length} aliases={aliases} misses=1000 items={productionTiles.Count} buildings={n} frames={frames.Count} sha256={hash}");
            }
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), _fill);
        var ink = new Color(_surface == "dark" ? SkyPalette.Paper : SkyPalette.Ink);
        for (int local=0; local<_count; local++) {
            int x = 8 + local % Columns * _pitch, y = 5 + local / Columns * RowHeight;
            string key = _symbols[_first + local]; var icon = GameIcons.Get(key);
            DrawTexture(icon, new(x,y)); DrawTextureRect(icon, new(x+28,y,32,32), false);
            // Leave a small gutter for left-bearing glyphs (notably j in joy and journal).
            DrawString(ThemeDB.FallbackFont, new(x+2,y+44), key.Replace('_',' '),
                HorizontalAlignment.Left, Math.Min(_pitch-5,106), 11, ink);
        }
    }
}
