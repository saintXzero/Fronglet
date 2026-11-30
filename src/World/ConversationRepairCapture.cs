using Godot;
namespace Fronglet.World;
public partial class FrongletApp
{
    // Opt-in disposable mock world. No live model or capacity claim.
    private async Task CaptureConversationRepairAsync()
    {
        _translation=true;_view.TranslationEnabled=true;_voices.Volume=0;StartWorld();_paused=false;
        async Task Until(Func<bool> ready,string reason,double maximum=15)
        {
            ulong end=Time.GetTicksMsec()+(ulong)(maximum*1000);
            while(!ready()&&Time.GetTicksMsec()<end)await InteractionWait(.01);
            InteractionAssert(ready(),reason);
        }
        await Until(()=>_world.Conversations.Any(c=>c.PresentationSubmitted&&c.PresentationId.HasValue),"mock conversation did not enter presentation");
        var session=_world.Conversations.First(c=>c.PresentationId.HasValue);var speaker=_world.Creatures.First(f=>f.Id==session.ActiveSpeakerId);
        _selected=speaker.Id;_view.Selected=speaker.Id;_inspectorTab="overview";RebuildInspector();
        _camera.Position=PixelWorld.ToScreen(new(session.Center.X,session.Center.Y))-new Vector2(70,45);_camera.ResetSmoothing();_targetZoom=2.1f;_camera.Zoom=Vector2.One*_targetZoom;
        _status.Text="Mock visual check · current speaker and next responder · no live model calls";
        InteractionAssert(session.ActiveSpeakerId!=session.NextSpeakerId&&!_world.ConversationReadySpeaker(session.NextSpeakerId),"audible speaker and waiting responder were not distinct");
        await InteractionWait(.35); // Let the normal dialogue fade settle before the evidence capture.
        await CaptureVisualAsync("speaker-and-next-responder");
        await Until(()=>session.ComprehensionRemaining>0&&session.PresentationId==null,"mock speech did not enter comprehension");
        _selected=session.NextSpeakerId;_view.Selected=_selected;RebuildInspector();await CaptureVisualAsync("comprehension-before-reply");
        _paused=true;_world.CancelCognition();GD.Print("FRONGLET_REPAIR_VISUAL_OK speaker_distinct=True comprehension=True mock=True");GetTree().Quit();
    }
}
