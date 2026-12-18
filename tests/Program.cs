using System.Diagnostics;
using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.Persistence;
using Fronglet.Audio;

if(args.Length==1&&args[0]=="--typed-speech-checks"){int count=0;await TypedSpeechRoutingChecks.RunAsync((ok,label)=>{if(!ok)throw new Exception("FAIL "+label);count++;Console.WriteLine("PASS "+label);});Console.WriteLine("TYPED SPEECH CHECKS PASSED "+count);return;}

if(args.Length==4&&args[0]=="--state-dialogue-eval"){await StateHallEvaluation.DialogueAsync(args[1],args[2],int.Parse(args[3]));return;}
if(args.Length==5&&args[0]=="--living-hall-live"){await StateHallEvaluation.HallAsync(args[1],args[2],int.Parse(args[3]),int.Parse(args[4]));return;}
if((args.Length is 6 or 7)&&args[0]=="--living-hall-live"&&args[5]=="--trace-opportunities"){await StateHallEvaluation.HallAsync(args[1],args[2],int.Parse(args[3]),int.Parse(args[4]),true,args.Length==7?int.Parse(args[6]):65536);return;}
if(args.Length==1&&args[0]=="--hall-opportunity-checks"){int count=0;await HallOpportunityTraceChecks.RunAsync((ok,label)=>{if(!ok)throw new Exception("FAIL "+label);count++;Console.WriteLine("PASS "+label);});Console.WriteLine("HALL OPPORTUNITY CHECKS PASSED "+count);return;}

if(args.Length==5&&args[0]=="--dialogue-efficiency-free"){await P2ConversationRun.RunAsync(args[1],args[2],"off",true,true,int.Parse(args[3]),args[4],true);return;}
if(args.Length==3&&args[0]=="--dialogue-efficiency"){await DialogueEfficiencyRun.RunAsync(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--conversation-lab-export"){ConversationLabReport.ExportProfiles(args[1],args[2]);return;}
if(args.Length is 5 or 6&&args[0]=="--conversation-lab"){await P2ConversationRun.RunAsync(args[1],args[2],args[3],true,true,Math.Clamp(int.Parse(args[4]),2,40),args.Length==6?args[5]:"all");return;}

if(args.Length==3&&args[0]=="--release-save-review"){ReleaseSaveReview.Run(args[1],args[2]);return;}

if(args.Length==1&&args[0]=="--p5-acceptance-review"){P5AcceptanceReview.Run();return;}
if(args.Length==4&&args[0]=="--p5-live-review"){await P5LiveReview.RunAsync(args[1],args[2],int.Parse(args[3]));return;}

if(args.Length==1&&args[0]=="--p5-review"){int count=0;P5SettlementChecks.Run((ok,label)=>{if(!ok)throw new Exception("FAIL "+label);count++;Console.WriteLine("PASS "+label);});Console.WriteLine("P5 CHECKS PASSED "+count);return;}
if(args.Length==1&&args[0]=="--p4-acceptance-review"){P4AcceptanceReview.Run();return;}
if(args.Length>0&&args[0]=="--capacity-lab"){await CapacityLabRun.RunAsync(args);return;}
if(args.Length==1&&args[0]=="--p4-review"){int count=0;void P4Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);count++;Console.WriteLine("PASS "+label);}await P4Checks.RunAsync(P4Check);P4AcceptanceReview.Run(P4Check);await P4LifecycleChecks.RunAsync(P4Check);Console.WriteLine("P4 CHECKS PASSED "+count);return;}
if(args.Length==1&&args[0]=="--coda-review"){await CodaReviewChecks.RunAsync();return;}
if(args.Length==1&&args[0]=="--p2-review"){await P2ReviewChecks.RunAsync();return;}
if(args.Length==4&&args[0] is "--p2-eval" or "--p2-eval-isolated"){await P2ConversationRun.RunAsync(args[1],args[2],args[3],args[0]=="--p2-eval-isolated");return;}

