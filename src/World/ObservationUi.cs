using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class FrongletApp
{
    private void BuildObservationJournal(Frong f)
    {
        // The entire world canvas is scaled from 1440 to 960 on the small target. A
        // transcript is a reading surface: let paragraphs wrap and scroll instead of
        // shrinking 14pt text to ~9 device pixels. Leave world geometry/HUD size alone.
        int ReadingSize(int normal)=>Math.Clamp(Mathf.CeilToInt(normal/Math.Max(.05f,GetWindow().GetStretchTransform().Scale.X)),normal,normal+6);
        var paper=Fronglet.UI.GameUi.Panel(Vector2.Zero,Vector2.Zero,Fronglet.UI.SkyPalette.Paper);
        _inspectorContents.AddChild(paper);
        var panel=new VBoxContainer{Name="RecentSpeechTranscript"};paper.AddChild(panel);
        panel.AddChild(Fronglet.UI.PixelForms.Section("Recent speech · observed or heard"));
        var labels=Enumerable.Range(0,3).Select(_=>{var l=Fronglet.UI.GameUi.Label("",ReadingSize(14));l.AutowrapMode=TextServer.AutowrapMode.WordSmart;l.CustomMinimumSize=new(0,0);panel.AddChild(l);return l;}).ToArray();
        IReadOnlyList<ConversationLine>? shown=null;bool translated=false;int lastSize=0;var observedWorld=_world;
        void SyncCaptions()
        {
            if(!ReferenceEquals(_world,observedWorld)||!IsInstanceValid(_view))return;
            int size=ReadingSize(14);
            if(lastSize!=size){foreach(var l in labels)l.AddThemeFontSizeOverride("font_size",size);lastSize=size;}
            var recent=_view.RecentCaptionLines(f.Id);if(ReferenceEquals(shown,recent)&&translated==_translation)return;
            shown=recent;translated=_translation;paper.Visible=recent.Count>0;
            for(int i=0;i<labels.Length;i++)
            {
                labels[i].Visible=i<recent.Count;if(i>=recent.Count)continue;
                var line=recent[i];var speaker=observedWorld.Creatures.Find(actor=>actor.Id==line.SpeakerId);
                labels[i].Text=(speaker?.Name??"Frong")+": "+(translated?line.Text:"♪  mrr-iaow");
            }
        }
        // Only the open inspector owns this tiny timer. Updating the three published labels,
        // rather than rebuilding the whole inspector, preserves scrolling/keyboard focus.
        // Its parent can be hidden when there is no speech; Timer processing is independent.
        var refresh=new Godot.Timer{WaitTime=.2,Autostart=true};panel.AddChild(refresh);refresh.Timeout+=SyncCaptions;SyncCaptions();
        _inspectorContents.AddChild(Fronglet.UI.GameUi.Eyebrow($"Remembered events · {f.EventJournal.Count}/160"));
        AddWrapped("Observed events and things heard remain distinct. Important death proof also stays in Bonds.",ReadingSize(12));
        foreach(var entry in f.EventJournal.TakeLast(35).Reverse())AddWrapped($"Day {(int)(entry.Time/_world.Settings.DayLengthSeconds)+1} · "+(entry.Direct?"Observed":"Heard / uncertain")+" · "+entry.Description,ReadingSize(12));
    }
    private void BuildInfluenceTree(Frong f)
    {
        _inspectorContents.AddChild(Fronglet.UI.GameUi.Eyebrow("How I see the group"));AddWrapped("A personal picture of influence. Lines mean someone appears to look up to another; impressions can differ between Frongs.",12);
        var nodes=_world.PerceivedHierarchy(f);var tree=new Tree{HideRoot=true,CustomMinimumSize=new(0,164),SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};_inspectorContents.AddChild(tree);var root=tree.CreateItem();var items=new Dictionary<Guid,TreeItem>();
        TreeItem Add(InfluenceNode node)
        {
            if(items.TryGetValue(node.PersonId,out var existing))return existing;
            var parent=nodes.FirstOrDefault(n=>n.PersonId==node.LooksUpTo);var item=tree.CreateItem(parent==null?root:Add(parent));items[node.PersonId]=item;
            string name=node.PersonId==f.Id?"Me":_world.Creatures.Find(o=>o.Id==node.PersonId)?.Name??"Someone";item.SetText(0,name+" · "+node.Role);item.SetMetadata(0,node.PersonId.ToString());item.SetTooltipText(0,node.Basis+$"\nConfidence {node.Confidence:P0}");return item;
        }
        foreach(var node in nodes.OrderBy(n=>n.PersonId==f.Id?0:1).ThenBy(n=>n.Role))Add(node);
        tree.ItemSelected+=()=>{if(Guid.TryParse(tree.GetSelected()?.GetMetadata(0).AsString(),out var id)){_relationship=id;RebuildInspector();}};
    }
}
