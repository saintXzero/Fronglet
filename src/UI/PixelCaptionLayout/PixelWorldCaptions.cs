using Fronglet.Simulation;
using Fronglet.UI;
using Godot;
using System.Runtime.CompilerServices;

namespace Fronglet.World;

public partial class PixelWorld
{
    // DialoguePresentation owns the unmodified latest-three text and speaker identity. These are only display metrics.
    private sealed class CompactCue
    {
        public DialogueEntry Entry=null!;
        public string Name="",Text="",By="";
        public bool Newest,Translated,More,LaidOut;
        public float Width,Height,Offset,Unit;
        public int Count;
        public string[] Preview=[];
        public float HintX,HintLastX,HintEndX,MarksX;
        public Rect2 Box;
    }
    private readonly ConditionalWeakTable<DialogueEntry,CompactCue> _cueLayouts=new();
    private readonly List<CompactCue> _visibleCues=[];
    // One immutable, small snapshot per actor in this PixelWorld. Never serialised or used by cognition.
    private readonly Dictionary<Guid,ConversationLine[]> _recentByActor=[];
    private SimulationWorld? _captionSource;
    private sealed class CaptionHistory
    {
        public ConversationLine[] Lines=[];
        public int Members=-1;
    }
    private readonly ConditionalWeakTable<DialogueStack,CaptionHistory> _lastStacks=new();
    private static readonly Color CaptionPaper=new(SkyPalette.Paper),CaptionInk=new(SkyPalette.Ink),CaptionEdge=new(SkyPalette.Outline),CaptionAccent=new(SkyPalette.Focus);
    internal IReadOnlyList<ConversationLine> RecentCaptionLines(Guid actor)=>
        _recentByActor.TryGetValue(actor,out var lines)?lines:Array.Empty<ConversationLine>();
    internal int DrawnCaptionCount=>_visibleCues.Count;
    private float ClientStretch=>Math.Max(.05f,GetWindow().GetStretchTransform().Scale.X);
    internal float WidestCaptionPixels=>_visibleCues.Count==0?0:_visibleCues.Max(c=>c.Box.Size.X)*GetGlobalTransformWithCanvas().Scale.X*ClientStretch;

