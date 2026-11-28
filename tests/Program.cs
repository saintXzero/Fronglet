using System.Diagnostics;
using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.Persistence;

int checks = 0;
void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL " + label); checks++; Console.WriteLine("PASS " + label); }
var settings = new WorldSettings();
var world = new SimulationWorld(settings);
Check(world.Creatures.Count == 2 && world.Creatures.Select(c => c.Species).Distinct().Count() == 2, "Genesis contains both species");
Check(world.Creatures.Select(c => c.Id).Distinct().Count() == 2, "independent immutable identities");
Check(!world.PlaceFood(new(float.NaN, 10)) && !world.PlaceFood(new(-1, -1)) && !world.PlaceFood(new(SimulationWorld.RiverX(200), 200)), "invalid and water placement rejected");
Check(SimulationWorld.Walkable(new(SimulationWorld.RiverX(410), 410)), "bridge is walkable");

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
Check(bounded.TryEnqueue(context with { RequestId = Guid.NewGuid() }) && !bounded.TryEnqueue(context with { RequestId = Guid.NewGuid() }), "backpressure rejects overflow without blocking");
var stop = Stopwatch.StartNew(); await bounded.DisposeAsync();
Check(stop.Elapsed < TimeSpan.FromSeconds(2), "cancellation stops in-flight work");

foreach (int population in new[] { 2, 10, 20, 40 })
{
    var scale = new SimulationWorld(settings with { InitialPopulation = population });
    var clock = Stopwatch.StartNew();
    for (int i = 0; i < 6000; i++) scale.Step(.1f);
    clock.Stop();
    Check(scale.Creatures.All(c => c.Hunger is >= 0 and <= 100 && c.Energy is >= 0 and <= 100 && SimulationWorld.Walkable(c.Position)), $"{population} creatures / 6000 physics ticks remain bounded");
    Console.WriteLine($"PHYSICS_ONLY population={population} ticks=6000 elapsed_ms={clock.Elapsed.TotalMilliseconds:F2} (no rendering or real inference)");
}
var social = new SimulationWorld(settings with { InitialPopulation = 3 });
social.Creatures[2].Position = new(100,100);
var speaker = social.Creatures[0]; var listener = social.Creatures[1];
var hello = social.Capture(speaker); speaker.PendingRequest = hello.RequestId;
Check(social.Apply(new(hello,new("speak",speaker.Position,"Greeting a neighbor.",listener.Id,"Hello, it's Bii!"))), "nearby communication is a validated world action");
Check(speaker.Memories.Count == 1 && listener.Memories.Count == 1 && social.Creatures[2].Memories.Count == 0 && listener.Relationships[speaker.Id] == 51, "only participants remember local speech and gain affinity");
var tooSoon = social.Capture(speaker); speaker.PendingRequest = tooSoon.RequestId;
Check(!social.Apply(new(tooSoon,new("speak",speaker.Position,"Again",listener.Id,"Hello"))), "conversation cooldown prevents relationship farming");

var beforeChunks = social.Chunks.ToHashSet(); var beforePosition = speaker.Position;
social.Expand(true); social.Expand(false);
Check(beforeChunks.IsSubsetOf(social.Chunks) && social.Chunks.Count == 6 && speaker.Position == beforePosition, "adjacent chunk expansion preserves existing land and creatures");
Check(SimulationWorld.ChunkSeed(4317,0,0) == SimulationWorld.ChunkSeed(4317,0,0) && SimulationWorld.RiverX(100,4317) != SimulationWorld.RiverX(100,4318), "terrain generation depends on stable seed and chunk coordinates");
var save = WorldSnapshots.Capture(social);
var testDirectory = Path.Combine(Directory.GetCurrentDirectory(),"work","checks-"+Guid.NewGuid().ToString("N"));
string database = Path.Combine(testDirectory,"world.sqlite"); SqliteWorldStore.Save(database,save);
var restored = WorldSnapshots.Restore(SqliteWorldStore.Load(database));
Check(restored.Chunks.SetEquals(social.Chunks) && restored.Creatures[0].Id == speaker.Id && restored.Creatures[0].Memories[0].Text.Contains("it's") && restored.Time == social.Time && restored.Foods.Count == social.Foods.Count, "SQLite roundtrip preserves expansion, identity, memories and time");
Check(restored.Capture(restored.Creatures[0]).ExploreTarget == social.Capture(speaker).ExploreTarget, "save/load preserves simulation random generator continuation");
SqliteWorldStore.Save(database,WorldSnapshots.Capture(restored));
Check(SqliteWorldStore.Load(database).Chunks.Count == 6, "transactional save can replace an existing snapshot");
bool badSave = false; try { WorldSnapshots.Restore(save with { Version = 999 }); } catch(InvalidDataException) { badSave = true; }
Check(badSave, "unsupported save versions rejected");
Console.WriteLine($"ALL {checks} CORE CHECKS PASSED");

if (args.Contains("--live"))
{
    var profiles = LocalInferenceProvider.LoadProfiles(Path.Combine(Directory.GetCurrentDirectory(),"config","Models"));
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
