using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;

internal static class LandscapeFinishChecks
{
    internal static async Task RunAsync(Action<bool,string> check)
    {
        ModelProfile[] profiles=[
            new(){RegistryId="ground-default",ApiModelId="fixture",Endpoint="http://fixture/v1"},
            new(){RegistryId="sun-default",ApiModelId="fixture",Endpoint="http://fixture/v1"}
        ];
        CheckSaves(check,profiles);
        await CheckKnowledgeAsync(check,profiles);
    }
    private static void CheckSaves(Action<bool,string> check,ModelProfile[] profiles)
    {
        string work=Path.GetFullPath(Path.Combine("work","landscape-delete-"+Guid.NewGuid().ToString("N")));
        string root=Path.Combine(work,"worlds");
        var library=new WorldLibrary(root);
        var settings=new WorldSettings{Mode="mock",StartWithEgg=false};
        var a=library.Create("Duplicate name",settings,profiles);
        var b=library.Create("Duplicate name",settings with{Seed=104},profiles);
        var snapshot=WorldSnapshots.Capture(a.World);library.Save(a.Entry.Id,a.Entry.Name,snapshot,profiles);
        byte[] Bytes(string path)=>SHA256.HashData(File.ReadAllBytes(path));
        string Db(string dir,string id)=>Path.Combine(dir,id,"world.sqlite");
        var bytesA=Bytes(Db(root,a.Entry.Id));var bytesB=Bytes(Db(root,b.Entry.Id));
        string trash=Path.Combine(root,WorldLibrary.DeletedDirectoryName);
        string backup=library.ListBackups(a.Entry.Id).Single().BackupId+".sqlite";
        bool Error<T>(Action action) where T:Exception{try{action();return false;}catch(T){return true;}}
        check(Error<ArgumentException>(()=>library.MoveToDeleted("../outside"))&&!Directory.Exists(trash),"delete rejects traversal before touching local saves");
        if(OperatingSystem.IsLinux())
        {
            string rootLink=Path.Combine(work,"linked-root");Directory.CreateSymbolicLink(rootLink,root);
            check(Error<IOException>(()=>new WorldLibrary(rootLink).MoveToDeleted(a.Entry.Id))
                &&bytesA.SequenceEqual(Bytes(Db(root,a.Entry.Id)))&&!Directory.Exists(trash),"delete refuses a symlinked library root");
            string unsafeId=Guid.NewGuid().ToString("N");Directory.CreateSymbolicLink(Path.Combine(root,unsafeId),Path.Combine(root,a.Entry.Id));
            check(Error<IOException>(()=>library.MoveToDeleted(unsafeId))&&bytesA.SequenceEqual(Bytes(Db(root,a.Entry.Id)))&&!Directory.Exists(trash),"delete refuses a symlinked selected world directory");
            // Separate library: the real one remains free of any fake quarantine link.
            var linked=new WorldLibrary(Path.Combine(work,"linked-trash-test"));var linkedWorld=linked.Create("Was intact",settings,profiles);
            Directory.CreateSymbolicLink(Path.Combine(linked.RootDirectory,WorldLibrary.DeletedDirectoryName),Path.Combine(work,"not-present"));
            check(Error<IOException>(()=>linked.MoveToDeleted(linkedWorld.Entry.Id))&&File.Exists(Db(linked.RootDirectory,linkedWorld.Entry.Id))
                &&!Directory.Exists(Path.Combine(work,"not-present")),"delete refuses a dangling quarantine link without making its target");
            // The original root has one symlink-only test entry. Move the link itself out of its list.
            Directory.Move(Path.Combine(root,unsafeId),Path.Combine(work,"unused-world-link"));
        }
        library.MoveToDeleted(a.Entry.Id);
        check(library.List().Single().Id==b.Entry.Id&&bytesB.SequenceEqual(Bytes(Db(root,b.Entry.Id))),"identical display name is not identity: sibling save stays byte-exact");
        check(bytesA.SequenceEqual(Bytes(Db(trash,a.Entry.Id)))&&File.Exists(Path.Combine(trash,a.Entry.Id,"backups",backup)),"quarantine keeps original database and previous saves");
        check(Error<IOException>(()=>new WorldLibrary(root).Save(a.Entry.Id,a.Entry.Name,snapshot,profiles))&&!Directory.Exists(Path.Combine(root,a.Entry.Id)),"a queued writer cannot recreate the moved save");
        check(Error<IOException>(()=>library.MoveToDeleted(a.Entry.Id))&&bytesA.SequenceEqual(Bytes(Db(trash,a.Entry.Id))),"a repeated delete does not overwrite the retained world");
        Directory.Move(Path.Combine(trash,a.Entry.Id),Path.Combine(root,a.Entry.Id));
        check(library.Load(a.Entry.Id).Entry.Name==a.Entry.Name&&library.ListBackups(a.Entry.Id).Single().BackupId+".sqlite"==backup,"moving the same ID folder back restores the world and history");
    }
    private static async Task CheckKnowledgeAsync(Action<bool,string> check,ModelProfile[] profiles)
    {
        var world=new SimulationWorld(new WorldSettings{Mode="mock",InitialPopulation=1,StartWithEgg=false});
        var actor=world.Creatures.Single();
        actor.Memories.Add(new(world.Time,Guid.Empty,FrongKnowledge.LegacyHatchMemory));
        var restored=WorldSnapshots.Restore(WorldSnapshots.Capture(world));var copy=restored.Creatures.Single();
        check(copy.Memories.Last().Text==FrongKnowledge.LegacyHatchMemory
            &&WorldSnapshots.Capture(restored).Creatures.Single().Memories.Last().Text==FrongKnowledge.LegacyHatchMemory,
            "historical hatch note is not rewritten in loaded archives");
        check(restored.Capture(copy).RecentMemory==FrongKnowledge.HatchMemory
            &&restored.RetrieveSocialMemory(copy,null,"hatching").Any(m=>m.Text.Contains(FrongKnowledge.HatchMemory)),
            "capture and retrieval project the exact legacy hatch note without injecting geography");
        check(FrongKnowledge.MemoryText(new(0,Guid.NewGuid(),FrongKnowledge.LegacyHatchMemory))==FrongKnowledge.LegacyHatchMemory
            &&FrongKnowledge.TopicForPrompt("the clearing")==FrongKnowledge.GeneralTopic,
            "an attributed memory remains verbatim; only the retired topic label is normalized");
        var c=DialogueEfficiencyRun.Fixture(profiles[0],"preference") with{ConversationMessage="Wop: Where are we?",TurnState=null,SocialIntent=null};
        using var repairTransport=new Responses("We live in the clearing.","I don't know. I can see trees.");using var repairHttp=new HttpClient(repairTransport);
        var provider=new LocalInferenceProvider(profiles,repairHttp);
        var result=await provider.DecideAsync(c,default);
        check(result.Message=="I don't know. I can see trees."&&provider.Retries==1&&repairTransport.Prompts[0].Contains(FrongKnowledge.Prompt),
            "production model request prompts for grounded uncertainty and repairs unsupported legacy naming");
        const string quoted="I heard someone call this the clearing. Is that its real name?";
        using var quoteTransport=new Responses("I don't know if that's its name.");using var quoteHttp=new HttpClient(quoteTransport);
        var quoteProvider=new LocalInferenceProvider(profiles,quoteHttp);
        var answered=await quoteProvider.DecideAsync(c with{ConversationMessage="Wop: "+quoted},default);
        check(answered.Message=="I don't know if that's its name."&&quoteTransport.Prompts.Single().Contains(quoted),
            "what another speaker actually asks stays verbatim and answerable");
        check(!FrongKnowledge.IntroducesLegacyName("I see a clearing.","","")&&!FrongKnowledge.IntroducesLegacyName("Is that what you call the clearing?",quoted,""),
            "ordinary observed terrain and names explicitly heard from somebody are not censored");
    }

    private sealed class Responses(params string[] replies):HttpMessageHandler
    {
        internal List<string> Prompts=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            var speech=replies[Math.Min(Prompts.Count,replies.Length-1)];
            Prompts.Add(string.Join('\n',body.RootElement.GetProperty("messages").EnumerateArray().Select(m=>m.GetProperty("content").GetString())));
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model="fixture",choices=new[]{new{finish_reason="stop",message=new{content=JsonSerializer.Serialize(new{speech,leave=false,to="all"})}}}}),Encoding.UTF8,"application/json")};
        }
    }
}