    private void KeepCaptionTranscript(Guid key,DialogueStack stack)
    {
        var a=stack.Entries;var state=_lastStacks.GetOrCreateValue(stack);
        var conversation=World.Conversations.Find(c=>c.Id==key);
        bool changed=state.Lines.Length!=a.Count||state.Members!=(conversation?.Participants.Count??0);
        for(int i=0;!changed&&i<a.Count;i++)changed=state.Lines[i]!=a[i].Line;
        if(!changed)return;
        state.Lines=a.Select(e=>e.Line).ToArray();state.Members=conversation?.Participants.Count??0;
        foreach(var line in state.Lines)_recentByActor[line.SpeakerId]=state.Lines;
        if(conversation!=null)foreach(var member in conversation.Participants)_recentByActor[member]=state.Lines;
    }
    // Panning must not lose a line we were inspecting. Never add a remote utterance to an
    // unobserved bystander's inspector: off camera, only the followed speaker's own output
    // or a line with an explicit positive delivery receipt is eligible.
    private void KeepSelectedOffscreenCaption(Guid key,DialogueStack stack)
    {
        if(Selected is not {} id||stack.Entries.Count==0)return;
        var conversation=World.Conversations.Find(c=>c.Id==key);
        if(conversation?.Includes(id)!=true&&stack.Entries.All(e=>e.Line.SpeakerId!=id))return;
        var old=RecentCaptionLines(id);List<ConversationLine>? next=null;
        foreach(var entry in stack.Entries)
        {
            var line=entry.Line;
            if(line.SpeakerId!=id&&!(line.Delivery=="delivered"&&line.HeardBy?.Contains(id)==true))continue;
            if(old.Any(x=>line.Id is {} mid?x.Id==mid:x==line))continue;
            (next??=old.ToList()).Add(line);
        }
        if(next!=null)_recentByActor[id]=next.OrderBy(x=>x.Time).TakeLast(3).ToArray();
    }
    private const float CueMax=180,CueLeft=7,CueRight=5,CueGap=7,MarkWidth=2,MarkStep=4,MarkGap=3,MarkTail=MarkGap+2*MarkStep+MarkWidth;
    private const int CueSize=10;
    private const string EventsHint="› Events";
    private static float RunWidth(string text)=>GameUi.Font.GetStringSize(text,fontSize:CueSize).X;
    private static Font? _crispCaptionHint;
    private static Font CaptionHintFace()
    {
        if(_crispCaptionHint!=null)return _crispCaptionHint;
        var source=GameUi.Font;
        if(source is not FontFile face||face.Duplicate() is not FontFile copy)return _crispCaptionHint=source;
        copy.Antialiasing=TextServer.FontAntialiasing.None;
        copy.SubpixelPositioning=TextServer.SubpixelPositioning.Disabled;
        return _crispCaptionHint=copy;
    }
    private static float HintWidth(string text)=>CaptionHintFace().GetStringSize(text,fontSize:CueSize).X;
    private (Vector2 Origin,float Scale) CuePixelBasis(CompactCue c)
    {
        var canvas=GetGlobalTransformWithCanvas();
        return ((canvas*c.Box.Position)*ClientStretch,Math.Max(.05f,canvas.Scale.X*ClientStretch*c.Unit));
    }
    private static Rect2 MarkInPixels(CompactCue c,int i,Vector2 origin,float scale)
    {
        float x=Mathf.Round(origin.X+(c.MarksX+i*MarkStep)*scale);
        float y=Mathf.Round(origin.Y+(24+(c.Count-1)*13-MarkWidth)*scale);
        return new Rect2(new Vector2(x,y),Vector2.One*Math.Max(2,Mathf.Round(MarkWidth*scale)));
    }
    // Leave room for complete grapheme clusters AND the visible continuation mark.
    // Called only when the cached utterance/name changes; never mutate simulation text.
    private static string FitCueText(string text,float width,bool continuation)
    {
        if(!continuation&&RunWidth(text)<=width)return text;
        var clean=text.TrimEnd();if(clean.EndsWith('…'))clean=clean[..^1].TrimEnd();
        var offsets=System.Globalization.StringInfo.ParseCombiningCharacters(clean);
        int end=offsets.Length;
        while(end>=0){
            string prefix=end==offsets.Length?clean:clean[..offsets[end]];
            string offered=prefix.TrimEnd()+"…";if(RunWidth(offered)<=width)return offered;end--;
        }
        return "…";
    }
    // Test observer only: interior regions for the last character of the hint and
    // the final ellipsis. Coordinates here are in viewport canvas space, independent
    // of physical resolution or the presence of the 960 client's letterboxes.
    internal IEnumerable<(string Glyph,Rect2 Rect)> CompactTailRegions()
    {
        var canvas=GetGlobalTransformWithCanvas();
        foreach(var c in _visibleCues.Where(q=>q.More)){
            Rect2 Slot(float x,float end,float baseline){
                var p=c.Box.Position+new Vector2(x,baseline-9)*c.Unit;
                return canvas*new Rect2(p,new Vector2(Math.Max(1,end-x),10)*c.Unit);
            }
            yield return ("hint_final_s",Slot(c.HintLastX,c.HintEndX,11));
            var (origin,scale)=CuePixelBasis(c);
            var first=MarkInPixels(c,0,origin,scale);var last=MarkInPixels(c,2,origin,scale);
            yield return ("body_ellipsis",new Rect2((first.Position-new Vector2(0,2))/ClientStretch,(last.End-first.Position+new Vector2(0,4))/ClientStretch));
        }
    }
    private void PreparePixelCaptions()
    {
        _overheadOccupied.Clear();_visibleCues.Clear();
        foreach(var building in World.Buildings)if(building.Id==SelectedBuilding)
        {var (_,sign,width)=RoomCaptionLayout(building);_overheadOccupied.Add(new Rect2(sign-new Vector2(width/2+4,11),new(width+8,15)).Grow(2));break;}
        if(!ReferenceEquals(_captionSource,World)){_recentByActor.Clear();_captionSource=World;}
        if(_dialogue.Count==0)return;
        var canvas=GetGlobalTransformWithCanvas();float zoom=Math.Max(.05f,canvas.Scale.X),physicalZoom=zoom*ClientStretch;var inverse=canvas.AffineInverse();
        var viewport=GetViewportRect();Vector2 low=inverse*viewport.Position,high=inverse*viewport.End;
        float blend=ReducedMotion?1:1-Mathf.Exp(-12*Math.Min(.1f,(float)GetProcessDeltaTime()));
        foreach(var (key,stack) in _dialogue)
        {

            // Cull before font metrics/layout: distant actors should not keep creating GUI allocations.
            if(stack.Anchor.X<low.X-48/zoom||stack.Anchor.X>high.X+48/zoom||stack.Anchor.Y<low.Y-48/zoom||stack.Anchor.Y>high.Y+48/zoom)
            {KeepSelectedOffscreenCaption(key,stack);continue;}
            float offset=0,top=0,half=0;int first=_visibleCues.Count;
            for(int i=stack.Entries.Count-1;i>=0;i--)
            {
                var e=stack.Entries[i];var speaker=World.Creatures.Find(f=>f.Id==e.Line.SpeakerId);if(speaker==null)continue;
                var c=_cueLayouts.GetOrCreateValue(e);bool newest=i==stack.Entries.Count-1;
                if(!c.LaidOut||c.Name!=speaker.Name||c.Text!=e.Line.Text||c.Newest!=newest||c.Translated!=TranslationEnabled)
                {
                    c.Entry=e;c.Name=speaker.Name;c.Text=e.Line.Text;c.Translated=TranslationEnabled;c.Newest=newest;
                    c.Count=Math.Min(newest?2:1,e.TextLines.Length);c.More=c.Count<e.TextLines.Length;
                    float bodyMax=CueMax-CueLeft-CueRight-2;
                    float hintAdvance=c.More?HintWidth(EventsHint):0,hintSlot=c.More?Mathf.Ceil(hintAdvance)+2:0;
                    c.By=FitCueText(c.Name,Math.Min(110,bodyMax-(c.More?CueGap+hintSlot:0)),false);
                    float widest=RunWidth(c.By)+(c.More?CueGap+hintSlot:0);
                    c.Preview=new string[c.Count];
                    for(int j=0;j<c.Count;j++){
                        bool abbreviated=c.More&&j==c.Count-1;
                        string line=e.TextLines[j];
                        if(abbreviated){
                            line=line.TrimEnd();
                            if(line.EndsWith('…'))line=line[..^1].TrimEnd();
                            string original=line;
                            var offsets=System.Globalization.StringInfo.ParseCombiningCharacters(original);
                            for(int end=offsets.Length-1;end>=0&&Mathf.Ceil(RunWidth(line))+MarkTail>bodyMax;end--)
                                line=original[..offsets[end]].TrimEnd();
                        }else line=FitCueText(line,bodyMax,false);
                        c.Preview[j]=line;widest=Math.Max(widest,RunWidth(line)+(abbreviated?MarkTail+1:0));
                    }
                    c.Width=Math.Clamp(Mathf.Ceil(widest)+CueLeft+CueRight+2,40,CueMax);
                    c.Height=15+c.Count*13;
                    if(c.More){
                        c.HintX=c.Width-CueRight-hintSlot;c.HintLastX=c.HintX+HintWidth(EventsHint[..^1]);c.HintEndX=c.HintX+hintAdvance;
                        c.MarksX=CueLeft+Mathf.Ceil(RunWidth(c.Preview[^1]))+MarkGap;
                    }
                    c.LaidOut=true;
                }
                // Include the 1440-wide project's downsampling at a 960-wide window, so
                // physical glyphs remain at least ~11 px instead of shrinking to 7 px.
                c.Unit=Math.Clamp(physicalZoom*e.Scale,1.12f,1.45f)/physicalZoom;
                c.Offset=Mathf.Lerp(c.Offset,offset,blend);offset+=(c.Height*c.Unit)+3/zoom;
                half=Math.Max(half,c.Width*c.Unit/2);top=Math.Max(top,c.Offset+c.Height*c.Unit);_visibleCues.Add(c);
            }
            KeepCaptionTranscript(key,stack);
            Vector2 anchor=new(Mathf.Clamp(stack.Anchor.X,low.X+half+4/zoom,Math.Max(low.X+half+4/zoom,high.X-half-4/zoom)),
                Mathf.Clamp(stack.Anchor.Y,low.Y+top+4/zoom,Math.Max(low.Y+top+4/zoom,high.Y-10/zoom)));
            for(int j=first;j<_visibleCues.Count;j++)
            {
                var c=_visibleCues[j];var size=new Vector2(c.Width,c.Height)*c.Unit;
                c.Box=new Rect2(anchor-new Vector2(size.X/2,c.Offset+size.Y),size);
                _overheadOccupied.Add(c.Box.Grow(3/zoom));
            }
        }
    }
    private void DrawPixelCaptions()
    {
        Color Lit(Color c,float alpha)=>new(c.R/Math.Max(.1f,Modulate.R),c.G/Math.Max(.1f,Modulate.G),c.B/Math.Max(.1f,Modulate.B),alpha);
        foreach(var c in _visibleCues)
        {
            var e=c.Entry;float a=e.Alpha;DrawSetTransform(c.Box.Position,0,Vector2.One*c.Unit);
            var border=Lit(CaptionEdge,a);var paper=Lit(CaptionPaper,a);var ink=Lit(CaptionInk,a);
            DrawRect(new Rect2(2,0,c.Width-4,c.Height),border);DrawRect(new Rect2(0,2,c.Width,c.Height-4),border);
            DrawRect(new Rect2(2,2,c.Width-4,c.Height-4),paper);
            if(c.Newest){DrawRect(new Rect2(c.Width/2-3,c.Height-1,6,2),border);DrawRect(new Rect2(c.Width/2-1,c.Height+1,2,2),border);}
            var conversation=World.ConversationFor(e.Line.SpeakerId);
            DrawRect(new Rect2(3,3,2,c.Height-6),conversation==null?Lit(CaptionAccent,a):Lit(ConversationColor(conversation.Id),a));
            DrawString(GameUi.Font,new(CueLeft,11),c.By,HorizontalAlignment.Left,-1,CueSize,ink);
            if(c.More)DrawString(CaptionHintFace(),new(c.HintX,11),EventsHint,HorizontalAlignment.Left,-1,CueSize,ink);
            for(int j=0;j<c.Count;j++)DrawString(GameUi.Font,new(CueLeft,24+j*13),c.Preview[j],HorizontalAlignment.Left,-1,CueSize,ink);
            if(c.More){
                var (origin,scale)=CuePixelBasis(c);
                for(int i=0;i<3;i++){var r=MarkInPixels(c,i,origin,scale);DrawRect(new Rect2((r.Position-origin)/scale,r.Size/scale),ink);}
            }
            DrawSetTransform(Vector2.Zero);
        }
    }
}