if(args.Length==2&&args[0] is "--backend-smoke" or "--backend-smoke-isolated"){await BackendSmokeRun.RunAsync(args[1],args[0]=="--backend-smoke-isolated");return;}
if(args.Length==2&&args[0] is "--six-frong" or "--six-frong-fast"){await SixFrongRun.RunAsync(args[1],args[0]=="--six-frong-fast");return;}
if(args.Length==2&&args[0]=="--conversation-live"){await ConversationLiveRun.RunAsync(args[1]);return;}
if(args.Length==2&&args[0]=="--thinking-probe"){await ThinkingProbeRun.RunAsync(args[1]);return;}
if(args.Length==2&&args[0]=="--calibrate-play"){await PlayCalibrationRun.RunAsync(args[1]);return;}
if(args.Length==1&&args[0]=="--calibrated-soak"){await CalibratedSoakRun.RunAsync();return;}
if(args.Length==1&&args[0]=="--calibrated-soak-serial"){await CalibratedSoakRun.RunAsync(true);return;}
if(args.Length==1&&args[0]=="--soak-context-probe"){await CalibratedSoakRun.ProbeAsync();return;}
if(args.Length==2&&args[0] is "--current-setup" or "--current-setup-fast"){await CurrentSetupRun.RunAsync(args[1],args[0]=="--current-setup-fast");return;}
if(args.Any(a=>a.StartsWith("--soak"))){await EcosystemRun.RunAsync(args.Contains("--soak-final"),args.Contains("--soak-policy"));return;}

if(args.Length==1&&args[0]=="--promise-outcome-checks"){PromiseOutcomeChecks.Run((ok,label)=>{if(!ok)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);});return;}

if(args.Length==1&&args[0]=="--landscape-ui-core"){int count=0;await LandscapeFinishChecks.RunAsync((ok,label)=>{if(!ok)throw new Exception("FAIL "+label);count++;Console.WriteLine("PASS "+label);});Console.WriteLine("LANDSCAPE UI CORE CHECKS PASSED "+count);return;}

int checks = 0;
void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL " + label); checks++; Console.WriteLine("PASS " + label); }
if(args.Length==1&&args[0]=="--egg-onboarding"){LifecycleChecks.Run(Check);Console.WriteLine($"EGG ONBOARDING CHECKS PASSED {checks}");return;}
await DialogueEfficiencyChecks.RunAsync(Check);
await ConversationStateChecks.RunAsync(Check);
await TypedSpeechRoutingChecks.RunAsync(Check);
await CreationPreviewChecks.RunAsync(Check);
await PersonalPlanChecks.RunAsync(Check);
PromiseOutcomeChecks.Run(Check);
EconomyRepairChecks.Run(Check);
await HallProvisioningChecks.RunAsync(Check);
await HallOpportunityTraceChecks.RunAsync(Check);
VocalLanguageChecks.Run(Check);
FriendVisitChecks.Run(Check);
await P4Checks.RunAsync(Check);
P4AcceptanceReview.Run(Check);
await P4LifecycleChecks.RunAsync(Check);
var settings = new WorldSettings();
var world = new SimulationWorld(settings);
Check(world.Creatures.Count == 2 && world.Creatures.Select(c => c.Species).Distinct().Count() == 2, "Genesis contains both species");
Check(world.Creatures.Select(c => c.Id).Distinct().Count() == 2, "independent immutable identities");
var water=world.Terrain.Plots.First(p=>world.Terrain.WaterMask(p)==15).Center;
Check(!world.PlaceFood(new(float.NaN, 10)) && !world.PlaceFood(new(-1, -1)) && !world.PlaceFood(water), "invalid, void and water placement rejected");
Check(world.Terrain.Plots.Any(p=>world.Terrain.WaterMask(p) is 1 or 2 or 4 or 8), "shoreline includes diagonal split land/water plots");

var twin = new SimulationWorld(settings);
world.Creatures[0].Action = twin.Creatures[0].Action = "explore";
world.Creatures[0].Target = twin.Creatures[0].Target = new(470, 380);
for (int i = 0; i < 100; i++) { world.Step(.1f); twin.Step(.1f); }
Check(world.Creatures[0].Position == twin.Creatures[0].Position && world.Creatures[0].Hunger == twin.Creatures[0].Hunger && world.Time == twin.Time, "fixed physical simulation repeats for same inputs");

