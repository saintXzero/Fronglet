using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class FrongletApp
{
    // Explicit mock visual fixture, isolated by --capture-*; never touches personal saves.
    private async Task CaptureConversationEvidenceAsync()
    {
        var snapshot=WorldSnapshots.Capture(_world);var first=snapshot.Creatures[0];var second=snapshot.Creatures[1];
        var positions=snapshot.Creatures.Select((f,i)=>i<2?new System.Numerics.Vector2(760+i*36,560):_world.FindLand(new(1060+i*25,640))).ToArray();
        var actors=snapshot.Creatures.Select((f,i)=>f with{X=positions[i].X,Y=positions[i].Y,TargetX=positions[i].X,TargetY=positions[i].Y,Hunger=0,Energy=90,Action=i<2?"converse":"wait",VelocityX=0,VelocityY=0}).ToList();
        var lines=new List<ConversationLine>{new(first.Id,"What do you enjoy doing?",snapshot.Time,Id:Guid.NewGuid()),new(second.Id,"I want to try fishing with you.",snapshot.Time,Id:Guid.NewGuid()),new(first.Id,"Let's ask someone how to make a rod.",snapshot.Time,Id:Guid.NewGuid())};
        var chat=new ConversationGameplaySave(Guid.NewGuid(),first.Id,second.Id,snapshot.Time,"talk",second.Id,snapshot.Time,snapshot.Time+20,lines,lines[0].Text,CenterX:778,CenterY:560);
        var gameplay=snapshot.Gameplay! with{Conversations=[chat],Frongs=snapshot.Gameplay!.Frongs.Select(f=>f.Id==first.Id?f with{ConversationPartnerId=second.Id,FaceX=796,FaceY=560}:f.Id==second.Id?f with{ConversationPartnerId=first.Id,FaceX=760,FaceY=560}:f with{ConversationPartnerId=null,FaceX=null,FaceY=null}).ToList()};
        _world=WorldSnapshots.Restore(snapshot with{Creatures=actors,Gameplay=gameplay});_view.World=_world;
        _selected=first.Id;_view.Selected=first.Id;_inspectorTab="overview";RebuildInspector();
        _camera.Position=PixelWorld.ToScreen(new(778,560))-new Vector2(65,55);_camera.ResetSmoothing();_world.QueueDecisions(_cognition);
        foreach(var zoom in new[]{1.1f,2.1f}){_targetZoom=zoom;_camera.Zoom=Vector2.One*zoom;await InteractionWait(.4);await CaptureVisualAsync(zoom<2?"conversation-ranges-wide":"conversation-ranges-close");}
        _world.CancelCognition();for(int i=0;i<4;i++)_world.Stab(first.Id);
        var witness=_world.Creatures.Single(f=>f.Id==second.Id);
        InteractionAssert(witness.Beliefs.TryGetValue(first.Id,out var belief)&&belief.Proof=="witnessed_death","visible conversation companion did not witness the death");
        _selected=second.Id;_view.Selected=second.Id;_relationship=first.Id;_inspectorTab="relationships";RebuildInspector();await InteractionWait(.3);await CaptureVisualAsync("death-proof-inspector");
        _world.Step(.05f);_inspectorTab="mind";RebuildInspector();await CaptureVisualAsync("death-causal-emotion");
        GD.Print("FRONGLET_CONVERSATION_RENDER_OK audible_spacing=36 group_markers=True pending_reply=True belief_inspector=True causal_emotion=True mock=True");
        _selected=null;_view.Selected=null;_inspectorTab="overview";RebuildInspector();
    }
}
