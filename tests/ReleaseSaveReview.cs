using System.Text.Json;
using Fronglet.Persistence;
using Fronglet.Simulation;

public static class ReleaseSaveReview
{
    // Explicit, read-only snapshot review. Pass a private copy of a save tree.
    public static void Run(string root,string reportPath)
    {
        var files=Directory.GetFiles(Path.GetFullPath(root),"*.sqlite",SearchOption.AllDirectories);
        if(files.Length==0)throw new IOException("No copied save databases found.");
        var results=new List<object>();int failures=0;
        foreach(string file in files)
        {
            try
            {
                var saved=SqliteWorldStore.Load(file);var world=WorldSnapshots.Restore(saved);
                var again=WorldSnapshots.Restore(WorldSnapshots.Capture(world));
                if(world.Time!=saved.Time||!world.Creatures.Select(f=>f.Id).SequenceEqual(saved.Creatures.Select(f=>f.Id))||
                    !world.Creatures.Select(f=>f.Id).SequenceEqual(again.Creatures.Select(f=>f.Id))||world.TimberTotals()!=again.TimberTotals()||
                    !world.Terrain.Plots.ToHashSet().SetEquals(again.Terrain.Plots)||world.Language.Count!=again.Language.Count)
                    throw new InvalidDataException("Save identities, time, terrain, material accounting or vocabulary changed.");
                results.Add(new{File=Path.GetRelativePath(root,file),Passed=true,Error=(string?)null});
            }
            catch(Exception e){failures++;results.Add(new{File=Path.GetRelativePath(root,file),Passed=false,Error=e.Message});}
        }
        if(File.Exists(reportPath))throw new IOException("Choose a new private report path.");
        File.WriteAllText(reportPath,JsonSerializer.Serialize(new{Checked=files.Length,Failures=failures,Results=results},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"RELEASE_SAVE_REVIEW checked={files.Length} failures={failures} copied_databases=True");
        if(failures>0)Environment.ExitCode=1;
    }
}