var mock = new MockInferenceProvider();
var context = world.Capture(world.Creatures[0]);
Check((await mock.DecideAsync(context with { Hunger = 80, NearestFood = new(370,320) }, default)).Action == "eat", "mock chooses food for hunger");
Check((await mock.DecideAsync(context with { Energy = 10 }, default)).Action == "sleep", "mock chooses rest for low energy");

var subject = world.Creatures[0];
subject.PendingRequest = context.RequestId;
Check(!world.Apply(new(context with { RequestId = Guid.NewGuid() }, new("wait", context.Position, "forged"))) && subject.PendingRequest == context.RequestId, "unmatched response cannot clear active request");
Check(!world.Apply(new(context with { Revision = subject.Revision - 1 }, new("wait", context.Position, "stale"))) && subject.PendingRequest == null, "stale revision discarded and request cleared");
subject.PendingRequest = context.RequestId;
Check(!world.Apply(new(context with { Revision = subject.Revision }, new("rewrite_health", context.Position, "invalid"))) && world.RejectedActions == 1 && subject.Health == 100, "invalid actions cannot mutate health");

subject.Position = new(370, 320); subject.Hunger = 80; subject.Action = "eat"; subject.Target = subject.Position;
float before = world.Foods[0].Portions;
for (int i = 0; i < 30; i++) world.Step(.1f);
Check(subject.Hunger < 60 && world.Foods[0].Portions < before, "eating consumes finite food and reduces hunger");
subject.Energy = 10; subject.Action = "sleep";
for (int i = 0; i < 50; i++) world.Step(.1f);
Check(subject.Energy > 20, "sleep restores bounded energy");

var queuedWorld = new SimulationWorld(settings);
// Keep this scheduling check independent of social invitations, which correctly
// invalidate a partner's pending autonomous action when conversation starts.
foreach(var creature in queuedWorld.Creatures)creature.NextSocialTime=100;
await using (var scheduler = new CognitionScheduler(mock, 1, 2))
{
    Check(queuedWorld.QueueDecisions(scheduler) == 2 && queuedWorld.QueueDecisions(scheduler) == 0, "one outstanding request per creature");
    int received = 0; var deadline = Stopwatch.StartNew();
    while (received < 2 && deadline.Elapsed < TimeSpan.FromSeconds(3))
    {
        while (scheduler.TryTake(out var result)) { Check(result != null && queuedWorld.Apply(result), "queued independent mock result accepted"); received++; }
        await Task.Delay(10);
    }
    Check(received == 2, "FIFO queue serves both creatures");
}
var blocked = new BlockingProvider();
var bounded = new CognitionScheduler(blocked, 1, 1);
Check(bounded.TryEnqueue(context), "bounded queue accepts first item");
await blocked.Entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
Check(!bounded.TryEnqueue(context with { RequestId = Guid.NewGuid() }), "scheduler refuses duplicate outstanding actor work");
Check(bounded.TryEnqueue(context with { CreatureId=Guid.NewGuid(),RequestId = Guid.NewGuid() }) && !bounded.TryEnqueue(context with { CreatureId=Guid.NewGuid(),RequestId = Guid.NewGuid() }), "backpressure rejects overflow without blocking");
var stop = Stopwatch.StartNew(); await bounded.DisposeAsync();
Check(stop.Elapsed < TimeSpan.FromSeconds(2), "cancellation stops in-flight work");

