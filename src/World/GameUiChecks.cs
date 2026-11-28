using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class FrongletApp
{
    private async Task CheckGameUiAsync()
    {
        StartWorld();_paused=true;SetTool("hand");CloseTools();
        var frong=_world.Creatures.First(f=>!f.IsDead);
        _camera.Position=PixelWorld.ToScreen(new(frong.Position.X,frong.Position.Y))+new Vector2(75,0);_camera.ResetSmoothing();await InteractionWait(.3);
        var target=GetViewport().GetCanvasTransform()*(PixelWorld.ToScreen(new(frong.Position.X,frong.Position.Y))-new Vector2(0,9));
        InteractionPointer(target,true);InteractionPointer(target,false);await InteractionWait(.04);
        InteractionAssert(_selected==frong.Id&&_inspector.Visible,"Frong inspector did not open");
        var empty=Enumerable.Range(0,20).Select(i=>new Vector2(800+i%5*55,240+i/5*45)).First(p=>_view.Hit(GetViewport().GetCanvasTransform().AffineInverse()*p)==null);
        InteractionPointer(empty,true);InteractionPointer(empty,false);await InteractionWait(.04);
        InteractionAssert(_selected==null&&!_inspector.Visible,"clicking outside a Frong did not deselect");
        Vector2 cameraBefore=_camera.Position;InteractionPointer(empty,true);InteractionPointer(empty+new Vector2(75,30),null,new(75,30),MouseButtonMask.Left);InteractionPointer(empty+new Vector2(75,30),false);await InteractionWait(.05);
        InteractionAssert(_camera.Position.DistanceTo(cameraBefore)>20&&!_picking&&!_groundDrag,"empty-ground drag did not pan and release cleanly");
        InteractionAssert(await SaveCurrentAsync(),"manual game save failed");double previousTime=_world.Time;
        _world.Step(.5f);InteractionAssert(await SaveCurrentAsync(),"second checkpoint save failed");
        var backup=_library.ListBackups(_entry!.Id).First();_world.Step(.5f);double liveTime=_world.Time;
        var liveSnapshot=WorldSnapshots.Capture(_world);var restored=await Task.Run(()=>_library.RestoreBackup(_entry.Id,backup.BackupId,liveSnapshot,_profiles));
        await OpenSessionAsync(restored);_paused=true;
        InteractionAssert(Math.Abs(_world.Time-previousTime)<.001,"app rollback loaded wrong checkpoint");
        var rollForward=_library.ListBackups(_entry!.Id).First();
        InteractionAssert(Math.Abs(rollForward.SimulationTime-liveTime)<.001,"app rollback failed to preserve unsaved current point");
        GD.Print("FRONGLET_GAME_UI_OK inspector=True deselect=True ground_pan=True save=True rollback=True rollforward=True");
        var preferences=PreferencesFor(_settings) with{Speed=2,DayLengthSeconds=720,VoiceLimit=3,VoiceVolume=.4f,Translation=true,ReducedMotion=true,AutosaveEnabled=false};await ApplyPreferencesAsync(preferences);
        InteractionAssert(_speed==2&&_world.Settings.DayLengthSeconds==720&&_voices.MaxVoices==3&&_view.ReducedMotion&&_translation,"settings controls did not reach actual world and presentation state");
        var eggSession=await Task.Run(()=>_library.Create("Egg care check",_settings with{StartWithEgg=true},_profiles));await OpenSessionAsync(eggSession);_paused=true;
        var egg=_world.Eggs.Single();_camera.Position=PixelWorld.ToScreen(new(egg.Position.X,egg.Position.Y))+new Vector2(75,0);_camera.ResetSmoothing();await InteractionWait(.3);
        var eggPoint=GetViewport().GetCanvasTransform()*(PixelWorld.ToScreen(new(egg.Position.X,egg.Position.Y))-new Vector2(0,12));InteractionPointer(eggPoint,true);InteractionPointer(eggPoint,false);await InteractionWait(.05);
        InteractionAssert(_selectedEgg==egg.Id&&_inspector.Visible,"egg care inspector did not open on egg click");
        foreach(string label in new[]{"Offer food","Clean gently","Play a little","Keep warm"})
        {var button=_inspectorContents.GetChildren().OfType<Button>().First(b=>b.Text==label);var point=button.GetGlobalRect().GetCenter();InteractionPointer(point,true);InteractionPointer(point,false);await InteractionWait(.03);}
        InteractionAssert(egg.Nourishment>35&&egg.Stimulation>15,"egg care buttons did not apply real care");
        for(int i=0;i<80;i++)_world.Step(1);await InteractionWait(.35);
        InteractionAssert(_world.Eggs.Count==0&&_world.Creatures.Count==1&&_world.Creatures[0].LifeStage=="juvenile"&&_selected==_world.Creatures[0].Id,"cared egg did not hatch and transition selection to the child");
        InteractionAssert(await SaveCurrentAsync(),"hatched world failed to save");
        GD.Print("FRONGLET_PREFERENCES_EGG_UI_OK settings=True real_care_buttons=True hatch=True child_selection=True save=True");
    }
}
