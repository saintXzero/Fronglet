using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;

namespace Fronglet.Simulation;

public sealed record WorldSettings
{
    private CognitionTuning _minds=new();
    public CognitionTuning Minds {get=>_minds;init=>_minds=value??new();}
    public int Seed { get; init; } = 4317;
    public int PopulationCap { get; init; } = 40;
    public int InitialPopulation { get; init; } = 2;
    public float FixedStepSeconds { get; init; } = .05f;
    public float DecisionIntervalSeconds { get; init; } = 3;
    public int MockConcurrency { get; init; } = 4;
    public string Mode { get; init; } = "mock";
    public int InitialChunkColumns { get; init; } = 3;
    public int InitialChunkRows { get; init; } = 3;
    public int GroundPopulationCap { get; init; } = 40;
    public int SunPopulationCap { get; init; } = 40;
    public int InventorySlots { get; init; } = 6;
    public float SettlementSpacing {get;init;}=180;
    public float SettlementRadius {get;init;}=160;
    public int MaxConversationParticipants { get; init; } = 5;
    public bool StartWithEgg {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool AllowEggVisitor {get;init;}
    public float DayLengthSeconds {get;init;}=360;
    public float SimulationSpeed {get;init;}=1;
    public bool AutosaveEnabled {get;init;}=true;
    public float AutosaveIntervalSeconds {get;init;}=60;
    public float ZoomSensitivity {get;init;}=1;
    public float ObservationSensitivity {get;init;}=1;
    public bool Translation {get;init;}
    public int VoiceLimit {get;init;}=6;
    public float VoiceVolume {get;init;}=.85f;
    public string VoiceSoundVersion {get;init;}="1.0";
    public bool ReducedMotion {get;init;}
    public bool ShowGraphicsMemory {get;init;}
    private PersonalityDefaults? _personalityDefaults;
    public PersonalityDefaults PersonalityDefaults {get=>_personalityDefaults??Fronglet.Simulation.PersonalityDefaults.Standard;init=>_personalityDefaults=value;}
    public float StartingHunger {get;init;}=30;
    public float StartingEnergy {get;init;}=80;
    public float StartingHealth {get;init;}=100;
    public IReadOnlyDictionary<string,CreatureTypeDefaults>? CreatureDefaultsByType {get;init;}
    public CreatureTypeDefaults DefaultsForType(string species)=>CreatureDefaultsByType?.GetValueOrDefault(species)??new(PersonalityDefaults,StartingHunger,StartingEnergy,StartingHealth);
    public bool SameConfiguration(WorldSettings other)=>this with{CreatureDefaultsByType=null}==other with{CreatureDefaultsByType=null}&&(CreatureDefaultsByType??new Dictionary<string,CreatureTypeDefaults>()).OrderBy(p=>p.Key).SequenceEqual((other.CreatureDefaultsByType??new Dictionary<string,CreatureTypeDefaults>()).OrderBy(p=>p.Key));
    public bool DevMode {get;init;}
    public static WorldSettings Load(string path)
    {
        var settings = JsonSerializer.Deserialize<WorldSettings>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Missing world settings.");
        settings.Validate(); return settings;
    }
    public void Validate()
    {
        var settings = this;
        if(VoiceSoundVersion is not("1.0" or "2.0"))throw new InvalidDataException("Invalid speech sound version.");
        PersonalityDefaults.Validate();CreatureTypeDefaults.ValidateAll(CreatureDefaultsByType);
        Minds.Validate();
        if(!float.IsFinite(SettlementSpacing)||SettlementSpacing is <100 or >500||!float.IsFinite(SettlementRadius)||SettlementRadius is <80 or >320)throw new InvalidDataException("Invalid settlement spacing/radius.");
        if(!float.IsFinite(StartingHunger)||StartingHunger is <0 or >100||!float.IsFinite(StartingEnergy)||StartingEnergy is <0 or >100||!float.IsFinite(StartingHealth)||StartingHealth is <1 or >100)throw new InvalidDataException("Invalid starting creature values.");
        if(!float.IsFinite(DayLengthSeconds)||DayLengthSeconds is <60 or >3600||!float.IsFinite(SimulationSpeed)||SimulationSpeed is <.25f or >4||!float.IsFinite(AutosaveIntervalSeconds)||AutosaveIntervalSeconds is <15 or >1800||!float.IsFinite(ZoomSensitivity)||ZoomSensitivity is <.25f or >3||!float.IsFinite(ObservationSensitivity)||ObservationSensitivity is <0 or >3||VoiceLimit is <1 or >8||!float.IsFinite(VoiceVolume)||VoiceVolume is <0 or >1)throw new InvalidDataException("Invalid world preferences.");
        if(InventorySlots is <1 or >24 || MaxConversationParticipants is <2 or >16)throw new InvalidDataException("Invalid inventory or conversation limits.");
        if(InitialChunkColumns is < 1 or > 8 || InitialChunkRows is < 1 or > 8 || InitialChunkColumns*InitialChunkRows>64 || GroundPopulationCap is < 0 or > 1000 || SunPopulationCap is < 0 or > 1000) throw new InvalidDataException("Invalid initial map size or species population limits.");
        if (settings.PopulationCap is < 1 or > 1000 || settings.InitialPopulation < 1 || settings.InitialPopulation > settings.PopulationCap || !float.IsFinite(settings.FixedStepSeconds) || settings.FixedStepSeconds is < .01f or > 1 || !float.IsFinite(settings.DecisionIntervalSeconds) || settings.DecisionIntervalSeconds < 1 || settings.MockConcurrency is < 1 or > 8 || settings.Mode is not ("mock" or "real"))
            throw new InvalidDataException("Invalid world settings.");
    }
}

public sealed partial class Frong
{
    public Guid Id { get; }
    public string Name { get; }
    public string Species { get; }
    public string ModelProfile { get; }
    public Vector2 Position { get; internal set; }
    public Vector2 PreviousPosition { get; internal set; }
    public Vector2 Velocity { get; internal set; }
    public bool Held { get; internal set; }
    public List<Vector2> Route { get; } = [];
    public Vector2 Target { get; internal set; }
    public float Hunger { get; internal set; } = 30;
    public float Energy { get; internal set; } = 80;
    public float Health { get; internal set; } = 100;
    public string Action { get; internal set; } = "wait";
    public string LastIntent { get; internal set; } = "Taking in a new world.";
    public double NextDecision { get; internal set; }
    public Guid? PendingRequest { get; internal set; }
    public string CognitionStage {get;internal set;}="idle";
    public int Revision { get; internal set; }
    public double NextSocialTime { get; internal set; }
    public double ActionUntil { get; internal set; }
    public double SpeechUntil { get; internal set; }
    public string? LastSpeech { get; internal set; }
    public List<MemoryEvent> Memories { get; } = [];
    public Dictionary<Guid, float> Relationships { get; } = [];
    public bool IsDead { get; internal set; }
    public string DeathCause { get; internal set; } = "";
    public float Bleeding { get; internal set; }
    public Guid? ConversationPartnerId { get; internal set; }
    public Vector2? FaceTarget { get; internal set; }
    public Guid? HomeId { get; internal set; }
    public Guid? WorkplaceId { get; internal set; }
    public string WorkRole { get; internal set; } = "";
    public string Tool { get; internal set; } = "";
    public float WorkProgress { get; internal set; }
    public Guid? ActiveTreeId { get; internal set; }
    internal double NextBloodMark { get; set; }
    public Frong(Guid id, string name, string species, Vector2 position)
    { Id = id; Name = name; Species = species; ModelProfile = species + "-default"; Position = PreviousPosition = Target = position; }
}
public sealed record MemoryEvent(double Time, Guid OtherId, string Text);

public sealed class Food(int id, Vector2 position, string kind = "apple")
{
    public int Id { get; } = id;
    public Vector2 Position { get; } = position;
    public float Portions { get; internal set; } = 4;
    public string Kind { get; } = kind;
}

public sealed partial class SimulationWorld
{
    public const int Width = 1120, Height = 760;
    public const int ChunkWidth = 560, ChunkHeight = 380;
    public HashSet<ChunkCoordinate> Chunks { get; } = [];
    public PlotTerrain Terrain { get; }
    public List<WorldProp> Props { get; } = [];
    public int MapWidth => (Chunks.Max(c => c.X) + 1) * ChunkWidth;
    public int MapHeight => (Chunks.Max(c => c.Y) + 1) * ChunkHeight;
    public WorldSettings Settings { get; private set; }
    public List<Frong> Creatures { get; } = [];
    public List<Food> Foods { get; } = [];
    public double Time { get; private set; }
    internal void RestoreTime(double time) => Time = time;
    public int RejectedActions { get; private set; }
    private readonly DeterministicRandom _random;
    public ulong RandomState => _random.State;
    internal void RestoreRandom(ulong state) => _random.State = state;
    public SimulationWorld(WorldSettings settings):this(settings,2){}
    public SimulationWorld(WorldSettings settings, int terrainVersion)
    {
        settings.Validate(); Settings = settings; _random = new DeterministicRandom(unchecked((uint)settings.Seed) + 1UL);
        Terrain=new(settings.Seed){AlgorithmVersion=terrainVersion};
        for(int cy=0;cy<settings.InitialChunkRows;cy++) for(int cx=0;cx<settings.InitialChunkColumns;cx++) Chunks.Add(new(cx,cy));
        foreach(var chunk in Chunks) Terrain.GenerateChunk(chunk,Chunks);
        for (int i = 0; i < settings.InitialPopulation; i++)
        {
            if(i>=settings.GroundPopulationCap+settings.SunPopulationCap)break;
            string species=i%2==0?"ground":"sun";
            if(Creatures.Count(f=>f.Species==species)>=(species=="ground"?settings.GroundPopulationCap:settings.SunPopulationCap)) species=species=="ground"?"sun":"ground";
            Vector2 spawn = FindLand(new(760 + i % 8 * 30, 490 + i / 8 * 26));
            Creatures.Add(new Frong(Guid.NewGuid(), i == 0 ? "Bii-kru-pi" : i == 1 ? "Wop-tik" : $"Mrr-{i + 1}-bii", species, spawn));
        }
        // Keep each in-footprint starter food on land if the new shoreline passes through its old anchor.
        // Old terrain versions keep their exact previous placement behavior.
        void StartFood(Vector2 p)=>PlaceFood(terrainVersion==PlotTerrain.NaturalWaterVersion && Terrain.Plots.Contains(PlotTerrain.At(p)) ? FindLand(p) : p);
        StartFood(new(370,320)); StartFood(new(580,440)); StartFood(new(780,350));
        PlaceFood(FindLand(new(730,530)),"berries"); PlaceFood(FindLand(new(850,460)),"mushroom"); GenerateProps();InitializeEconomy(applyStartingNeeds:true);InitializeLifecycle();
    }
    public bool CanWalk(Vector2 p) => Terrain.CanWalk(p);
    public Vector2 FindLand(Vector2 near)
    {
        if(CanWalk(near)) return near;
        return Terrain.Plots.Select(p=>p.Center).Where(CanWalk).MinBy(p=>Vector2.DistanceSquared(p,near));
    }
    public void UpdateSpeciesLimits(int ground,int sun)
    {
        var updated=Settings with {GroundPopulationCap=ground,SunPopulationCap=sun};updated.Validate();Settings=updated;
    }
    public void UpdatePreferences(WorldSettings preferences)
    {preferences.Validate();if(preferences.Seed!=Settings.Seed||preferences.Mode!=Settings.Mode||preferences.PopulationCap<Creatures.Count(f=>!f.IsDead))throw new InvalidDataException("Keep the seed/mode unchanged and the population cap above the living population.");Settings=preferences;SaveRevision++;}
    public void RebuildTerrain(IEnumerable<Plot>? plots=null)
    {
        Terrain.Plots.Clear();
        if(plots!=null) foreach(var plot in plots) Terrain.Plots.Add(plot);
        else foreach(var chunk in Chunks) Terrain.GenerateChunk(chunk,Chunks);
    }
    public void GenerateProps(ChunkCoordinate? onlyChunk=null)
    {
        var existing=Props.Select(p=>PlotTerrain.At(p.Position)).ToHashSet();
        foreach(var tile in Terrain.Plots)
        {
            if(onlyChunk!=null && (tile.X*PlotTerrain.Size/ChunkWidth!=onlyChunk.X || tile.Y*PlotTerrain.Size/ChunkHeight!=onlyChunk.Y))continue;
            if(existing.Contains(tile) || !CanWalk(tile.Center) || Vector2.DistanceSquared(tile.Center,new(790,500))<120*120) continue;
            uint hash=PlotTerrain.Hash(Settings.Seed,tile.X,tile.Y), forest=PlotTerrain.Hash(Settings.Seed,tile.X/6,tile.Y/6);
            string? kind=hash%83==0?"rock":hash%53==0?"bush":forest%5<2 && hash%13==0?"tree":null;
            if(kind==null) continue;
            byte[] id=new byte[16]; BitConverter.GetBytes(hash).CopyTo(id,0);BitConverter.GetBytes(tile.X).CopyTo(id,4);BitConverter.GetBytes(tile.Y).CopyTo(id,8);BitConverter.GetBytes(Settings.Seed).CopyTo(id,12);
            Props.Add(new(new Guid(id),kind,tile));
        }
    }
    public void CancelCognition()
    {
        foreach(var session in Conversations)InvalidateConversationTurn(session);
        foreach(var f in Creatures) { f.PendingRequest=null;f.CognitionStage="idle";f.Revision++;f.NextDecision=Time+.5;if(f.Action=="meditate")f.Action="wait"; }
    }
    public bool BeginPickup(Guid id)
    {
        var f=Creatures.Find(c=>c.Id==id);
        if(f!=null) { if(f.IsDead)return false; if(ConversationFor(f.Id)!=null) EndConversationFor(f.Id,"interrupted when I was picked up"); _friendVisits.Remove(f.Id);if(_plans.TryGetValue(f.Id,out var promise)&&HasActivePlan(f.Id))StopPlan(f,promise,"Interrupted when I was picked up."); f.ObserverDiscomfort=Math.Min(100,f.ObserverDiscomfort+2);PublishEvent("pickup",f.Position,f.Id,.2f,"The observer lifted a Frong.",Guid.Empty);ReleaseSettlementGoal(f,false);CancelHallProvision(f.Id,"Interrupted when I was picked up.");f.ActiveTreeId=null;f.WorkProgress=0;f.Held=true;f.PendingRequest=null;f.Revision++;f.Route.Clear();f.Velocity=Vector2.Zero;f.Action="wait";SaveRevision++;return true; }
        var prop=Props.Find(p=>p.Id==id && p.Kind=="rock"); if(prop==null)return false;_resolvedStoneDrops.Remove(id);prop.Held=true;return true;
    }
    public Vector2 ReleasePickup(Guid id,Vector2 desired)
    {
        var f=Creatures.Find(c=>c.Id==id);
        if(f!=null) { f.Held=false;var target=CanWalk(desired)?desired:f.Position;f.Position=f.PreviousPosition=f.Target=target;f.Revision++;f.NextDecision=Time+.7;return target; }
        var prop=Props.Find(p=>p.Id==id);
        if(prop==null) return desired;
        var location=PlotTerrain.At(desired).Center;if(CanWalk(location)&&!SiteOverlaps(new HashSet<Plot>{PlotTerrain.At(location)}))prop.Position=location;prop.Held=false;PublishEvent("dropped_item",prop.Position,prop.Id,.2f,"The observer dropped a stone.",Guid.Empty);return prop.Position;
    }
    public ChunkCoordinate? Expand(bool east)
    {
        if (Chunks.Count >= 64) return null;
        var candidates = Chunks.Select(c => east ? new ChunkCoordinate(c.X + 1, c.Y) : new(c.X, c.Y + 1)).Where(c => !Chunks.Contains(c)).OrderBy(c => east ? c.X : c.Y).ThenBy(c => east ? c.Y : c.X);
        var added = candidates.First(); Chunks.Add(added); Terrain.GenerateChunk(added,Chunks);
        // Fill only former void at joining coastlines so new land connects without replacing existing plots.
        foreach(var neighbor in new[]{new ChunkCoordinate(added.X-1,added.Y),new(added.X+1,added.Y),new(added.X,added.Y-1),new(added.X,added.Y+1)})
            if(Chunks.Contains(neighbor))Terrain.GenerateChunk(neighbor,Chunks);
        GenerateProps(added);return added;
    }
    public static int ChunkSeed(int seed, int x, int y) => unchecked(seed * 73856093 ^ x * 19349663 ^ y * 83492791);
    public bool PlaceFood(Vector2 position, string kind = "apple")
    {
        if (!CanWalk(position) || !FoodTypes.Contains(kind) || Foods.Count(f => f.Portions > 0) >= 200) return false;
        Foods.Add(new Food(Foods.Count, position,kind)); return true;
    }
    public DecisionContext Capture(Frong creature)
    {
        var food = Foods.Where(f => f.Portions > 0 && CanSee(creature,f.Position)).OrderBy(f => Vector2.DistanceSquared(f.Position, creature.Position)).FirstOrDefault();
        var destinations=new List<Vector2>();
        for (int i = 0; i < 12; i++)
        {
            var proposal = creature.Position + new Vector2(_random.Next(-130, 131), _random.Next(-110, 111));
            if (CanWalk(proposal))destinations.Add(proposal);
        }
        if(food!=null)destinations.Add(food.Position);
        Vector2 target=ChooseExploration(creature,destinations);
        var nearby = Creatures.Where(f => f.Id != creature.Id && !f.IsDead && !f.Held && f.DeathResponse==null && (f.ConversationPartnerId==null || f.ConversationPartnerId==creature.Id) && CanSee(creature,f.Position)).OrderByDescending(f=>SocialUtility(creature,f)).FirstOrDefault();
        if(nearby!=null)creature.Motivations.Add(new("seek company",SocialUtility(creature,nearby),"Affinity, curiosity, fear, familiarity and travel effort.",nearby.Id));
        if(creature.ConversationPartnerId is {} partnerId) nearby=Creatures.Find(f=>f.Id==partnerId && !f.IsDead);
        var session=Conversations.Find(c=>c.Contains(creature.Id));
        if(session!=null)nearby=session.Participants.Where(id=>id!=creature.Id&&!session.Joining.Contains(id)).Select(id=>Creatures.Find(f=>f.Id==id)).OfType<Frong>().OrderByDescending(f=>f.Id==session.LastSpeakerId).FirstOrDefault();
        var nearbyGroup=TryNearbyConversation(creature);var listening=ConversationFor(creature.Id)?.Listeners.Contains(creature.Id)==true;
        var heardLines=session==null?Array.Empty<ConversationLine>():session.Lines.Skip(session.HeardFrom.GetValueOrDefault(creature.Id,0)).Where(l=>l.WasHeardBy(creature.Id)).ToArray();
        bool ActivePeer(ConversationLine l)=>l.SpeakerId!=creature.Id&&session!=null&&session.Participants.Contains(l.SpeakerId)&&!session.Joining.Contains(l.SpeakerId)&&(l.RecipientId==null||l.RecipientId==creature.Id);
        var sinceOwn=heardLines.Skip(Array.FindLastIndex(heardLines,l=>l.SpeakerId==creature.Id)+1);
        var latestOther=sinceOwn.LastOrDefault(ActivePeer)??heardLines.LastOrDefault(ActivePeer);
        if(session!=null&&latestOther!=null&&session.Participants.Contains(latestOther.SpeakerId)&&!session.Joining.Contains(latestOther.SpeakerId))nearby=Creatures.Find(f=>f.Id==latestOther.SpeakerId&&!f.IsDead)??nearby;
        var turnState=BuildConversationTurnState(creature,nearby,session,latestOther);
        string dossier=SocialDossier(creature,nearby,session!=null?latestOther?.Text??"":nearby?.Name??"",session!=null,turnState);
        var socialIntent=BuildSocialIntent(creature,nearby,session,latestOther);
        var concern=creature.Perceptions.LastOrDefault(p=>p.Direct&&p.Severity>=.5f&&Time-p.Time<90);
        var recent=nearby==null?creature.Memories.LastOrDefault():creature.Memories.LastOrDefault(m=>m.OtherId==nearby.Id);
        return new(creature.Id, Guid.NewGuid(), creature.Revision, creature.Hunger, creature.Energy, creature.Position, food?.Position, target,
            nearby == null ? null : new PerceivedFrong(nearby.Id, nearby.Name, nearby.Species), Time >= creature.NextSocialTime, recent==null?null:FrongKnowledge.MemoryText(recent), creature.ModelProfile, creature.Name, creature.Species,
            session?.Phase=="talk", session==null?null:string.Join(" | ",heardLines.TakeLast(6).Select(l=>(Creatures.Find(f=>f.Id==l.SpeakerId)?.Name??"Someone")+": "+l.Text)), WorkAvailable(creature), IsNight,AwarenessSummary(creature,session?.Phase=="talk"),$"Greed {creature.Personality.Greed:0.0}; sociability {creature.Personality.Sociability:0.0}; curiosity {creature.Personality.Curiosity:0.0}; empathy {creature.Personality.Empathy:0.0}; trust {creature.Personality.Trust:0.0}; mood {creature.Mood:0}; fear {creature.Fear:0}; sadness {creature.Sadness:0}",GetEconomyOptions(creature).Take(6).ToArray(),EconomySummary(creature),nearbyGroup?.Id,ConversationFor(creature.Id)?.Id,session?.Participants.Where(id=>!session.Joining.Contains(id)).Select(id=>Creatures.First(f=>f.Id==id)).Select(f=>new PerceivedFrong(f.Id,f.Name,f.Species)).ToArray(),listening,concern,dossier,string.Join(" | ",session==null?creature.RecentOwnSpeech.TakeLast(3):heardLines.Where(l=>l.SpeakerId==creature.Id).TakeLast(3).Select(l=>l.Text)),SocialNovelty(creature,nearby?.Id),creature.RetrievedMemories.ToArray(),nearby!=null&&(Settings.Minds.Planning=="important"&&concern!=null||Settings.Minds.Planning=="social"&&(concern!=null||latestOther!=null&&PersonalNoteKind(latestOther.Text)=="feelings"&&heardLines.Count(l=>PersonalNoteKind(l.Text)=="feelings")<=1||session!=null&&session.Lines.Count<=1)), $"{creature.Id}:{session?.Id}:{nearby?.Id}:{concern?.Id}:{(latestOther!=null&&PersonalNoteKind(latestOther.Text)=="feelings"?"feeling":"exchange")}",CanLeaveConversation:MayLeaveConversation(creature,nearby,session,latestOther),ConversationRevision:session?.TurnRevision??0,SocialIntent:socialIntent,SettlementOffers:session==null?WithAutonomousWorkOffer(creature,GetSettlementOffers(creature)):null,FriendToVisit:session==null?ChooseFriendVisit(creature):null,CanGatherFood:food?.Portions>=2,ActionOutcome:PlanOutcomeFor(creature.Id,nearby?.Id),TurnState:turnState,SpeechPacket:TypedSpeechPacket.Project(creature.Id,heardLines,latestOther,turnState,id=>Creatures.Find(f=>f.Id==id)?.Name,journal:SpeechWitnessEvidenceEnabled&&session?.Phase=="talk"?creature.EventJournal:null));
    }
    public sealed record CognitionDiagnostic(Guid ActorId,Guid RequestId,string Profile,string Outcome,DecisionTiming? Timing);
    private readonly Queue<CognitionDiagnostic> _cognitionDiagnostics=new();
    public IReadOnlyList<CognitionDiagnostic> CognitionDiagnostics=>_cognitionDiagnostics.ToArray();
    private void TraceCognition(DecisionResult response,string outcome)
    {
        _cognitionDiagnostics.Enqueue(new(response.Context.CreatureId,response.Context.RequestId,response.Context.ModelProfile,outcome,response.Timing));
        while(_cognitionDiagnostics.Count>256)_cognitionDiagnostics.Dequeue();
    }
    public bool Apply(DecisionResult response)
    {
        var f = Creatures.Find(c => c.Id == response.Context.CreatureId);
        if (f == null || f.IsDead || f.Held || f.PendingRequest != response.Context.RequestId) {TraceCognition(response,"stale_actor_or_request");return false;}
        f.PendingRequest = null;f.CognitionStage="idle";
        var reserved=ConversationFor(f.Id,false);
        bool wrongReservation=reserved?.ReservedRequestId is {} request&&request!=response.Context.RequestId;
        if(reserved is {} reservation&&reservation.ReservedRequestId==response.Context.RequestId){reservation.ReservedRequestId=null;reservation.RequestStage="selecting";}
        if (f.Revision != response.Context.Revision) {TraceCognition(response,"stale_actor_revision");return false;}
        if(response.Context.ConversationMode)
        {
            var turn=ConversationFor(f.Id,false);
            if(wrongReservation||turn==null||turn.Id!=response.Context.ConversationSessionId||turn.TurnRevision!=response.Context.ConversationRevision||!ConversationReadySpeaker(f.Id))
            {TraceCognition(response,"stale_conversation_turn");return false;}
        }
        TraceCognition(response,response.Error??"received");
        if(response.Context.SummaryMode)return ApplyConversationReflection(f,response);
        if(response.Context.MeditationMode)return ApplyMeditation(f,response);
        if (response.Error != null) { f.LastIntent = "Cognition request failed: " + (response.ErrorDetail??response.Error) + ". Retrying later."; f.NextDecision = Time + 2;var session=Conversations.Find(c=>c.Contains(f.Id));if(session!=null)ConversationFailure(session,response.Error); return false; }
        var d = response.Decision;
        if(response.Context.ConversationMode)
        {
            if(d.Action=="leave")
            {
                if(!response.Context.CanLeaveConversation){RejectedActions++;ConversationFailure(reserved!,"InvalidResponse");return false;}
                return LeaveConversation(f.Id);
            }
            return ApplyConversationSpeech(f,d);
        }
        if(d.Action=="leave"){bool left=LeaveConversation(f.Id);if(!left)RejectedActions++;return left;}
        if(d.Action is "join" or "listen")
        {bool joined=response.Context.NearbyConversationId is {} group&&JoinConversation(f.Id,group,d.Action=="listen");f.NextDecision=Time+Math.Max(Settings.DecisionIntervalSeconds,Settings.Minds.RoutineInterval);if(!joined)RejectedActions++;return joined;}
        if(d.Action is "inspect" or "avoid"&&response.Context.Concern is {} concern&&f.Perceptions.Any(p=>p.Id==concern.Id))
        {
            var at=new Vector2(concern.X,concern.Y);var away=f.Position-at;if(away.LengthSquared()<1)away=Vector2.UnitX;
            var target=d.Action=="avoid"?FindLand(f.Position+Vector2.Normalize(away)*90):FindLand(at);
            f.Target=target;f.Route.Clear();f.Route.AddRange(Navigation.Route(this,f.Position,target));f.Action="explore";f.LastIntent=d.Action=="inspect"?"Going to examine what I noticed.":"Moving away from a worrying place.";f.Revision++;f.NextDecision=Time+5;return true;
        }
        if(d.Action.StartsWith("settle",StringComparison.Ordinal)&&int.TryParse(d.Action[6..],out int settlementChoice)&&response.Context.SettlementOffers is {} offers&&settlementChoice>=0&&settlementChoice<offers.Count)
        {
            bool applied=AcceptSettlementOffer(f,offers[settlementChoice]);if(!applied){RejectedActions++;f.NextDecision=Time+1;}return applied;
        }
        if(d.Action.StartsWith("item")&&int.TryParse(d.Action[4..],out int choice)&&response.Context.Economy is {} options&&choice>=0&&choice<options.Count)
        {
            bool applied=ApplyEconomyOption(f.Id,options[choice]);if(applied)ObservePracticalOfferDecision(options[choice]);f.NextDecision=Time+Math.Max(Settings.DecisionIntervalSeconds,Settings.Minds.RoutineInterval);if(!applied)RejectedActions++;return applied;
        }
        if(f.ConversationPartnerId!=null)
            return ApplyConversationSpeech(f,d);
        if(d.Action=="seek_friend")
        {bool started=response.Context.FriendToVisit is {} offer&&RequestFriendVisit(f.Id,offer.Id);if(!started)RejectedActions++;return started;}
        if(d.Action=="work")
        {
            if(!TryStartWork(f)){RejectedActions++;f.NextDecision=Time+1;return false;}
            f.LastIntent=d.Intent;f.Revision++;return true;
        }
        bool valid = d.Action is "wait" or "sleep" || (d.Action is "explore" or "eat" && CanWalk(d.Target));
        if (d.Action == "sleep") valid = f.Energy < 95;
        if (d.Action == "eat") valid &= Foods.Any(food => food.Portions > 0 && Vector2.Distance(food.Position, d.Target) < 2);
        Frong? recipient = null;
        if (d.Action == "speak")
        {
            recipient = Creatures.Find(c => c.Id == d.RecipientId && c.Id != f.Id);
            valid = recipient != null && !recipient.IsDead && !recipient.Held && recipient.DeathResponse==null && !HasCommittedPhysicalGoal(f.Id) && !HasCommittedPhysicalGoal(recipient.Id) && (!_friendVisits.TryGetValue(recipient.Id,out var visit)||visit.FriendId==f.Id) && recipient.ConversationPartnerId==null && CanSee(f,recipient.Position) && Time >= f.NextSocialTime && d.Message is { Length: > 0 and <= SpeechLimits.GameplayCharacters };
        }
        if (!valid) { RejectedActions++; f.NextDecision = Time + 1; return false; }
        f.Route.Clear();
        if(d.Action is "eat" or "explore")
        {
            var route=Navigation.Route(this,f.Position,d.Target);
            if(route.Count==0) { RejectedActions++;f.NextDecision=Time+1;return false; }
            f.Route.AddRange(route);
        }
        f.Action = d.Action; f.Target = d.Target; f.LastIntent = d.Intent; f.Revision++;
        f.NextDecision = Time + Math.Max(Settings.DecisionIntervalSeconds,Settings.Minds.RoutineInterval);
        if (recipient != null)
        {
            if(!AdmitOrQueueConversation(f,recipient,d.Message!)){RejectedActions++;return false;}
        }
        return true;
    }
    private void Remember(Frong self, Frong other, string text)
    {
        self.Memories.Add(new(Time, other.Id, text));
        if (self.Memories.Count > 32) self.Memories.RemoveAt(0);
        self.Relationships[other.Id] = Math.Clamp(self.Relationships.GetValueOrDefault(other.Id, 50) + 1, 0, 100);
    }
    public int QueueDecisions(CognitionScheduler scheduler)
    {
        scheduler.CancelObsolete(Creatures.Where(f=>!f.IsDead&&!f.Held&&f.PendingRequest.HasValue).Select(f=>f.PendingRequest!.Value).ToHashSet());
        var trace=HallOpportunityDiagnostics;
        int count = 0;
        foreach (var f in Creatures.OrderByDescending(f=>f.Hunger>80||f.Energy<20?3:ConversationReadySpeaker(f.Id)?2:1).ThenBy(f=>f.NextDecision))
        {
            if(f.IsDead){trace?.ObserveQueue(Time,f,"actor","skipped","dead");continue;}
            if(f.Held){trace?.ObserveQueue(Time,f,"actor","skipped","held");continue;}
            if(f.DeathResponse!=null){trace?.ObserveQueue(Time,f,"actor","skipped","death_response");continue;}
            if(_reflections.TryGetValue(f.Id,out var reflection)&&Time-reflection.Created>60)_reflections.Remove(f.Id);
            if(!HasCommittedPhysicalGoal(f.Id)&&!_friendVisits.ContainsKey(f.Id)&&f.PendingRequest==null&&_reflections.TryGetValue(f.Id,out reflection)&&f.Hunger<75&&f.Energy>25&&f.Bleeding<=0&&ConversationFor(f.Id)==null)
            {
                var review=CaptureConversationReflection(f,reflection);bool admitted=scheduler.TryEnqueue(review);
                if(admitted){f.PendingRequest=review.RequestId;f.CognitionStage="queued";count++;}
                trace?.ObserveQueue(Time,f,"summary",admitted?"queued":"not_admitted",context:review);continue;
            }
            if((HasActivePlan(f.Id)||HasActiveHallProvision(f.Id))&&f.Hunger<85&&f.Energy>20&&f.Bleeding<=0)
            {trace?.ObserveQueue(Time,f,"personal_task","skipped","protected_personal_task");continue;}
            // Pause before capturing a survival decision, not on the following tick:
            // Finish changes the actor revision and would otherwise stale that request.
            if(f.PendingRequest==null&&HasActivePlan(f.Id)&&f.Action=="plan")
            {
                var promise=_plans[f.Id];UpdatePlan(f,promise with{Status="paused",Note=promise.Given==1?"I already delivered the promised portion. Follow-up paused for personal care.":"Promise paused for personal care."});Finish(f);f.NextDecision=Time;
            }
            if(!HasCommittedPhysicalGoal(f.Id)&&!_friendVisits.ContainsKey(f.Id)&&f.PendingRequest==null&&ShouldMeditate(f))
            {
                var review=CaptureMeditation(f);bool admitted=scheduler.TryEnqueue(review);
                if(admitted){f.PendingRequest=review.RequestId;f.Action="meditate";f.NextMeditation=Time+Settings.Minds.MeditationInterval;f.Route.Clear();f.Velocity=Vector2.Zero;f.FaceTarget=null;f.LastIntent="Sitting down to review my needs, memories and relationships. This reserves two inference permits.";count++;}
                trace?.ObserveQueue(Time,f,"meditation",admitted?"queued":"not_admitted",context:review);continue;
            }
            var conversation=Conversations.Find(c=>c.Contains(f.Id));
            if(conversation!=null)
            {
                if(!ConversationReadySpeaker(f.Id)||f.PendingRequest!=null)
                {trace?.ObserveQueue(Time,f,"conversation","skipped","conversation_not_ready_or_pending");continue;}
                var turn=Capture(f);bool admitted=scheduler.TryEnqueue(turn);
                if(admitted){f.PendingRequest=turn.RequestId;conversation.ReservedRequestId=turn.RequestId;conversation.RequestStage="queued";f.CognitionStage="queued";count++;}
                trace?.ObserveQueue(Time,f,"conversation",admitted?"queued":"not_admitted",context:turn);continue;
            }
            if(IsWorkingAction(f.Action)||_friendVisits.ContainsKey(f.Id))
            {trace?.ObserveQueue(Time,f,"physical_task","skipped","working_or_friend_visit");continue;}
            // Preserve the original short-circuit order. These are the actual
            // first observed skips, not a second eligibility calculation.
            if(f.Held){trace?.ObserveQueue(Time,f,"ordinary","skipped","held");continue;}
            if(f.PendingRequest!=null){trace?.ObserveQueue(Time,f,"ordinary","skipped","pending");continue;}
            if(f.NextDecision>Time){trace?.ObserveQueue(Time,f,"ordinary","skipped","not_due");continue;}
            if(f.Action=="sleep"){trace?.ObserveQueue(Time,f,"ordinary","skipped","sleeping");continue;}
            if(f.Action=="eat"&&f.Hunger>5){trace?.ObserveQueue(Time,f,"ordinary","skipped","eating");continue;}
            if(f.Action=="explore"&&f.Route.Count>0&&f.Hunger<65){trace?.ObserveQueue(Time,f,"ordinary","skipped","exploring");continue;}
            var context = Capture(f);bool queued=scheduler.TryEnqueue(context);
            if(!queued){trace?.ObserveQueue(Time,f,"ordinary","not_admitted",context:context);continue;}
            f.PendingRequest = context.RequestId;
            f.NextDecision = Time + Math.Max(Settings.DecisionIntervalSeconds,Settings.Minds.RoutineInterval); count++;
            trace?.ObserveQueue(Time,f,"ordinary","queued",context:context);
        }
        return count;
    }
    public void RefreshConversationRequestStages(CognitionScheduler scheduler)
    {
        foreach(var f in Creatures)f.CognitionStage=f.PendingRequest is {} id?scheduler.RequestStage(id):"idle";
        foreach(var session in Conversations)
        {
            var actor=Creatures.Find(f=>f.Id==session.NextSpeakerId);
            if(actor is {} responder&&responder.PendingRequest is {} id&&session.ReservedRequestId==id)session.RequestStage=responder.CognitionStage;
            else {session.RequestStage="selecting";session.ReservedRequestId=null;}
        }
    }
    public void Step(float dt)=>Step(dt,true);
    public void Step(float dt,bool advancePresentation)
    {
        if (!float.IsFinite(dt) || dt <= 0 || dt > 1) throw new ArgumentOutOfRangeException(nameof(dt));
        if(advancePresentation)AdvanceConversationPresentation(dt);
        Time += dt;
        StepEconomy(dt);
        StepLifecycle(dt);
        StepAwareness(dt);
        foreach(var f in Creatures)f.PreviousPosition=f.Position;
        StepConversations(dt);
        foreach(var f in Creatures.Where(f=>_settlementGoals.ContainsKey(f.Id)&&(f.IsDead||f.Held||f.Action!="settle"||f.DeathResponse!=null||f.ConversationPartnerId!=null)).ToArray())ReleaseSettlementGoal(f,false);
        foreach (var f in Creatures)
        {
            CheckAutonomousWorkInterruption(f);
            if(f.IsDead)continue;
            if(f.Bleeding>0)
            {
                f.Health=Math.Max(0,f.Health-f.Bleeding*dt);
                if(Time>=f.NextBloodMark){BloodMarks.Add(new(f.Position,"stabbed",Time));f.NextBloodMark=Time+2;if(BloodMarks.Count>256)BloodMarks.RemoveAt(0);}
                if(f.Health<=0){Kill(f,"stabbed");continue;}
            }
            if(f.Held) continue;
            f.Hunger = Math.Clamp(f.Hunger + dt * .32f, 0, 100);
            f.Energy = Math.Clamp(f.Energy + dt * (f.Action == "sleep" ? 3 : -.14f), 0, 100);
            if(f.Action=="meditate"&&(f.Hunger>75||f.Energy<25)){f.PendingRequest=null;f.Revision++;f.Action="wait";f.NextDecision=Time;f.LastIntent="I need to care for myself before reflecting further.";}
            if (f.Action == "sleep" && f.Energy >= 95) Finish(f);
            if (f.Action == "speak" && Time >= f.ActionUntil) Finish(f);
            if(f.ConversationPartnerId!=null)continue;
            if(StepDeathResponse(f,dt))continue;
            if(StepHallProvision(f,dt))continue;
            if(StepPersonalPlan(f,dt))continue;
            if(StepFriendVisit(f,dt))continue;
            if(StepSettlement(f,dt))continue;
            if(StepAutonomousWork(f,dt)||StepWork(f,dt))continue;
            if(f.Action=="wait" && f.PendingRequest==null && IsNight && f.HomeId!=null && f.Energy<85){StartHomeRest(f);continue;}
            if (f.Action is not ("explore" or "eat")) continue;
            float distance = Vector2.Distance(f.Position, f.Target);
            if (distance > 5)
            {
                if(f.Route.Count==0) f.Route.AddRange(Navigation.Route(this,f.Position,f.Target));
                if(f.Route.Count==0) { Finish(f);continue; }
                var waypoint=f.Route[0];float leg=Vector2.Distance(f.Position,waypoint);
                if(leg<2) {f.Route.RemoveAt(0);continue;}
                AdvanceMotion(f,waypoint,dt);
            }
            else if (f.Action == "eat")
            {
                var food = Foods.Find(food => food.Portions > 0 && Vector2.Distance(food.Position, f.Position) < 12);
                if (food != null)
                {
                    float consumed = Math.Min(food.Portions, dt * .4f);
                    food.Portions -= consumed; FoodConsumedForDiagnostics+=consumed; f.Hunger = Math.Max(0, f.Hunger - consumed * FoodNutrition(food.Kind));
                }
                if (food == null || food.Portions <= 0 || f.Hunger <= 5) Finish(f);
            }
            else Finish(f);
        }
    }
    private void Finish(Frong f) { f.Action = "wait";f.Route.Clear();f.Velocity=Vector2.Zero; f.Revision++; f.NextDecision = Time + .5; }
}
internal sealed class DeterministicRandom(ulong state)
{
    public ulong State { get; set; } = state;
    public int Next(int min,int max) { State = unchecked(State * 6364136223846793005UL + 1442695040888963407UL); return min + (int)((State >> 32) % (uint)(max-min)); }
}