foreach (int population in new[] { 2, 10, 20, 40 })
{
    var scale = new SimulationWorld(settings with { InitialPopulation = population });
    var clock = Stopwatch.StartNew();
    for (int i = 0; i < 6000; i++) scale.Step(.1f);
    clock.Stop();
    Check(scale.Creatures.All(c => c.Hunger is >= 0 and <= 100 && c.Energy is >= 0 and <= 100 && scale.CanWalk(c.Position)), $"{population} creatures / 6000 physics ticks remain bounded");
    Console.WriteLine($"PHYSICS_ONLY population={population} ticks=6000 elapsed_ms={clock.Elapsed.TotalMilliseconds:F2} (no rendering or real inference)");
}
var social = new SimulationWorld(settings with { InitialPopulation = 3 });
social.Creatures[2].Position = new(100,100);
var speaker = social.Creatures[0]; var listener = social.Creatures[1];
speaker.FaceTarget=listener.Position;
var hello = social.Capture(speaker); speaker.PendingRequest = hello.RequestId;
Check(social.Apply(new(hello,new("speak",speaker.Position,"Greeting a neighbor.",listener.Id,"Hello, it's Bii!"))), "nearby communication is a validated world action");
for(int i=0;i<80&&social.Conversations[0].Phase!="talk";i++)social.Step(.05f);
ConversationFixture.UntilReady(social,social.Conversations.Single());
Check(speaker.Memories.Count == 1 && listener.Memories.Count == 1 && social.Creatures[2].Memories.Count == 0 && listener.Relationships[speaker.Id] == 51, "only participants remember local speech and gain affinity");
var tooSoon = social.Capture(speaker); speaker.PendingRequest = tooSoon.RequestId;
Check(!social.Apply(new(tooSoon,new("speak",speaker.Position,"Again",listener.Id,"Hello"))), "conversation cooldown prevents relationship farming");

