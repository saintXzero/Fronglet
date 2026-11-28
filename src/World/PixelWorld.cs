using Godot;
using Fronglet.Simulation;
using NVector = System.Numerics.Vector2;

namespace Fronglet.World;

public partial class PixelWorld : Node2D
{
    public SimulationWorld World { get; set; } = null!;
    public Guid? Selected { get; set; }
    public bool FoodTool { get; set; }
    private readonly Dictionary<ChunkCoordinate, Texture2D> _terrain = [];
    private SimulationWorld? _renderedWorld;
    private readonly Dictionary<string, Texture2D> _sprites = [];
    private readonly List<(Vector2 Point, int Kind)> _props = [];
    private double _clock;
    private static Color C(string hex) => new(hex);
    private static readonly Transform2D GroundProjection = new(new Vector2(.85f, .42f), new Vector2(-.85f, .42f), new Vector2(650, 10));
    public static Vector2 ToScreen(Vector2 position) => GroundProjection * position;
    public static Vector2 ToGround(Vector2 position) => GroundProjection.AffineInverse() * position;
    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        RefreshChunks();
        _sprites["tree"] = Sprite([
            ".............hhhhh..............", "..........hhhllllhhh............", "........hhllhhllllllhh..........", "......hhlllhlllllhllllh.........",
            ".....hlllhllllhhlllllllhh.......", "...hhllhhllhhllllllhlllllh......", "..hllllllhlllllhhhhhlllhllh.....", "..hllhhllllhlllllllhllllllhh....",
            ".hlllllllhllllhhhlllllhlllllh...", "hllhhllhlllllllhllllhllhhllllh..", "hlllllhllllhllllllhlllllllllhh..", "hllhhllllhllllhhlllllhlllhllddh.",
            ".hllllhllllllhlllllhllllllldddh.", ".hlllhllhhhlllllhllllhhlllddddh.", "..hlllllllhlllllllhlldlldddddh..", "...hllhhllllhhlllldddlddddddh...",
            "...hllllllhlllldddlddddddddh....", "....hhhlllldddlddddddddhhhh.....", ".......hhddlddddddddhhh........", ".........hhhhddddhhh...........",
            "............tktttt..............", "............tktttt..............", "............tktttt..............", "............tktttt..............",
            "...........ttkttttt.............", "..........tttktttttt............", "........tttttttttttttt..........", ".......ttttt..ttt..tttt........."],
            new() { ['h'] = C("#3baf69"), ['l'] = C("#259e56"), ['d'] = C("#177345"), ['t'] = C("#756c43"), ['k'] = C("#9a8e59") });
        _sprites["rock"] = Sprite(["......hhhh........", "....hhlllhhh......", "...hllldlllldh....", "..hllldddlllddh...", ".hllddddlllddddh..", "hllldddlllldddddh.", "hlllddllllddddddh.", "hlldddllldddddddh.", ".hdddllldddddddh..", "..hhhhhhhhhhhhh..."], new() { ['h'] = C("#315b67"), ['l'] = C("#8ab4ac"), ['d'] = C("#477c88") });
        _sprites["bush"] = Sprite(["..aaaa..", ".abbbba.", "abbbcbba", "abbcbbba", ".aaaaaa."], new() { ['a'] = C("#217746"), ['b'] = C("#4ead5b"), ['c'] = C("#b9cf67") });
        foreach (string species in new[] { "ground", "sun" })
        {
            string[] pixels = [
                "..........hh............", ".......hhbhbbh..........", "...hhhhhbbbbbbhhhhhh....", "..hbbbbbbbbbbbbbbbbb h..".Replace(" ", ""),
                ".hbhhbbbbbbbbbbbbhhbh...", "hbbrrhbbbbbbbbbbhrrbbh..", "hbbrrhbbbbbbbbbbhrrbbh..", "hbbrrhbbhhhhhhbbhrrbbh..",
                "hbbbhbbhccccchbbhbbbh...", ".hhhbbbhcceechbbbhhh....", "....bbbhcceechbbb.......", "....bbbhccccchbbb.......",
                "....bbbbbbbbbbbbb.......", ".....bbbbbnn bbbb.......".Replace(" ", ""), ".....bbbbbbbbbbbb.......", "......hbbbbbbbh.........",
                "......hhbbbbb hh........".Replace(" ", ""), ".....bbhsssssshbb.......", "....bbbhsttttshbbb......", "....bbbhsttttshbbb......",
                ".....bbhsssssshbb.......", ".......hssssssh.........", ".......hhhhhhhh.........", ".......bb...bbb.........",
                "......hbb...bbbh........", "......hhh...hhhh........"];
            // Two separated tall eyes, drooping ears, a large head and tiny clothed body.
            for (int y = 8; y <= 11; y++)
            {
                var row = pixels[y].PadRight(24, '.').ToCharArray();
                for (int x = 7; x <= 9; x++) row[x] = 'c';
                for (int x = 13; x <= 15; x++) row[x] = 'c';
                if (y is 9 or 10) { row[9] = 'e'; row[15] = 'e'; }
                row[10] = row[11] = row[12] = 'b'; pixels[y] = new string(row);
            }
            var palette = new Dictionary<char, Color> { ['h'] = species == "sun" ? C("#d5a33b") : C("#76553b"), ['b'] = species == "sun" ? C("#ffdb57") : C("#c0935e"), ['r'] = species == "sun" ? C("#e9954e") : C("#8f6348"), ['c'] = C("#fffee4"), ['e'] = C("#263f41"), ['n'] = C("#a56738"), ['s'] = species == "sun" ? C("#308ca6") : C("#456e72"), ['t'] = species == "sun" ? C("#6dc6cb") : C("#7ba2a0") };
            pixels = pixels.Select(row => row.PadRight(24, '.')).ToArray();
            _sprites[species] = Sprite(pixels, palette);
            _sprites[species + "-back"] = Sprite(pixels.Select(row => row.Replace('c', 'b').Replace('e', 'b').Replace('n', 'b')).ToArray(), palette);
        }
    }
    private void RefreshChunks()
    {
        if (_renderedWorld != World) { _terrain.Clear(); _props.Clear(); _renderedWorld = World; }
        foreach (var chunk in World.Chunks)
        {
            if (_terrain.ContainsKey(chunk)) continue;
            _terrain[chunk] = GenerateTerrain(World.Settings.Seed, chunk);
            var rng = new Random(SimulationWorld.ChunkSeed(World.Settings.Seed, chunk.X, chunk.Y));
            for (int i = 0; i < 32; i++)
            {
                Vector2 p = new(chunk.X * SimulationWorld.ChunkWidth + rng.Next(20, 540), chunk.Y * SimulationWorld.ChunkHeight + rng.Next(20, 360));
                if (SimulationWorld.IsWater(new(p.X,p.Y), World.Settings.Seed) || p.DistanceTo(new(440,380)) < 115 || Math.Abs(p.Y - 412) < 24 || (p.X is > 250 and < 380 && p.Y is > 210 and < 310)) continue;
                bool forest = p.X < 240 || p.X > 880 || p.Y < 220 || p.Y > 580;
                _props.Add((p, forest && rng.Next(10) < 7 ? 0 : rng.Next(1,3)));
            }
        }
        _props.Sort((a,b) => (a.Point.X+a.Point.Y).CompareTo(b.Point.X+b.Point.Y));
    }
    public static ImageTexture Sprite(string[] pixels, Dictionary<char, Color> palette)
    {
        var image = Image.CreateEmpty(pixels.Max(row => row.Length), pixels.Length, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        for (int y = 0; y < pixels.Length; y++)
            for (int x = 0; x < pixels[y].Length; x++)
                if (palette.TryGetValue(pixels[y][x], out var color)) image.SetPixel(x, y, color);
        return ImageTexture.CreateFromImage(image);
    }
    private static Texture2D GenerateTerrain(int seed, ChunkCoordinate chunk)
    {
        var image = Image.CreateEmpty(SimulationWorld.ChunkWidth, SimulationWorld.ChunkHeight, false, Image.Format.Rgba8);
        var random = new Random(SimulationWorld.ChunkSeed(seed,chunk.X,chunk.Y));
        Color[] grass = [C("#358453"), C("#388957"), C("#398c58"), C("#348152")];
        for (int py = 0; py < SimulationWorld.ChunkHeight; py++)
            for (int px = 0; px < SimulationWorld.ChunkWidth; px++)
            {
                int x = px + chunk.X * SimulationWorld.ChunkWidth, y = py + chunk.Y * SimulationWorld.ChunkHeight;
                float bank = Math.Abs(x - SimulationWorld.RiverX(y,seed));
                bool path = Math.Abs(y - (412 + MathF.Sin(x / 105f) * 6)) < 8;
                int tileX = (int)MathF.Floor(x / 48f + y / 24f), tileY = (int)MathF.Floor(x / 48f - y / 24f);
                Color color = grass[(tileX * 17 + tileY * 31 & 0x7fffffff) % 4];
                if (random.Next(55) == 0) color = color.Lightened(.025f);
                if (path) color = C("#639756");
                if (bank < 35) color = C("#74b367");
                if (bank < 29) color = C("#286dad");
                if (bank is > 25 and < 29) color = C("#4693c2");
                image.SetPixel(px, py, color);
            }
        for (int i = 0; i < 520; i++)
        {
            int x = random.Next(3, 556), y = random.Next(3, 376);
            if (SimulationWorld.IsWater(new(x + chunk.X * SimulationWorld.ChunkWidth, y + chunk.Y * SimulationWorld.ChunkHeight), seed)) continue;
            var flower = random.Next(8) == 0;
            var color = flower ? (random.Next(2) == 0 ? C("#d6d784") : C("#83b99a")) : C("#4b9a62");
            image.SetPixel(x, y, color); image.SetPixel(x + 1, y, color);
            if (!flower) image.SetPixel(x, y - 2, color);
        }
        return ImageTexture.CreateFromImage(image);
    }
    public override void _Process(double delta) { _clock += delta; if (_renderedWorld != World || _terrain.Count != World.Chunks.Count) RefreshChunks(); QueueRedraw(); }
    public override void _Draw()
    {
        if (_terrain.Count == 0) return;
        DrawSetTransformMatrix(GroundProjection);
        foreach (var chunk in _terrain) DrawTexture(chunk.Value, new(chunk.Key.X * SimulationWorld.ChunkWidth, chunk.Key.Y * SimulationWorld.ChunkHeight));
        // A timber footbridge and a roofless shelter establish the visual language.
        float bridgeX = SimulationWorld.RiverX(412,World.Settings.Seed);
        DrawRect(new(bridgeX - 45, 393, 90, 39), C("#604e3c"));
        for (int x = -42; x < 44; x += 7) DrawRect(new(bridgeX + x, 396, 5, 31), C("#b99a68"));
        DrawRect(new(bridgeX - 47, 390, 94, 4), C("#d0b784")); DrawRect(new(bridgeX - 47, 430, 94, 4), C("#8a6e4e"));
        DrawRect(new(284, 228, 78, 62), C("#a4916b"));
        for (int y = 231; y < 287; y += 8) DrawLine(new(288, y), new(358, y), C("#93835e"), 1);
        DrawRect(new(280, 220, 86, 9), C("#687c6c")); DrawRect(new(280, 224, 7, 65), C("#849184")); DrawRect(new(359, 224, 7, 65), C("#566f60"));
        DrawRect(new(280, 286, 30, 7), C("#849184")); DrawRect(new(340, 286, 26, 7), C("#849184"));
        DrawRect(new(292, 237, 22, 29), C("#695742")); DrawRect(new(294, 238, 18, 8), C("#d0c19a")); DrawRect(new(294, 247, 18, 16), C("#b19170"));
        DrawSetTransformMatrix(Transform2D.Identity);
        // Upright cutaway wall faces add height while leaving the room visible.
        Wall(new(280,220),new(366,220),26,C("#9c9674"));
        Wall(new(280,220),new(280,293),26,C("#737b62"));
        foreach (var food in World.Foods.Where(f => f.Portions > 0))
        {
            Vector2 p = ToScreen(new(food.Position.X, food.Position.Y));
            DrawEllipse(p + new Vector2(0, 5), new(9, 3), new Color(0, 0, 0, .15f));
            DrawRect(new(p - new Vector2(4, 3), new(8, 7)), C("#ce7757")); DrawRect(new(p - new Vector2(1, 6), new(2, 4)), C("#d7c18a")); DrawRect(new(p + new Vector2(1, -6), new(4, 2)), C("#456a43"));
        }
        int propIndex = 0;
        foreach (var f in World.Creatures.OrderBy(f => f.Position.X+f.Position.Y))
        {
            while (propIndex < _props.Count && _props[propIndex].Point.X + _props[propIndex].Point.Y <= f.Position.X + f.Position.Y) DrawProp(_props[propIndex++]);
            DrawFrong(f);
        }
        while (propIndex < _props.Count) DrawProp(_props[propIndex++]);
        if (FoodTool)
        {
            var p = GetGlobalMousePosition(); var ground = ToGround(p);
            DrawArc(p, 12, 0, Mathf.Tau, 32, World.CanWalk(new(ground.X, ground.Y)) ? C("#e3c98d") : C("#db8067"), 1.5f);
        }
    }
    private void Wall(Vector2 a,Vector2 b,float height,Color color)
    {
        a=ToScreen(a);b=ToScreen(b); Vector2 lift=new(0,-height);
        DrawColoredPolygon([a,b,b+lift,a+lift],color); DrawLine(a+lift,b+lift,color.Lightened(.2f),3);
        for(float t=.15f;t<1;t+=.22f) DrawLine(a.Lerp(b,t),a.Lerp(b,t)+lift,color.Darkened(.1f),1);
    }
    private void DrawProp((Vector2 Point, int Kind) prop)
    {
        string kind = prop.Kind == 0 ? "tree" : prop.Kind == 1 ? "rock" : "bush";
        var point = ToScreen(prop.Point);
        Vector2 size = _sprites[kind].GetSize() * (prop.Kind == 0 ? 2.6f : 2);
        DrawEllipse(point + new Vector2(5, -3), new(size.X * .42f, prop.Kind == 0 ? 10 : 4), new Color(.05f, .2f, .15f, .22f));
        DrawTextureRect(_sprites[kind], new(point - new Vector2(size.X / 2, size.Y), size), false);
    }
    private void DrawFrong(Frong f)
    {
        Vector2 p = ToScreen(new(f.Position.X, f.Position.Y));
        if (Selected == f.Id) { DrawArc(p + new Vector2(0, 2), 19, 0, Mathf.Tau, 40, C("#f6e4aa"), 1.5f); DrawLine(p + new Vector2(-5, -39), p + new Vector2(0, -34), C("#f6e4aa"), 2); DrawLine(p + new Vector2(0, -34), p + new Vector2(5, -39), C("#f6e4aa"), 2); }
        DrawEllipse(p + new Vector2(0, 2), new(13, 4), new Color(0, 0, 0, .2f));
        bool moving = f.Action is "eat" or "explore" && NVector.Distance(f.Position, f.Target) > 5;
        float bob = moving ? MathF.Sin((float)_clock * 10 + f.Position.X) * 2 : MathF.Sin((float)_clock * 2 + f.Position.X) * .7f;
        string sprite = f.Species + (moving && f.Target.Y < f.Position.Y - 3 ? "-back" : "");
        DrawTextureRect(_sprites[sprite], new(p + new Vector2(-20, -42 + bob), new(40, f.Action == "sleep" ? 23 : 43)), false);
        if (f.Action == "sleep") DrawString(ThemeDB.FallbackFont, p + new Vector2(8, -29), "z", HorizontalAlignment.Left, -1, 14, C("#f1deab"));
        if (f.SpeechUntil > World.Time)
        {
            DrawRect(new(p + new Vector2(-22, -65), new(44, 18)), C("#f3e8b7"));
            DrawRect(new(p + new Vector2(-5, -47), new(6, 4)), C("#f3e8b7"));
            DrawString(ThemeDB.FallbackFont, p + new Vector2(-18, -52), "Bii?", HorizontalAlignment.Center, 36, 11, C("#354d44"));
        }
        if (Selected == f.Id) DrawString(ThemeDB.FallbackFont, p + new Vector2(-45, 32), f.Name, HorizontalAlignment.Center, 90, 13, C("#fff1cc"));
    }
    private void DrawEllipse(Vector2 center, Vector2 radius, Color color)
    {
        var points = new Vector2[20];
        for (int i = 0; i < points.Length; i++) points[i] = center + new Vector2(MathF.Cos(i * Mathf.Tau / 20), MathF.Sin(i * Mathf.Tau / 20)) * radius;
        DrawColoredPolygon(points, color);
    }
}
