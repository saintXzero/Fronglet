using System.Diagnostics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// Explicit local-only evidence. No save library, no owner config writes, no model
// substitutions. Matched comparisons use the same snapshot with both builders;
// free runs are separate behavioral samples, not matched prompt measurements.
internal static class P2ConversationRun
{
    public static async Task RunAsync(string config,string output,string planning,bool isolated,bool conversationLab=false,int freeTurns=16,string cases="all",bool efficiency=false)
    {
        if(cases is not("all" or "pair" or "group" or "probes" or "introduction" or "preference" or "feeling" or "followup" or "repeated-topic" or "salient-event"))throw new ArgumentException("Unknown conversation lab case.");
        if(planning is not("off" or "important" or "social"))throw new ArgumentException("Planning must be off, important or social.");
        using var backendLock=conversationLab?BackendWorkloadLock.Acquire():null;
        var profiles=ModelConfigurationStore.Read(config);
        string path=Path.GetFullPath(output);if(File.Exists(path))throw new IOException("Choose a new private JSONL output file.");
        string relative=Path.GetRelativePath(Directory.GetCurrentDirectory(),path);
        if(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!relative.StartsWith("work"+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new ArgumentException("Use a private file outside the repository or inside the ignored work directory.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
        object gate=new();void Row(object row){lock(gate)writer.WriteLine(JsonSerializer.Serialize(row));}
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(40));
        ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
        using var inventoryHttp=new HttpClient();
        async Task<ModelInstanceEvidence[]> Inventory()=>profiles.Any(p=>LocalModelSetup.UsesManagedEndpoint(p.Endpoint))?(await LocalModelSetup.ReadInventoryAsync("http://127.0.0.1:1244/v1",inventoryHttp,default)).ToArray():[];
        var before=await Inventory();bool safeToRelease=true;
        Row(new{kind="configuration",evaluationRevision=conversationLab?"conversation-lab-v1":"p2-repair-1",planning,isolated,cases,freeTurns,profiles=profiles.Select(p=>new{p.RegistryId,p.ApiModelId,p.ContextLength,p.RequestedBackendParallel,p.ConcurrencyLimit,p.EnableThinking,p.ReasoningTokenBudget,p.MaxOutputTokens,p.Temperature,p.TopP,p.ResponseMode,p.RequestTimeoutSeconds}),before});
        try
        {
            if(isolated)await LocalModelSetup.EnsureIsolatedLoadedAsync(profiles,stop.Token);else await LocalModelSetup.EnsureLoadedAsync(profiles,stop.Token);
            foreach(var scenario in cases is "all" or "probes"?new[]{"introduction","preference","feeling","followup","repeated-topic","salient-event"}:cases is "pair" or "group"?Array.Empty<string>():new[]{cases})
            {
                var fixture=MakeWorld(planning,scenario);var snapshot=WorldSnapshots.Capture(fixture);
                foreach(bool legacy in (scenario is "preference" or "followup" or "salient-event")?new[]{true,false}:new[]{false,true})
                {
                    var copy=WorldSnapshots.Restore(snapshot);var session=copy.Conversations.Single();ConversationFixture.UntilReady(copy,session);
                    await Run(copy,scenario,legacy,1);
                }
            }
            foreach(string conversation in conversationLab?(cases=="all"?new[]{"free","group"}:cases=="group"?new[]{"group"}:cases=="pair"?new[]{"free"}:Array.Empty<string>()):new[]{"free"})
            {
                var free=MakeWorld(planning,conversation);var initial=WorldSnapshots.Capture(free);
                foreach(bool legacy in new[]{true,false})
                {
                    var copy=WorldSnapshots.Restore(initial);ConversationFixture.UntilReady(copy,copy.Conversations.Single());await Run(copy,conversation,legacy,freeTurns);
                }
            }
            async Task Run(SimulationWorld world,string scenario,bool legacy,int turns)
            {
                string mode=legacy?(efficiency?"v0.03.4-baseline":conversationLab?"v0.03.1-baseline":"legacy-builder"):"candidate";
                var provider=new LocalInferenceProvider(profiles){LegacyPromptsForEvaluation=legacy&&!conversationLab,PreviousSpeechForEvaluation=legacy&&conversationLab&&!efficiency,V034SpeechForEvaluation=legacy&&efficiency,CaptureRejectedSpeechForEvaluation=conversationLab,EvaluationTrace=attempt=>Row(new{kind="http_attempt",scenario,mode,attempt})};
                await provider.ValidateAsync(stop.Token);Row(new{kind="effective_backend",scenario,mode,models=provider.EffectiveBackend.Select(m=>new{m.RegistryId,m.ApiModelId,m.ParallelPredictions,m.ContextLength})});
                var scheduler=new CognitionScheduler(provider,2,2,profiles.Max(p=>p.RequestTimeoutSeconds)*3+5);
                var originalSession=world.Conversations.Single();
                safeToRelease=false;
                try
                {
                    for(int turn=0;turn<turns&&world.Conversations.Count>0;turn++)
                    {
                        stop.Token.ThrowIfCancellationRequested();var session=world.Conversations.Single();
                        // Virtual playback advances deterministically, real inference uses
                        // monotonic time and the production scheduler/admission path.
                        if(!world.ConversationReadySpeaker(session.NextSpeakerId)){for(int i=0;i<500&&world.Conversations.Contains(session)&&!world.ConversationReadySpeaker(session.NextSpeakerId);i++)world.Step(.05f);}
                        if(!world.Conversations.Contains(session)||!world.ConversationReadySpeaker(session.NextSpeakerId))break;
                        var actor=world.Creatures.Single(f=>f.Id==session.NextSpeakerId);var context=world.Capture(actor);if(efficiency&&legacy)context=context with{SpeechCharacterLimit=100};
                        if(scenario=="salient-event"&&(context.Concern is not{Direct:true,Severity:>=.5f}||context.PlanSocialTurn!=(planning!="off")))
                            throw new InvalidOperationException("Salient-event planning trigger was lost during snapshot restore.");
                        Row(new{kind="turn_context",scenario,mode,turn,context.RequestId,context.Name,context.CreatureId,context.ModelProfile,context.ConversationMessage,context.SocialIntent,context.CanLeaveConversation,context.SocialMemory,context.PlanSocialTurn,context.PlanningKey,context.Concern,listeners=session.Participants.Where(id=>id!=actor.Id).Select(id=>world.Creatures.First(f=>f.Id==id).Name)});
                        if(conversationLab)Console.WriteLine($"{mode} / {scenario} / {turn+1}: {context.Name} preparing a reply...");
                        if(!scheduler.TryEnqueue(context))throw new InvalidOperationException("Evaluation admission failed.");
                        actor.PendingRequest=context.RequestId;session.ReservedRequestId=context.RequestId;session.RequestStage="queued";
                        var watch=Stopwatch.StartNew();DecisionResult? result=null;
                        while(!scheduler.TryTake(out result)){await Task.Delay(20,stop.Token);}
                        if(result==null)throw new InvalidOperationException("Missing evaluation decision.");
                        bool accepted=world.Apply(result);
                        Row(new{kind="turn_result",scenario,mode,turn,context.RequestId,accepted,result.Decision.Action,result.Decision.Message,result.Error,result.ErrorDetail,result.Timing,wallMilliseconds=watch.Elapsed.TotalMilliseconds});
                        for(int i=0;i<500&&world.Conversations.Contains(session)&&!world.ConversationReadySpeaker(session.NextSpeakerId);i++)world.Step(.05f);
                    }
                    Row(new{kind="session_result",scenario,mode,provider.Completed,provider.Failed,provider.HttpRequests,provider.InputTokens,provider.TotalOutputTokens,provider.ReasoningTokens,provider.VisibleOutputTokens,provider.SocialPlanRequests,diagnostics=world.ConversationDiagnostics,stillActive=world.Conversations.Count>0,transcript=originalSession.Lines});
                }
                finally{await scheduler.DisposeAsync();safeToRelease=true;}
            }
        }
        finally
        {
            Console.CancelKeyPress-=handler;
            if(safeToRelease)
            {
                try{using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(45));var released=await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);Row(new{kind="cleanup",released});}
                finally{var after=await Inventory();bool preserved=before.All(b=>after.Contains(b));Row(new{kind="inventory_after",preserved,after});if(!preserved)throw new IOException("Pre-existing inventory changed; no further unload attempted.");}
            }
            else Row(new{kind="cleanup",outcome="unresolved scheduler drain; models preserved"});
        }
        writer.Dispose();
        if(conversationLab)ConversationLabReport.Write(path);
        Console.WriteLine("Conversation evaluation saved privately to "+path);
    }
    internal static SimulationWorld MakeWorld(string planning,string scenario,int? firstSpeaker=null)
    {
        var world=new SimulationWorld(new(){InitialPopulation=scenario=="group"?3:2,PopulationCap=scenario=="group"?3:2,Mode="real",Minds=new(){Planning=planning,InferencePermits=2},StartingHunger=0,StartingEnergy=90});world.Props.Clear();world.Foods.Clear();
        int first=firstSpeaker??(scenario is "preference" or "followup"?1:0);var a=world.Creatures[first];var b=world.Creatures[1-first];
        for(int i=0;i<world.Creatures.Count;i++){var f=world.Creatures[i];f.Position=f.PreviousPosition=f.Target=world.FindLand(new(760+i*36,490));f.NextDecision=1000;f.Personality=new(.4f,.7f,.8f,.6f,.5f,.8f,.8f);}
        a.FaceTarget=b.Position;var opening=world.Capture(a);a.PendingRequest=opening.RequestId;
        string speech=scenario switch{"introduction"=>"My name is "+a.Name+". What is your name?","preference"=>"I enjoy fishing by the pond.","feeling"=>"I feel lonely when nobody plays with me.","followup"=>"I want to make a fishing rod.","repeated-topic"=>"Is the clearing safe?",_=>"What would you like to learn about me?"};
        if(!world.Apply(new(opening,new("speak",a.Position,"Evaluation fixture",b.Id,speech))))throw new InvalidOperationException("Fixture invitation rejected.");
        var session=world.Conversations.Single();
        if(scenario=="group"){var third=world.Creatures[2];third.FaceTarget=session.Center;if(!world.JoinConversation(third.Id,session.Id))throw new InvalidOperationException("Group fixture could not join.");}
        ConversationFixture.UntilReady(world,session);
        string[] scripted=scenario switch{"followup"=>["Do you like making things?","I prefer fishing to chopping wood. What would you make?"],"repeated-topic"=>["I think the clearing is safe.","Do you think we are safe?","The clearing is protected.","Are we safe in this clearing?","It is a safe place.","Is the clearing still safe?"],_=>[]};
        foreach(string line in scripted)
        {
            var actor=world.Creatures.Single(f=>f.Id==session.NextSpeakerId);var c=world.Capture(actor);actor.PendingRequest=c.RequestId;
            if(!world.Apply(new(c,new("speak",actor.Position,"Evaluation fixture",Message:line))))throw new InvalidOperationException("Scripted setup speech rejected.");
            ConversationFixture.UntilReady(world,session);
        }
        if(scenario=="salient-event")
        {
            var responder=world.Creatures.Single(f=>f.Id==session.NextSpeakerId);
            Guid eventId=world.PublishEvent("fire",responder.Position,null,.55f,"I noticed smoke near the clearing.");
            var context=world.Capture(responder);
            if(context.Concern is not{Direct:true} concern||concern.Id!=eventId||context.PlanSocialTurn!=(planning!="off"))
                throw new InvalidOperationException("Salient-event fixture failed to exercise the selected production planning policy.");
        }
        return world;
    }
}