// Separate fixture: do not advance the original save/terrain fixture.
foreach(int speed in new[]{1,2,4})
{
    var timingWorld=new SimulationWorld(settings with{InitialPopulation=3});
    timingWorld.Creatures[2].Position=new(100,100);
    var a=timingWorld.Creatures[0];var b=timingWorld.Creatures[1];a.FaceTarget=b.Position;
    var start=timingWorld.Capture(a);a.PendingRequest=start.RequestId;
    Check(timingWorld.Apply(new(start,new("speak",a.Position,"Greeting",b.Id,"Hello friend!"))),"presentation fixture starts");
    for(int i=0;i<240&&timingWorld.Conversations[0].Phase!="talk";i++)timingWorld.Step(.05f,false);
    var session=timingWorld.Conversations[0];
    Check(session.PresentationId.HasValue&&!timingWorld.ConversationReadySpeaker(b.Id),"opening holds next speaker");
    var command=timingWorld.TakeConversationPresentations().Single();
    Check(!timingWorld.TakeConversationPresentations().Any(),"speech command emitted once");
    for(int i=0;i<100;i++)
    {
        timingWorld.AdvanceConversationPresentation(.05,_=>true);
        for(int j=0;j<speed;j++)timingWorld.Step(.05f,false);
    }
    Check(!timingWorld.ConversationReadySpeaker(b.Id)&&session.PresentationId==command.MessageId,$"{speed}x: active voice holds the turn beyond minimum duration");
    // No advancement means paused; no second dispatch or hidden state transition.
    Check(!timingWorld.TakeConversationPresentations().Any()&&!timingWorld.ConversationReadySpeaker(b.Id),"paused presentation remains reserved");
    timingWorld.AdvanceConversationPresentation(.05,_=>false);
    Check(!timingWorld.ConversationReadySpeaker(b.Id),"comprehension follows completion");
    timingWorld.AdvanceConversationPresentation(.9,_=>false);
    Check(timingWorld.ConversationReadySpeaker(b.Id),$"{speed}x: responder eligible after completion and comprehension");
    if(speed==1)
    {
        var stale=timingWorld.Capture(b);b.PendingRequest=stale.RequestId;
        Check(!timingWorld.Apply(new(stale with{ConversationRevision=stale.ConversationRevision-1},new("speak",b.Position,"stale",a.Id,"Stale reply"))),"old conversation revision rejected");
        string[] replies={"What games do you enjoy?","I like climbing rocks. Do you?","Do you ever feel lonely?","I miss the pond at night. What about you?","Want to explore the east bank?","Should we look for a quiet place?","What do you hope to learn?","I want to build a shelter. Will you help?","What would you like to do tomorrow?"};
        foreach(string reply in replies)
        {
            var actor=timingWorld.Creatures.First(f=>f.Id==session.NextSpeakerId);
            var peer=actor.Id==a.Id?b:a;
            var turn=timingWorld.Capture(actor);actor.PendingRequest=turn.RequestId;
            Check(timingWorld.Apply(new(turn,new("speak",actor.Position,"reply",peer.Id,reply))),"distinct scripted reply accepted");
            Check(!timingWorld.ConversationReadySpeaker(peer.Id),"no next turn during presentation");
            Check(timingWorld.TakeConversationPresentations().Count()==1,"one command per accepted reply");
            timingWorld.AdvanceConversationPresentation(4.5,_=>false);
            timingWorld.AdvanceConversationPresentation(1,_=>false);
            timingWorld.Step(.05f,false);
        }
        Check(session.Lines.Count==10&&session.Lines.Select(l=>l.Id).Distinct().Count()==10,"two-person transcript accepts ten distinct outputs with muted fallback");
    }
}
ConversationRepairChecks.Run(Check);
var beforeChunks = social.Chunks.ToHashSet(); var beforePosition = speaker.Position;
social.Expand(true); social.Expand(false);
Check(beforeChunks.IsSubsetOf(social.Chunks) && social.Chunks.Count == beforeChunks.Count+2 && speaker.Position == beforePosition, "adjacent chunk expansion preserves existing land and creatures");
Check(SimulationWorld.ChunkSeed(4317,0,0) == SimulationWorld.ChunkSeed(4317,0,0) && PlotTerrain.Hash(4317,20,20)!=PlotTerrain.Hash(4318,20,20), "terrain generation depends on stable seed and chunk coordinates");
var save = WorldSnapshots.Capture(social);
var testDirectory = Path.Combine(Directory.GetCurrentDirectory(),"work","checks-"+Guid.NewGuid().ToString("N"));
string database = Path.Combine(testDirectory,"world.sqlite"); SqliteWorldStore.Save(database,save);
var restored = WorldSnapshots.Restore(SqliteWorldStore.Load(database));
Check(restored.Chunks.SetEquals(social.Chunks) && restored.Creatures[0].Id == speaker.Id && restored.Creatures[0].Memories[0].Text.Contains("it's") && restored.Time == social.Time && restored.Foods.Count == social.Foods.Count, "SQLite roundtrip preserves expansion, identity, memories and time");
Check(restored.Capture(restored.Creatures[0]).ExploreTarget == social.Capture(speaker).ExploreTarget, "save/load preserves simulation random generator continuation");
SqliteWorldStore.Save(database,WorldSnapshots.Capture(restored));
Check(SqliteWorldStore.Load(database).Chunks.Count == social.Chunks.Count, "transactional save can replace an existing snapshot");
bool badSave = false; try { WorldSnapshots.Restore(save with { Version = 999 }); } catch(InvalidDataException) { badSave = true; }
Check(badSave, "unsupported save versions rejected");
var originalPlots=world.Terrain.Plots.ToHashSet();world.Expand(true);
Check(originalPlots.IsSubsetOf(world.Terrain.Plots) && !world.CanWalk(new(0,0)),"irregular plot coastline is retained when expanding");
var coastRows=world.Terrain.Plots.GroupBy(p=>p.Y).Select(row=>row.Min(p=>p.X)).Distinct().Count();
Check(coastRows>2,"outer coastline has plot-sized protrusions and cutouts into the void");
var expandedCenter=world.FindLand(new(world.MapWidth-SimulationWorld.ChunkWidth/2,SimulationWorld.ChunkHeight/2));
Check(Navigation.Route(world,world.Creatures[0].Position,expandedCenter).Count>0,"expanded land joins the existing island across the former void border");
var blockedStart=water-new Vector2(200,0);var blockedEnd=water+new Vector2(200,0);
var path=Navigation.Route(world,world.FindLand(blockedStart),world.FindLand(blockedEnd));
Check(path.Count>1 && path.All(world.CanWalk),"routing finds land around a pond without a bridge");
var pickupFrong=world.Creatures[0];var oldContext=world.Capture(pickupFrong);pickupFrong.PendingRequest=oldContext.RequestId;
Check(world.BeginPickup(pickupFrong.Id) && pickupFrong.PendingRequest==null && !world.Apply(new(oldContext,new("explore",oldContext.ExploreTarget,"stale"))),"pickup invalidates pending cognition");
var heldAt=pickupFrong.Position;for(int i=0;i<20;i++)world.Step(.05f);
Check(pickupFrong.Position==heldAt,"held Frong cannot keep walking underneath the cursor");
Check(world.ReleasePickup(pickupFrong.Id,water)==heldAt && !pickupFrong.Held,"water drop returns Frong to valid original land");
var stone=world.Props.First(p=>p.Kind=="rock");world.BeginPickup(stone.Id);world.ReleasePickup(stone.Id,new(755,555));world.Expand(true);
Check(world.Props.Select(p=>p.Id).Distinct().Count()==world.Props.Count && stone.Position==PlotTerrain.At(stone.Position).Center,"stones snap to plots and expansion does not duplicate moved props");
var lift=new PickupMotion(Vector2.Zero);for(int i=0;i<30;i++)lift.Step(1/60f);float raised=lift.Height;lift.Release(Vector2.Zero);lift.Step(1/60f);float firstFall=lift.VerticalVelocity;lift.Step(1/60f);
Check(raised>30 && lift.Height<raised && lift.VerticalVelocity<firstFall,"pickup eases upward and dropped objects accelerate under gravity");
for(int i=0;i<90;i++)lift.Step(1/60f);Check(lift.Settled && lift.Height==0,"dropped props settle exactly at ground level");
var quickLift=new PickupMotion(Vector2.Zero);quickLift.Release(new(20,20));float quickPeak=0;for(int i=0;i<120;i++){quickLift.Step(1/60f);quickPeak=Math.Max(quickPeak,quickLift.Height);}
Check(quickPeak>=32 && quickLift.Settled,"fast drags still finish a visible lift before falling");
var movedRestore=WorldSnapshots.Restore(WorldSnapshots.Capture(world));
Check(movedRestore.Terrain.Plots.SetEquals(world.Terrain.Plots) && movedRestore.Props.First(p=>p.Id==stone.Id).Position==stone.Position,"save preserves exact plot footprint and relocated stones");
var capped=new SimulationWorld(settings with{InitialPopulation=8,GroundPopulationCap=0,SunPopulationCap=3});
Check(capped.Creatures.Count==3 && capped.Creatures.All(f=>f.Species=="sun"),"per-type caps constrain initial population without duplicating models");
var profilesForStore=ModelConfigurationStore.Read(Path.Combine(Directory.GetCurrentDirectory(),"config"));
string configCheck=Path.Combine(testDirectory,"config");ModelConfigurationStore.Save(configCheck,profilesForStore);
Check(ModelConfigurationStore.Read(configCheck).SequenceEqual(ModelConfigurationStore.NormalizeAndValidate(profilesForStore)),"editable model settings roundtrip through one atomic document");
bool invalidProfile=false;try{ModelConfigurationStore.Save(configCheck,[profilesForStore[0] with{ConcurrencyLimit=0},profilesForStore[1]]);}catch(InvalidDataException){invalidProfile=true;}
Check(invalidProfile && ModelConfigurationStore.Read(configCheck).SequenceEqual(ModelConfigurationStore.NormalizeAndValidate(profilesForStore)),"invalid model settings preserve the previous valid configuration");
var voiceId=Guid.Parse("2a2dd87b-39ef-4b41-a3f0-caa1b9832751");var pcm=VoiceSynth.Synthesize(voiceId,"Hello, friend! What have you found?");
Check(pcm.SequenceEqual(VoiceSynth.Synthesize(voiceId,"Hello, friend! What have you found?")) && !pcm.SequenceEqual(VoiceSynth.Synthesize(voiceId,"Come look!")),"procedural meows are deterministic and shaped by the sentence");
Check(!pcm.SequenceEqual(VoiceSynth.Synthesize(Guid.NewGuid(),"Hello, friend! What have you found?")) && pcm.Length<22050*2*4,"creatures have distinct bounded synthetic voices");
var legacy=WorldSnapshots.Capture(social) with {Version=1,Plots=null,Props=null};
legacy=legacy with {Creatures=legacy.Creatures.Select((creature,index)=>index==0?creature with{X=1,Y=1}:creature).ToList()};
var imported=WorldSnapshots.Restore(legacy);
Check(imported.Creatures[0].Id==social.Creatures[0].Id && imported.CanWalk(imported.Creatures[0].Position) && imported.Creatures[0].Memories.SequenceEqual(social.Creatures[0].Memories),"legacy saves retain identity and memory while relocating invalid old positions");
GameplayChecks.Run(Check);
P5SettlementChecks.Run(Check);
P5AcceptanceReview.Run(Check);
P6NavigationChecks.Run(Check);
MotionChecks.Run(Check);
AwarenessChecks.Run(Check);
await SocialCognitionChecks.RunAsync(Check);
await P2ConversationChecks.RunAsync(Check);
await P2ReviewChecks.RunAsync(Check);
await ObservationReviewChecks.RunAsync(Check);
PerceptionKnowledgeChecks.Run(Check);
EconomyChecks.Run(Check);
ScreamChecks.Run(Check);
GroupConversationChecks.Run(Check);
LifecycleChecks.Run(Check);
AppraisalChecks.Run(Check);
PreferenceChecks.Run(Check);
DeveloperChecks.Run(Check);
await LocalProviderChecks.RunAsync(Check);
await ModelRuntimeChecks.RunAsync(Check);
await BackendStabilityChecks.RunAsync(Check);
SaveLibraryChecks.Run(Check);
await LandscapeFinishChecks.RunAsync(Check);
await BenchmarkProtocolChecks.RunAsync(Check);
Console.WriteLine($"ALL {checks} CORE CHECKS PASSED");

