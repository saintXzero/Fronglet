using Fronglet.Persistence;
using Fronglet.PropWorld;
using Fronglet.Simulation;
using Fronglet.Inference;
using System.Text.Json;

internal static class NextWorldChecks
{
    internal static void Run(string root)
    {
        int n=0;
        void Is(bool yes,string message){if(!yes)throw new Exception(message);Console.WriteLine("WORLD-REG "+message);n++;}
        void Refuses(Action f,string name){try{f();}catch(InvalidDataException){Is(true,name);return;}throw new Exception("accepted "+name);}
        var old=FrozenVisualCheckpoints.Open(File.ReadAllText,true,false);
        var codec=FrozenVisualCheckpoints.Open(File.ReadAllText,true,true);
        var off=FrozenVisualCheckpoints.Open(_=>throw new Exception("unexpected art read"),false,true);
        string sub=Path.Combine(root,"world-next");var l=new WorldLibrary(sub,codec);
        var a=l.Create("Shared recipe test",new(){Mode="mock",Seed=4317,InitialPopulation=6,StartWithEgg=false},ModelConfigurationStore.Read("config"));
        string id=a.Entry.Id, label=a.Entry.Name;var w=a.World;var db=Path.Combine(sub,id,"world.sqlite");
        WorldSave Now()=>SqliteWorldStore.Load(db);
        var plain=WorldSnapshots.Capture(w);
        var v1=VisualCheckpoints.Prepare(old,id,plain,null);
        Is(v1.Visuals!.Version==1&&VisualCheckpoints.Prepare(codec,id,plain,v1).Visuals==v1.Visuals,"old pilot stays byte-identical with v2 selected");
        Is(VisualCheckpoints.Prepare(off,id,plain,null).Visuals==null,"new opt-in without enabling checkpoint writes remains no-op");
        Is(Now().Visuals!.Version==2,"ordinary library creates version 2 descriptor only in explicit pilot");
        var room=w.PlaceBuilding("house",w.Terrain.Plots.Select(p=>p.Center).First(p=>w.CanPlaceBuilding("house",p)))!;
        Is(w.AssignHouse(room.Id,w.Creatures[0].Id)&&w.TrySetRoomAccent(room.Id,"indigo"),"one actual resident and registration accent");
        w.Step(.05f);l.Save(id,label,WorldSnapshots.Capture(w),a.Profiles);
        var initial=Now();
        WorldRecipeBindings Bind(WorldSave s)=>FrozenVisualCheckpoints.ReadBindings(s.Visuals,id).WorldNext??throw new InvalidDataException();
        var i=Bind(initial);
        Is(i.Actors.Select(x=>(x.Id,x.Species,x.Variant)).SequenceEqual(w.Creatures.OrderBy(c=>c.Id).Select(x=>(x.Id,x.Species,WorldRecipeBindings.Variant(x.Id)))),"all actual stable IDs/species select their frozen variants");
        Is(i.Rooms.Single(r=>r.Id==room.Id).Accent=="indigo"&&i.Chunks.Length==w.Chunks.Count,"room registrations and exact chunk membership");
        Is(i.Actors.Length==6&&WorldRecipeBindings.Variant(Guid.Parse("00000000-0000-0000-0000-000000000001"))==2,"canonical actor byte-order vector");
        var modernOff=FrozenVisualCheckpoints.Open(File.ReadAllText,false,false);
        Is(VisualCheckpoints.Prepare(modernOff,id,WorldSnapshots.Capture(w),initial).Visuals==initial.Visuals,"verified v2 stays byte-identical with feature off");
        var prop=initial.Props![0];var removed=initial.Props[1];var newPos=w.FindLand(new(prop.X+35,prop.Y+40));
        var moved=WorldSnapshots.Capture(w) with{Props=initial.Props.Where(x=>x!=removed).Select(x=>x==prop?x with{X=newPos.X,Y=newPos.Y}:x).ToList()};
        w=WorldSnapshots.Restore(moved);w.Step(.1f);l.Save(id,label,WorldSnapshots.Capture(w),a.Profiles);
        Is(Now().Visuals!.Fingerprint!=initial.Visuals!.Fingerprint&&Bind(Now()).Actors.SequenceEqual(i.Actors),"prop mutation rebinds source without rerolling actors");
        Is(w.Expand(true)!=null,"expand actual map");
        w.Step(.1f);l.Save(id,label,WorldSnapshots.Capture(w),a.Profiles);var expanded=Now();
        Is(Bind(expanded).Chunks.Except(i.Chunks).Any()&&!i.Chunks.Except(Bind(expanded).Chunks).Any(),"expanded chunk catalogue retains all old identities");
        var backups=l.ListBackups(id);Is(backups.Count==3,"real database maintains three backup slots");
        w.Step(.15f);w.TrySetRoomAccent(room.Id,"sage");var live=WorldSnapshots.Capture(w);
        _=l.RestoreBackup(id,backups.Single(x=>x.SimulationTime==initial.Time).BackupId,live,a.Profiles);
        Is(Now().Visuals==initial.Visuals&&Now().Props!.Any(p=>p.Id==removed.Id),"rollback recovers recipes, occupancy and earlier removed prop exactly");
        var forward=l.ListBackups(id).Single(x=>x.SimulationTime==live.Time);
        var rr=l.RestoreBackup(id,forward.BackupId);var y=Now();
        Is(rr.World.RoomAccent(room.Id)=="sage"&&rr.World.Chunks.Count==w.Chunks.Count&&Bind(y).Actors.SequenceEqual(i.Actors),"unsaved roll-forward restores latest actual registrations and seed");
        var t=JsonSerializer.Deserialize<WorldRecipeBindings.Transport>(y.Visuals!.Unpack(id))!;
        void Bad(WorldRecipeBindings v,string why)
        {
            var broken=y with{Visuals=VisualCheckpoint.Pack(id,y.Visuals.Fingerprint,JsonSerializer.Serialize(t with{Registrations=v}),2)};
            var before=l.ListBackups(id).Select(x=>x.BackupId).ToArray();
            Refuses(()=>l.Save(id,label,broken,a.Profiles),why);
            Is(Now().Visuals==y.Visuals&&before.SequenceEqual(l.ListBackups(id).Select(x=>x.BackupId)),"failed "+why+" preserves current and backups");
        }
        Bad(t.Registrations with{Rig="future rig"},"unknown mesh kit revision");Bad(t.Registrations with{Cover="meadow.woven.v77"},"unknown cover recipe revision");
        Bad(t.Registrations with{Actors=t.Registrations.Actors.Select((r,k)=>k==0?r with{Geometry=new string('0',64)}:r).ToArray()},"forged registered geometry digest");
        Bad(t.Registrations with{Actors=t.Registrations.Actors.Skip(1).ToArray()},"incomplete actor list");
        Bad(t.Registrations with{Chunks=t.Registrations.Chunks.Reverse().ToArray()},"noncanonical retained chunk order");
        Bad(t.Registrations with{Rooms=[t.Registrations.Rooms[0] with{Accent="indigo"}]},"different approved but unearned material");
        Refuses(()=>VisualCheckpoints.Verify(codec,id,y with{Creatures=y.Creatures.Select((c,k)=>k==0?c with{Id=Guid.NewGuid()}:c).ToList()}),"cannot attach old registration to a new creature");
        Console.WriteLine($"FRONGLET_WORLD_RECIPE_SQLITE_OK checks={n} versions=1,2 backup_slots=3");
    }
}
