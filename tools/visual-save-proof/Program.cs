using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.PropWorld;
using Fronglet.Props.Catalogue;
using Fronglet.Simulation;

// All input is synthetic or committed public art. No personal worlds, settings, workloads or network.
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);passed++;Console.WriteLine("PASS "+name);}
void Reject(Action f,string name){try{f();}catch(InvalidDataException){Check(true,name);return;}throw new Exception("accepted invalid: "+name);}
string json<T>(T a)=>JsonSerializer.Serialize(a);
var path=Directory.CreateTempSubdirectory("fronglet-visual-proof-").FullName;
try
{
    var readCount=0;
    var off=FrozenVisualCheckpoints.Open(p=>{readCount++;return File.ReadAllText(p);},false);
    var codec=FrozenVisualCheckpoints.Open(File.ReadAllText,true);
    var constructor=typeof(WorldLibrary).GetConstructor([typeof(string),typeof(IVisualCheckpointCodec)]);
    bool integrated=constructor!=null;
    if(args.Contains("--require-wiring")&&!integrated)throw new InvalidOperationException("WorldLibrary adapter integration is missing.");
    Console.WriteLine("lifecycle_path="+(integrated?"integrated-library":"explicit-codec-plus-real-library"));
    var lib=integrated?(WorldLibrary)constructor!.Invoke([path,codec]):new WorldLibrary(path);
    var session=lib.Create("Synthetic visual identity",new(){Seed=4317,InitialPopulation=2},ModelConfigurationStore.Read("config"));
    string id=session.Entry.Id, db=Path.Combine(path,id,"world.sqlite");
    var world=session.World;
    WorldSave Current()=>SqliteWorldStore.Load(db);
    WorldSave Commit(WorldSave live)
    {
        if(!integrated)live=VisualCheckpoints.Prepare(codec,id,live,Current());
        lib.Save(id,session.Entry.Name,live,session.Profiles);
        var stored=Current();VisualCheckpoints.Verify(codec,id,stored);return stored;
    }
    var empty=WorldSnapshots.Capture(world);
    Check(VisualCheckpoints.Prepare(off,id,empty,null).Visuals==null&&readCount==0,"default off, no asset reads or materialization");
    var v2=empty with {Version=2,Props=null,Gameplay=null,Economy=null,Lifecycle=null,Settlements=null,Awareness=null,HallProvisions=null};
    var migrated=WorldSnapshots.Capture(WorldSnapshots.Restore(v2));
    var m1=VisualCheckpoints.Prepare(codec,id,migrated,null);
    var m2=VisualCheckpoints.Prepare(codec,id,migrated,null);
    Check(m1.Visuals==m2.Visuals && json(m1 with{Visuals=null})==json(migrated),"legacy v2 recapture freezes deterministically without changing any v3 gameplay/RNG fields");
    var ordered=migrated with{Props=migrated.Props!.AsEnumerable().Reverse().ToList()};
    Check(VisualCheckpoints.Prepare(codec,id,ordered,null).Visuals==m1.Visuals,"enumeration order does not reroll recipes or fingerprint");
    var building=world.Terrain.Plots.Select(p=>p.Center).First(pos=>world.CanPlaceBuilding("house",pos));
    var room=world.PlaceBuilding("house",building)??throw new Exception("house fixture failed");
    Check(!world.TrySetRoomAccent(room.Id,"capacity+4")&&!world.TrySetRoomAccent(Guid.NewGuid(),"ochre")&&world.TrySetRoomAccent(room.Id,"ochre"),"only allowlisted existing room cosmetic accepts");
    world.Step(.05f);var a=Commit(WorldSnapshots.Capture(world));
    var aWorld=lib.Load(id).World;
    Check(aWorld.RestoredVisualCheckpoint==a.Visuals && aWorld.RoomAccent(room.Id)=="ochre","SQLite normal load retains frozen manifest and selected accent");
    var prop=a.Props!.First();var identity=new SourceIdentity(id,"prop",prop.Id.ToString("N"));
    var removed=a.Props!.Skip(1).First();
    Kit? Kit(WorldSave s,SourceIdentity key,string kind,string stage)
    {var k=FrozenVisualCheckpoints.ReadBindings(s.Visuals,id);k.TryKit(key,kind,stage,out var kit);return kit;}
    var before=Kit(a,identity,prop.Kind,"prop")??throw new Exception("missing returned kit");
    var move=world.FindLand(new Vector2(prop.X+27,prop.Y+21));
    var moved=WorldSnapshots.Capture(aWorld) with{Props=a.Props!.Where(p=>p.Id!=removed.Id).Select(p=>p.Id==prop.Id?p with{X=move.X,Y=move.Y}:p).ToList()};
    var bWorld=WorldSnapshots.Restore(moved);bWorld.Step(.05f);
    var b=Commit(WorldSnapshots.Capture(bWorld));
    var dest=b.Props!.Single(p=>p.Id==prop.Id);
    Check(dest.X==move.X&&dest.Y==move.Y&&Codec.Key(Kit(b,identity,prop.Kind,"prop")!)==Codec.Key(before),"move: exact destination and exact frozen kit");
    Check(Kit(b,new(id,"prop",removed.Id.ToString("N")),removed.Kind,"prop")==null,"removed prop is pruned from the saved identity set");
    Check(b.Visuals!.Fingerprint!=a.Visuals!.Fingerprint,"authoritative placement/removal changes checkpoint fingerprint");
    Check(bWorld.Expand(true)!=null,"normal gameplay expansion added a real chunk");bWorld.Step(.05f);
    var c=Commit(WorldSnapshots.Capture(bWorld));
    Check(c.Plots!.Count>b.Plots!.Count&&c.Props!.Count>b.Props!.Count&&Codec.Key(Kit(c,identity,prop.Kind,"prop")!)==Codec.Key(before),"expansion preserves existing kits and freezes new prop identities");
    var backups=lib.ListBackups(id);Check(backups.Count==3,"exactly three real previous SQLite saves retained");
    var target=backups.Single(x=>x.SimulationTime==a.Time);
    bWorld.Step(.05f);Check(bWorld.TrySetRoomAccent(room.Id,"indigo"),"change cosmetic between saves");
    var unsaved=WorldSnapshots.Capture(bWorld);
    var returned=lib.RestoreBackup(id,target.BackupId,integrated?unsaved:VisualCheckpoints.Prepare(codec,id,unsaved,c),session.Profiles);
    var aa=Current();
    Check(aa.Visuals==a.Visuals&&returned.World.RoomAccent(room.Id)=="ochre"&&aa.Props!.Any(p=>p.Id==removed.Id),"rollback restores earlier recipe, position set, removed prop and accent");
    var forward=lib.ListBackups(id).Single(x=>x.SimulationTime==unsaved.Time);
    var pushed=lib.RestoreBackup(id,forward.BackupId);
    var d=Current();
    Check(d.Time==unsaved.Time&&d.RandomState==unsaved.RandomState&&pushed.World.RoomAccent(room.Id)=="indigo"&&d.Props!.All(p=>p.Id!=removed.Id),"unsaved roll-forward restores latest actual gameplay, accent and removals");
    var maintained=VisualCheckpoints.Prepare(off,id,WorldSnapshots.Capture(pushed.World),d);
    Check(maintained.Visuals==d.Visuals&&readCount==4,"existing manifested worlds remain stable with creation disabled");
    var v=d.Visuals!;void Verify(VisualCheckpoint x)=>VisualCheckpoints.Verify(codec,id,d with{Visuals=x});
    Reject(()=>Verify(v with{Version=44}),"reject unknown envelope version");
    Reject(()=>Verify(v with{PlainBytes=VisualCheckpoint.MaxPlain+1}),"reject oversized plain declaration before decompression");
    Reject(()=>Verify(v with{PlainBytes=v.PlainBytes-1}),"reject mismatched actual decompressed size");
    Reject(()=>Verify(v with{PackedSha256=new string('a',64)}),"reject damaged packed digest");
    Reject(()=>Verify(VisualCheckpoint.Pack(id,v.Fingerprint,"{}")),"reject malformed manifest structure");
    var text=v.Unpack(id);if(!ManifestCodec.TryRead(text,out var manifest,out var why)||manifest==null)throw new Exception(why);
    void WrongManifest(PresentationManifest bad,string label)=>Reject(()=>Verify(VisualCheckpoint.Pack(id,v.Fingerprint,ManifestCodec.Write(bad))),label);
    WrongManifest(manifest with{SchemaVersion=37},"reject incompatible inner schema");
    WrongManifest(manifest with{LibraryRevision="different"},"reject incompatible catalogue revision, never silently regenerate");
    WrongManifest(manifest with{Entries=manifest.Entries.RemoveAt(0)},"reject incomplete identity set");
    var damaged=manifest.Recipes[0] with{FrozenJson="{}"};
    WrongManifest(manifest with{Recipes=manifest.Recipes.SetItem(0,damaged)},"reject corrupted recipe even when compressed digest is recomputed");
    Reject(()=>VisualCheckpoints.Verify(null,id,d),"missing semantic codec cannot discard an existing manifest");
    Reject(()=>VisualCheckpoints.Verify(codec,Guid.NewGuid().ToString("N"),d),"reject foreign world");
    Reject(()=>VisualCheckpoints.Verify(codec,id,d with{Props=d.Props!.Select(p=>p.Id==prop.Id?p with{X=p.X+1}:p).ToList()}),"reject stale checkpoint paired with moved gameplay");
    Reject(()=>WorldSnapshots.Restore(d with{RoomStyles=[new(room.Id,"change-beds")]}),"unsupported cosmetic cannot alter geometry/resource state");
    if(integrated)
    {
        var same=lib.ListBackups(id).Select(i=>i.BackupId).ToArray();
        Reject(()=>lib.Save(id,session.Entry.Name,d with{Visuals=v with{Version=44}},session.Profiles),"invalid normal save fails before replacing world or rotating backups");
        Check(aa.SaveId==Current().SaveId&&Current().Visuals==d.Visuals&&same.SequenceEqual(lib.ListBackups(id).Select(i=>i.BackupId)),"failed save preserved current and all three backups");
        var badId=same[0];var badFile=Path.Combine(path,id,"backups",badId+".sqlite");
        var valid=SqliteWorldStore.Load(badFile);
        var invalid=valid with{Visuals=VisualCheckpoint.Pack(id,valid.Visuals!.Fingerprint,"{}")};
        SqliteWorldStore.Save(badFile,invalid);
        Reject(()=>lib.RestoreBackup(id,badId),"malformed selected backup rejected before current-world swap");
        Check(Current().Visuals==d.Visuals&&same.SequenceEqual(lib.ListBackups(id).Select(i=>i.BackupId)),"failed restore preserved current and rotation");
    }
    var hall=WorldSnapshots.Capture(SettlementFixture.CreateLivingHall());
    var completed=hall.Gameplay!.Buildings.Single(x=>x.Kind=="town_hall");
    var intended=hall.Settlements!.Sites.Single(s=>s.Id==completed.Id);
    WorldSave Site(int timber,float work)=>hall with{Gameplay=hall.Gameplay with{Buildings=hall.Gameplay.Buildings.Where(x=>x.Id!=completed.Id).ToList()},Settlements=hall.Settlements with{Sites=hall.Settlements.Sites.Select(x=>x.Id==completed.Id?intended with{Status="active",Delivered=timber,Work=work}:x).ToList()}};
    var posts=VisualCheckpoints.Prepare(codec,id,Site(0,0),null);
    var frame=VisualCheckpoints.Prepare(codec,id,Site(1,0),posts);
    var planks=VisualCheckpoints.Prepare(codec,id,Site(intended.Required,1),frame);
    var done=VisualCheckpoints.Prepare(codec,id,hall,planks);
    var hkey=new SourceIdentity(id,"building",completed.Id.ToString("N"));
    Check(Kit(posts,hkey,"town_hall","site")!.Selection.State.Phase=="posts"&&Kit(frame,hkey,"town_hall","site")!.Selection.State.Phase=="frame"&&Kit(planks,hkey,"town_hall","site")!.Selection.State.Phase=="planks"&&Kit(done,hkey,"town_hall","room")!=null,"same site identity follows posts/frame/planks/completed room");
    NextWorldChecks.Run(path);
    Console.WriteLine($"PASS count={passed} packed_bytes={Convert.FromBase64String(d.Visuals!.PackedBase64).Length} plain_bytes={d.Visuals.PlainBytes} model_calls=0");
}
finally {if(Directory.Exists(path))Directory.Delete(path,true);}
