using System.Diagnostics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class DialogueEfficiencyRun
{
    // Controlled, matched inputs. Semantic markers below are narrow diagnostics,
    // not a claim that arbitrary conversation is natural or factually correct.
    public static async Task RunAsync(string directory,string output)
    {
        var profiles=ModelConfigurationStore.Read(directory);output=Path.GetFullPath(output);
        string relative=Path.GetRelativePath(Directory.GetCurrentDirectory(),output);
        if(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!relative.StartsWith("work"+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new ArgumentException("Choose a private file outside the repository or inside ignored work.");
        if(File.Exists(output))throw new IOException("Choose a new private JSONL output file.");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using var lease=BackendWorkloadLock.Acquire();using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(20));
        ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
        using var writer=new StreamWriter(new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.Read));void Row(object value){writer.WriteLine(JsonSerializer.Serialize(value));writer.Flush();}
        Row(new{kind="configuration",profiles,baseline="exact v0.03.4 speech builders",notes="Same fixed contexts/seeds; current saved context, Thinking and token settings. Sampling variants are explicit. No owner config or save writes."});
        try
        {
            await LocalModelSetup.EnsureIsolatedLoadedAsync(profiles,stop.Token);
            foreach(var p in profiles)foreach(int seed in new[]{41,73,109})foreach(string scenario in new[]{"name","preference","feeling","followup"})
            {
                var c=Fixture(p,scenario);var variants=new[]{("baseline",true,0f),("compact",false,0f),("presence-0.6",false,.6f),("presence-1.2",false,1.2f),("presence-2.0",false,2f)};
                // Rotate order to avoid giving every candidate the warmest slot.
                foreach(var v in variants.Skip(seed%variants.Length).Concat(variants.Take(seed%variants.Length)))
                {
                    var configured=profiles.Select(x=>x.RegistryId==p.RegistryId?x with{PresencePenalty=v.Item3}:x).ToArray();var attempts=new List<PromptAttempt>();
                    var provider=new LocalInferenceProvider(configured){V034SpeechForEvaluation=v.Item2,EvaluationSeed=seed,EvaluationTrace=attempts.Add};
                    await provider.ValidateAsync(stop.Token);var watch=Stopwatch.StartNew();Decision? reply=null;string? error=null;
                    try{reply=await provider.DecideAsync(c,stop.Token);}catch(ModelResponseException e){error=e.Category;}
                    string text=reply?.Message??"";string marker=scenario switch{"name"=>c.Name,"preference"=>"fish","feeling"=>"sad",_=>"rod"};
                    bool echo=SimulationWorld.IsSpeechEcho(text,c.SocialIntent!.LatestOtherSpeech[(c.SocialIntent.LatestOtherSpeech.IndexOf(": ")+2)..]);
                    bool questionOnly=text.Length>0&&!SimulationWorld.HasResponseAttempt(text);
                    Row(new{kind="probe",model=p.ApiModelId,scenario,seed,variant=v.Item1,text,error,echo,questionOnly,containsExpectedMarker=text.Contains(marker,StringComparison.OrdinalIgnoreCase),provider.InputTokens,provider.TotalOutputTokens,provider.HttpRequests,provider.Retries,wallMilliseconds=watch.Elapsed.TotalMilliseconds,attempts});
                    Console.WriteLine($"{p.ApiModelId} {scenario} seed={seed} {v.Item1}: {error??text}");
                }
            }
        }
        finally{Console.CancelKeyPress-=handler;using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(45));var released=await LocalModelSetup.ReleaseOwnedAsync(timeout.Token);Row(new{kind="cleanup",released});}
    }
    internal static DecisionContext Fixture(ModelProfile profile,string scenario)
    {
        bool ground=profile.RegistryId=="ground-default";string name=ground?"Bii":"Wop",other=ground?"Wop":"Bii";
        Guid id=Guid.Parse("11111111-1111-1111-1111-111111111111"),peer=Guid.Parse("22222222-2222-2222-2222-222222222222");
        string own=scenario switch{"name"=>"Hello!","preference"=>"Fishing helped me relax earlier.","feeling"=>"I felt sad when I was alone.",_=>"I want to learn to make a fishing rod."};
        string heard=scenario switch{"name"=>"What is your name?","preference"=>"I like berries. What do you enjoy doing?","feeling"=>"How are you feeling?",_=>"What would you make first, and why?"};
        string facts=scenario switch{"preference"=>"I found fishing calming earlier.","feeling"=>"I felt sad after being alone.","followup"=>"I want to make a fishing rod so I can catch food.",_=>""};
        var neighbor=new PerceivedFrong(peer,other,ground?"sun":"ground");
        return new(id,Guid.NewGuid(),0,30,85,default,null,default,Nearby:neighbor,ModelProfile:profile.RegistryId,Name:name,Species:ground?"ground":"sun",ConversationMode:true,
            ConversationMessage:name+": "+own+" | "+other+": "+heard,GroupMembers:[new(id,name,ground?"ground":"sun"),neighbor],CanLeaveConversation:false,RecentOwnSpeech:own,
            SocialIntent:new("Answer the latest question first. If useful, ask a different, related question.",other+": "+heard,"curious, sociable",scenario=="feeling"?"You feel sad because you were alone.":"","",""),
            SpeechCharacterLimit:100,SocialMemory:facts.Length==0?"":"m0: "+facts,Evidence:facts.Length==0?[]:[new("m0",id,facts,1)]);
    }
}