if (args.Contains("--live"))
{
    var profiles = ModelConfigurationStore.Read(Path.Combine(Directory.GetCurrentDirectory(),"config"));
    var provider = new LocalInferenceProvider(profiles); await provider.ValidateAsync(default);
    foreach (var profile in profiles)
    {
        var c = context with { ModelProfile = profile.RegistryId, Species = profile.RegistryId.StartsWith("sun") ? "sun" : "ground", Hunger = 85, Energy = 70, NearestFood = new(370,320), Nearby = null };
        var watch = Stopwatch.StartNew(); var decision = await provider.DecideAsync(c,default); watch.Stop();
        Check(decision.Action is "eat" or "explore" or "wait" or "sleep", "LIVE parsed survival decision: " + profile.ApiModelId);
        Console.WriteLine($"LIVE_SURVIVAL model={profile.ApiModelId} expected=eat actual={decision.Action} latency_ms={watch.Elapsed.TotalMilliseconds:F0}");
        foreach(int concurrency in new[]{1,2,4})
        {
            watch.Restart();
            var decisions = await Task.WhenAll(Enumerable.Range(0,concurrency).Select(_ => provider.DecideAsync(c with { RequestId = Guid.NewGuid() }, default))); watch.Stop();
            Check(decisions.All(d => d.Action is "eat" or "explore" or "wait" or "sleep"), $"LIVE valid action batch {concurrency}: {profile.ApiModelId}");
            Console.WriteLine($"LIVE_BATCH model={profile.ApiModelId} concurrency={concurrency} elapsed_ms={watch.Elapsed.TotalMilliseconds:F0}");
        }
        var conversation = await provider.DecideAsync(c with { Hunger = 10, Energy = 85, Nearby = new(listener.Id,listener.Name,listener.Species), SocialOpportunity = true, RecentMemory = "Wop-tik greeted you and asked what you found." },default);
        Check(conversation.Action is "speak" or "explore" or "sleep" or "eat" or "wait", "LIVE independent social opportunity: " + profile.ApiModelId);
        Console.WriteLine($"LIVE_SOCIAL model={profile.ApiModelId} action={conversation.Action} speech={conversation.Message}");
    }
    Console.WriteLine($"LIVE_TOTAL completed={provider.Completed} failed={provider.Failed} output_tokens={provider.OutputTokens}");
}

sealed class BlockingProvider : IInferenceProvider
{
    public string Label => "test-only blocker";
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public async Task<Decision> DecideAsync(DecisionContext context, CancellationToken token)
    { Entered.TrySetResult(); await Task.Delay(Timeout.Infinite, token); return new("wait", context.Position, "unreachable"); }
}
