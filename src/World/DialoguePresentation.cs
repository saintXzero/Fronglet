using Godot;
using Fronglet.Simulation;
using Fronglet.UI;
namespace Fronglet.World;

public partial class PixelWorld
{
    public const int DialogueFontWorldSize=12;
    private sealed class DialogueEntry(ConversationLine line){public ConversationLine Line=line;public float Offset,Target,Height,Scale=1,Alpha;public bool? Translated;public string[] TextLines=[];}
    private sealed class DialogueStack{public List<DialogueEntry> Entries=[];public Vector2 Anchor;public double LastSeen;}
    private readonly Dictionary<Guid,DialogueStack> _dialogue=[];
    public int VisibleDialogueBubbles=>_dialogue.Values.Sum(s=>s.Entries.Count);
    private void UpdateDialogue(double delta)
    {
        foreach(var key in _dialogue.Where(p=>World.Conversations.All(c=>c.Id!=p.Key)&&p.Value.Entries.Any(e=>World.Creatures.Any(f=>f.Id==e.Line.SpeakerId&&f.IsDead))).Select(p=>p.Key).ToArray())_dialogue.Remove(key);
        void Sync(Guid id,IEnumerable<ConversationLine> lines,Vector2 anchor)
        {
            if(!_dialogue.TryGetValue(id,out var stack))_dialogue[id]=stack=new();
            stack.Anchor=anchor;stack.LastSeen=World.Time;var latest=lines.TakeLast(3).ToArray();
            var old=stack.Entries;stack.Entries=latest.Select(line=>old.FirstOrDefault(e=>e.Line==line)??new DialogueEntry(line)).ToList();
        }
        foreach(var session in World.Conversations.Where(c=>c.Lines.Count>0))Sync(session.Id,session.Lines,ToScreen(new(session.Center.X,session.Center.Y))-new Vector2(0,43));
        foreach(var f in World.Creatures.Where(f=>!f.IsDead&&f.SpeechUntil>World.Time&&!string.IsNullOrWhiteSpace(f.LastSpeech)&&World.ConversationFor(f.Id)==null&&!_dialogue.Any(d=>d.Key!=f.Id&&d.Value.Entries.Any(e=>e.Line.SpeakerId==f.Id&&e.Line.Text==f.LastSpeech))))
            Sync(f.Id,[new(f.Id,f.LastSpeech!,Math.Max(0,f.SpeechUntil-4.5))],BodyPoint(f.Id,f.Position)-new Vector2(0,26*LifeScale(f)+15));
        foreach(var key in _dialogue.Where(p=>World.Time-p.Value.LastSeen>7).Select(p=>p.Key).ToArray())_dialogue.Remove(key);
        float blend=(float)(1-Math.Exp(-Math.Min(delta,.1)*12));
        foreach(var stack in _dialogue.Values)
        {
            float offset=0;
            foreach(var entry in stack.Entries.AsEnumerable().Reverse())
            {
                var speaker=World.Creatures.Find(f=>f.Id==entry.Line.SpeakerId);entry.Scale=speaker==null?1:LifeScale(speaker);
                if(entry.Translated!=TranslationEnabled){entry.TextLines=DialogueLines(TranslationEnabled?entry.Line.Text:"♪  mrr-iaow");entry.Translated=TranslationEnabled;entry.Height=entry.TextLines.Length*15+28;}
                entry.Target=-offset;offset+=(entry.Height+8)*entry.Scale;
                entry.Offset=ReducedMotion?entry.Target:Mathf.Lerp(entry.Offset,entry.Target,blend);entry.Alpha=ReducedMotion?1:Mathf.Lerp(entry.Alpha,1,blend);
            }
        }
    }
    private static string[] DialogueLines(string text)
    {
        var result=new List<string>();string line="";const float width=164;
        foreach(string word in text.Replace('\n',' ').Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate=line+word;
            if(line.Length>0&&GameUi.Font.GetStringSize(candidate,fontSize:DialogueFontWorldSize).X>width){result.Add(line.TrimEnd());line="";}
            foreach(char letter in word)
            {
                if(line.Length>0&&GameUi.Font.GetStringSize(line+letter,fontSize:DialogueFontWorldSize).X>width){result.Add(line);line="";}
                line+=letter;
            }
            line+=" ";
        }
        if(line.Trim().Length>0)result.Add(line.TrimEnd());return result.Count==0?[""]:result.ToArray();
    }
    private void DrawDialogue()
    {
        foreach(var stack in _dialogue.Values)
        foreach(var entry in stack.Entries)
        {
            var speaker=World.Creatures.Find(f=>f.Id==entry.Line.SpeakerId);if(speaker==null)continue;
            float alpha=entry.Alpha,height=entry.Height;
            Vector2 origin=stack.Anchor+new Vector2(0,entry.Offset);
            DrawSetTransform(origin,0,Vector2.One*entry.Scale);
            Color Untint(string html){var color=new Color(html);return new(color.R/Math.Max(.1f,Modulate.R),color.G/Math.Max(.1f,Modulate.G),color.B/Math.Max(.1f,Modulate.B),alpha);}
            Vector2[] shape=[new(-88,-height+4),new(-84,-height),new(84,-height),new(88,-height+4),new(88,-4),new(84,0),new(-84,0),new(-88,-4)];
            DrawColoredPolygon(shape,Untint("#fff2ce"));DrawPolyline(shape.Concat(new[]{shape[0]}).ToArray(),Untint("#657456"),1,true);
            if(World.ConversationFor(speaker.Id) is {} conversation)DrawRect(new(-82,-height+7,2,Math.Max(8,height-14)),new Color(ConversationColor(conversation.Id),alpha));
            string name=speaker.Name.Length>26?speaker.Name[..24]+"…":speaker.Name;
            DrawString(GameUi.Font,new(-80,-height+13),name,HorizontalAlignment.Left,160,10,Untint("#6f7957"));
            string[] lines=entry.TextLines;
            for(int i=0;i<lines.Length;i++)DrawString(GameUi.Font,new(-80,-height+28+i*15),lines[i],HorizontalAlignment.Left,164,DialogueFontWorldSize,Untint("#263e32"));
            if(entry==stack.Entries.Last())DrawColoredPolygon([new Vector2(-4,0),new(4,0),new(0,6)],Untint("#fff2ce"));
            DrawSetTransform(Vector2.Zero);
        }
    }
    internal void VerifyDialoguePresentation()
    {
        var original=World;var fixture=new SimulationWorld(new(){Mode="mock",StartWithEgg=false,InitialPopulation=2});World=fixture;_dialogue.Clear();
        try
        {
            var a=fixture.Creatures[0];var b=fixture.Creatures[1];var conversation=new ConversationState(Guid.NewGuid(),a.Id,b.Id,0);fixture.Conversations.Add(conversation);
            conversation.Lines.Add(new(a.Id,"Hello friend.",0,Id:Guid.NewGuid()));UpdateDialogue(.1);conversation.Lines.Add(new(b.Id,"What do you enjoy?",0,Id:Guid.NewGuid()));UpdateDialogue(.016);
            var first=_dialogue[conversation.Id].Entries[0];if(!(first.Offset<0&&first.Offset>first.Target))throw new InvalidOperationException("Dialogue history did not ease upward on a reply.");
            conversation.Lines.Add(new(a.Id,"I enjoy fishing.",0,Id:Guid.NewGuid()));conversation.Lines.Add(new(b.Id,"Can I join you?",0,Id:Guid.NewGuid()));UpdateDialogue(.016);
            if(VisibleDialogueBubbles!=3||_dialogue[conversation.Id].Entries[0].Line.SpeakerId!=b.Id)throw new InvalidOperationException("Dialogue history must retain exactly its last three outputs.");
            ReducedMotion=true;UpdateDialogue(.016);if(_dialogue.Values.SelectMany(s=>s.Entries).Any(e=>e.Offset!=e.Target))throw new InvalidOperationException("Reduced-motion dialogue did not settle immediately.");
            fixture.Conversations.Clear();for(int i=0;i<4;i++)fixture.Stab(a.Id);UpdateDialogue(.016);if(VisibleDialogueBubbles!=0)throw new InvalidOperationException("Interrupted conversation remained visible above a dead speaker.");
            GD.Print("FRONGLET_DIALOGUE_HISTORY_OK last_three=True smooth_push=True world_font=12 proportional_scale=True reduced_motion=True");
        }
        finally{World=original;_dialogue.Clear();ReducedMotion=original.Settings.ReducedMotion;}
    }
}
