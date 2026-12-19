using Fronglet.Audio;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Fronglet.UI;
using Godot;

namespace Fronglet.Package;

/// <summary>Separate test scene. No menu hook, owner library, network, model or install-folder writes.</summary>
public partial class ExportSmoke : Node
{
    public override void _Ready()
    {
        try
        {
            if (OS.HasFeature("editor") || !OperatingSystem.IsWindows() || !System.Environment.Is64BitProcess)
                throw new InvalidOperationException("Run the exported Windows x64 game, not an editor.");
            string? expected=OS.GetCmdlineUserArgs().SingleOrDefault(a=>a.StartsWith("--package-user=",StringComparison.Ordinal))?["--package-user=".Length..];
            if (expected==null || !System.Text.RegularExpressions.Regex.IsMatch(expected,"^Fronglet-v004-smoke-[0-9a-f]{32}$") ||
                Path.GetFileName(ProjectSettings.GlobalizePath("user://").TrimEnd('/',(char)92))!=expected)
                throw new InvalidDataException("A fresh isolated Godot user directory is required.");
            var version = ProjectSettings.GetSetting("application/config/version").AsString();
            if (version != "0.04") throw new InvalidDataException("Expected v0.04 candidate.");
            if (!ResourceLoader.Exists("res://Main.tscn") ||
                GD.Load<FontFile>("res://assets/gui/fonts/ReedPixel.ttf") is not { } font ||
                font.GetGlyphIndex(16,'A',0)==0 || GameUi.Font is not FontFile)
                throw new InvalidDataException("Missing imported main scene or bundled Reed font.");

            var regions=FieldNoteGlyphs.Ids.Select(id=>(GameIcons.Get(id) as AtlasTexture)?.Region).ToHashSet();
            if (regions.Count!=77 || regions.Any(r=>r is null || r.Value.Size!=new Vector2(16,16)))
                throw new InvalidDataException("Packaged 77-symbol UI atlas failed.");

            foreach(var path in new[]{"groundcover/meadow-v1.gdshader","groundcover/landscape-sward-canvas.gdshader",
                    "groundcover/landscape-sward-spatial.gdshader","landscape/water/bank_canvas.gdshader",
                    "landscape/water/bank_spatial.gdshader","shaders/hd2d/window_receipt.gdshader","crt-boot.gdshader"})
                if (GD.Load<Shader>("res://assets/"+path) is null) throw new InvalidDataException("Missing shader "+path);

            foreach(var path in new[]{"art-src/prop-kits/matte.v2.json","assets/props/presets/trees/small-deciduous.v1.json",
                    "assets/props/presets/buildings/house.v1.json"})
                if (Godot.FileAccess.GetFileAsString("res://"+path).Length==0) throw new InvalidDataException("Missing "+path);

            using(var fixture=Directory.CreateTempSubdirectory("Fronglet-Package-").AsDisposable())
            {
                var db=Path.Combine(fixture.Path,"Açúcar 測試.sqlite");
                var saved=WorldSnapshots.Capture(new SimulationWorld(new WorldSettings{Seed=4317,Mode="mock"}));
                SqliteWorldStore.Save(db,saved);
                if (SqliteWorldStore.Load(db).Settings.Seed!=4317) throw new IOException("Windows SQLite round-trip failed.");
            }
            if (!VoiceSynth.SynthesizeWord(Guid.Empty,42).Any(v=>v!=0)) throw new InvalidDataException("No synthesized PCM.");
            GD.Print("FRONGLET_EXPORT_RESOURCES_OK version=0.04 font=Reed icons=77 shaders=true sqlite=true pcm=true");
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError("Package gate failed: "+e.Message);GetTree().Quit(1);}
    }
}

internal static class ExportTempFixture
{
    internal sealed class Temp(DirectoryInfo dir) : IDisposable
    {
        public string Path => dir.FullName;
        public void Dispose()=>dir.Delete(true);
    }
    internal static Temp AsDisposable(this DirectoryInfo dir)=>new(dir);
}
