using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;

public partial class PixelWorld
{
    public const float NameRevealRadiusPixels=100;
    private const int OutlinePadding=2;
    private readonly Dictionary<Texture2D,Texture2D> _selectionOutlines=[];
    private readonly Dictionary<string,Texture2D> _eggArt=[];
    private readonly List<Rect2> _overheadOccupied=[];
    private readonly Dictionary<Guid,(string Text,float Width)> _nameText=[];
    internal Vector2? ReviewCursorProjected {get;set;}
    private readonly SystemFont _smallNameFont=new(){FontNames=["Consolas","Courier New"],FontWeight=600,Antialiasing=TextServer.FontAntialiasing.None};
    private static float LifeScale(Frong f)=>f.LifeStage=="juvenile"?.78f:1;

    private Texture2D OutlineFor(Texture2D source)
    {
        if(_selectionOutlines.TryGetValue(source,out var cached))return cached;
        using var bitmap=source.GetImage();int w=bitmap.GetWidth(),h=bitmap.GetHeight();
        using var outline=Image.CreateEmpty(w+OutlinePadding*2,h+OutlinePadding*2,false,Image.Format.Rgba8);outline.Fill(Colors.Transparent);
        bool Solid(int x,int y)=>x>=0&&y>=0&&x<w&&y<h&&bitmap.GetPixel(x,y).A>.1f;
        for(int y=-OutlinePadding;y<h+OutlinePadding;y++)for(int x=-OutlinePadding;x<w+OutlinePadding;x++)
        {
            if(Solid(x,y))continue;int distance=3;
            for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)if(Solid(x+dx,y+dy))distance=Math.Min(distance,Math.Max(Math.Abs(dx),Math.Abs(dy)));
            if(distance<=2)outline.SetPixel(x+OutlinePadding,y+OutlinePadding,distance==1?new Color("#fff0b5"):new Color("#bda05c"));
        }
        return _selectionOutlines[source]=ImageTexture.CreateFromImage(outline);
    }
    private void DrawSelectionOutline(Texture2D source,Rect2 bounds)
    {
        Vector2 pixelScale=bounds.Size/source.GetSize(),padding=pixelScale*OutlinePadding;
        Color light=new(1/Math.Max(.1f,Modulate.R),1/Math.Max(.1f,Modulate.G),1/Math.Max(.1f,Modulate.B));
        DrawTextureRect(OutlineFor(source),new(bounds.Position-padding,bounds.Size+padding*2),false,light);
    }
    /// <summary>Cursor is in the canvas's global projected coordinates. Radius remains in screen pixels at every zoom.</summary>
    public bool IsNameVisible(Guid creatureId,Vector2 cursorProjected)
    {
        var actor=World.Creatures.Find(f=>f.Id==creatureId);if(actor==null)return false;if(Selected==creatureId)return true;
        Vector2 anchor=BodyPoint(creatureId,actor.Position);Vector2 globalAnchor=GlobalTransform*anchor;
        var canvas=GetCanvasTransform();return (canvas*globalAnchor).DistanceSquaredTo(canvas*cursorProjected)<=NameRevealRadiusPixels*NameRevealRadiusPixels;
    }
    private void DrawNearbyNames()
    {
        Vector2 cursor=ReviewCursorProjected??GetGlobalMousePosition();float inverseZoom=1/Math.Max(.1f,GetGlobalTransformWithCanvas().Scale.X);
        // Selection wins a position before nearby labels; use persistent world order thereafter.
        foreach(var actor in World.Creatures)if(actor.Id==Selected){DrawNearbyName(actor,cursor,inverseZoom);break;}
        foreach(var actor in World.Creatures)
        {
            if(actor.Id==Selected)continue;
            DrawNearbyName(actor,cursor,inverseZoom);
        }
    }
    private void DrawNearbyName(Frong actor,Vector2 cursor,float inverseZoom)
        {
            if(!IsNameVisible(actor.Id,cursor)||!_poses.TryGetValue(actor.Id,out var pose))return;
            float height=pose.Lift?.Height??0;float head=actor.IsDead?(actor.DeathCause=="crushed"?7:12):actor.Action=="sleep"?17:26;
            Vector2 anchor=ToScreen(new(pose.Position.X,pose.Position.Y))+pose.RoomOffset-new Vector2(0,head*LifeScale(actor)+height+5*inverseZoom);
            if(!_nameText.TryGetValue(actor.Id,out var label)){string text=actor.Name.Length<=26?actor.Name:actor.Name[..24]+"..";label=(text,_smallNameFont.GetStringSize(text,fontSize:10).X);_nameText[actor.Id]=label;}
            float width=label.Width;var wanted=new Rect2(anchor-new Vector2(width/2+2,10)*inverseZoom,new Vector2(width+4,13)*inverseZoom);
            if(!PlaceOverhead(wanted,out var placed))return;
            Vector2 original=anchor;anchor=placed.Position+new Vector2(width/2+2,10)*inverseZoom;
            if(original.DistanceSquaredTo(anchor)>36*inverseZoom*inverseZoom)DrawLine(original,anchor+new Vector2(0,3*inverseZoom),new Color("#d9bc7780"),inverseZoom);
            DrawSetTransform(anchor,0,Vector2.One*inverseZoom);
            DrawString(_smallNameFont,new(-width/2+1,1),label.Text,HorizontalAlignment.Left,-1,10,new Color("#263e33"));
            DrawString(_smallNameFont,new(-width/2,0),label.Text,HorizontalAlignment.Left,-1,10,new Color("#fff1c4"));
            DrawSetTransform(Vector2.Zero);
    }
    private void PrepareOverheadLayout()
    {
        _overheadOccupied.Clear();
        foreach(var building in World.Buildings)if(building.Id==SelectedBuilding){var (_,sign,width)=RoomCaptionLayout(building);_overheadOccupied.Add(new Rect2(sign-new Vector2(width/2+4,11),new(width+8,15)).Grow(2));break;}
        foreach(var stack in _dialogue.Values)
        {
            var (anchor,fit)=SafeDialogueLayout(stack);
            stack.FrameAnchor=anchor;stack.FrameFit=fit;
            foreach(var entry in stack.Entries)_overheadOccupied.Add(new Rect2(anchor+new Vector2(-88*entry.Scale,entry.Offset-entry.Height*entry.Scale)*fit,new Vector2(176,entry.Height+6)*entry.Scale*fit).Grow(2));
        }
    }
    private bool PlaceOverhead(Rect2 wanted,out Rect2 placed)
    {
        float inverseZoom=1/Math.Max(.1f,GetGlobalTransformWithCanvas().Scale.X);
        var inverse=GetViewport().GetCanvasTransform().AffineInverse();var viewport=GetViewportRect();var low=inverse*viewport.Position;var high=inverse*viewport.End;
        for(int attempt=0;attempt<15;attempt++)
        {
            int column=attempt<5?0:attempt<10?-1:1,row=attempt%5;
            var candidate=new Rect2(wanted.Position+new Vector2(column*(wanted.Size.X/inverseZoom+5),-row*15)*inverseZoom,wanted.Size);
            if(candidate.Position.X<low.X+3||candidate.End.X>high.X-3||candidate.Position.Y<low.Y+3||candidate.End.Y>high.Y-3)continue;
            bool overlaps=false;foreach(var occupied in _overheadOccupied)if(occupied.Intersects(candidate)){overlaps=true;break;}
            if(overlaps)continue;placed=candidate;_overheadOccupied.Add(candidate.Grow(inverseZoom));return true;
        }
        placed=default;return false;
    }
    private string TranslatedSpeech(Frong speaker)
    {
        var session=World.ConversationFor(speaker.Id);var line=session?.Lines.LastOrDefault(l=>l.SpeakerId==speaker.Id&&l.Text==speaker.LastSpeech);
        string target=line?.RecipientId is {} recipient?World.Creatures.Find(f=>f.Id==recipient)?.Name??"companion":"all";
        return speaker.Name+" > "+target+": "+speaker.LastSpeech;
    }
    public Guid? HitEgg(Vector2 projected)
    {
        foreach(var egg in World.Eggs.OrderByDescending(e=>e.Position.X+e.Position.Y))
        {Vector2 anchor=ToScreen(new(egg.Position.X,egg.Position.Y));if(new Rect2(anchor-new Vector2(13,30),new(26,33)).HasPoint(projected))return egg.Id;}
        return null;
    }
    private Texture2D EggTexture(EggState egg)
    {
        int stage=Math.Clamp((int)(egg.Incubation/SimulationWorld.EggIncubationSeconds*4),0,3);string key=egg.Species+":"+stage+":"+(egg.Health<=0);
        if(_eggArt.TryGetValue(key,out var texture))return texture;
        using var bitmap=Image.CreateEmpty(23,29,false,Image.Format.Rgba8);bitmap.Fill(Colors.Transparent);
        void Pixel(int x,int y,string color){if(x>=0&&y>=0&&x<23&&y<29)bitmap.SetPixel(x,y,new Color(color));}
        for(int y=1;y<28;y++)for(int x=1;x<22;x++)
        {
            float ny=(y-14)/13f,nx=(x-11)/(7.2f+y*.075f);if(nx*nx+ny*ny>1)continue;
            string color=nx>.5f||ny>.7f?"#bba779":nx<-.15f&&ny<.45f?"#fff0c7":"#dfcea1";
            if(egg.Health<=0)color=nx>.4f?"#7e826c":"#a4a48b";Pixel(x,y,color);
        }
        string spot=egg.Species=="sun"?"#c19b50":"#a68b60";
        foreach(var p in new[]{new Vector2I(7,9),new(14,14),new(6,19),new(12,23)})
        {Pixel(p.X,p.Y,spot);Pixel(p.X+1,p.Y,spot);Pixel(p.X,p.Y+1,spot);}
        if(stage>0)foreach(var p in new[]{new Vector2I(9,9),new(10,10),new(11,11),new(10,12),new(9,13)})Pixel(p.X,p.Y,"#7d7154");
        if(stage>1)foreach(var p in new[]{new Vector2I(9,14),new(10,15),new(11,16),new(12,17),new(13,17),new(14,18),new(15,19),new(16,18)})Pixel(p.X,p.Y,"#7d7154");
        if(stage>2)foreach(var p in new[]{new Vector2I(8,14),new(7,15),new(6,15),new(11,11),new(12,10),new(13,9),new(14,9),new(15,8)})Pixel(p.X,p.Y,"#7d7154");
        return _eggArt[key]=ImageTexture.CreateFromImage(bitmap);
    }
    private void DrawEgg(EggState egg)
    {
        Vector2 anchor=ToScreen(new(egg.Position.X,egg.Position.Y));Shadow(anchor,new(15,5),.22f);
        var nest=new Vector2[12];for(int i=0;i<12;i++)nest[i]=anchor+new Vector2(MathF.Cos(i*Mathf.Tau/12)*14,MathF.Sin(i*Mathf.Tau/12)*5);
        DrawColoredPolygon(nest,new Color("#8a754c"));
        for(int i=0;i<7;i++)DrawLine(anchor+new Vector2(-12+i*3,-1+i%2),anchor+new Vector2(-6+i*3,3-i%2),new Color(i%2==0?"#b99c61":"#6c6342"));
        float stage=egg.Incubation/SimulationWorld.EggIncubationSeconds;
        float wiggle=egg.Health>0?MathF.Sin((float)_ambienceTime*12)*MathF.Pow(Math.Max(0,MathF.Sin((float)_ambienceTime*1.3f+egg.Id.GetHashCode()%11)),12)*(.3f+stage*.7f):0;
        var art=EggTexture(egg);var bounds=new Rect2(anchor+new Vector2(-11.5f+wiggle,-29),new(23,29));
        if(SelectedEgg==egg.Id)DrawSelectionOutline(art,bounds);DrawTextureRect(art,bounds,false);
        if(stage>.75f&&egg.Health>0)DrawRect(new(anchor+new Vector2(12,-2),new(2,1)),new Color("#e6d5a6"));
    }
    private void DisposeSelectionArt()
    {foreach(var texture in _selectionOutlines.Values)texture.Dispose();foreach(var texture in _eggArt.Values)texture.Dispose();_selectionOutlines.Clear();_eggArt.Clear();_nameText.Clear();_smallNameFont.Dispose();}

    /// <summary>Opt-in actual engine checks; normal play does not invoke this.</summary>
    public void VerifySelectionAndEggRendering()
    {
        void Require(bool valid,string message){if(!valid)throw new InvalidOperationException(message);}
        int outside=0;
        foreach(string species in new[]{"ground","sun"})foreach(int direction in Enumerable.Range(0,8))foreach(string state in new[]{"0","fear","sleep","carry"})
        {
            using var source=(Image)_art[$"{species}:{direction}:{state}"].GetImage().Duplicate();using var outline=(Image)OutlineFor(_art[$"{species}:{direction}:{state}"]).GetImage().Duplicate();
            for(int y=0;y<source.GetHeight();y++)for(int x=0;x<source.GetWidth();x++)
                if(source.GetPixel(x,y).A>.1f)Require(outline.GetPixel(x+OutlinePadding,y+OutlinePadding).A==0,"selection outline painted over the creature interior");
            for(int y=0;y<outline.GetHeight();y++)for(int x=0;x<outline.GetWidth();x++)if(outline.GetPixel(x,y).A>0)outside++;
        }
        Require(outside>500,"selection silhouette has no visible external border");
        var actor=World.Creatures.First(f=>!f.IsDead);var selected=Selected;Selected=null;
        Vector2 anchor=GlobalTransform*BodyPoint(actor.Id,actor.Position);var canvas=GetCanvasTransform();var inverse=canvas.AffineInverse();
        Require(IsNameVisible(actor.Id,inverse*(canvas*anchor+new Vector2(99,0)))&&!IsNameVisible(actor.Id,inverse*(canvas*anchor+new Vector2(101,0))),"name radius does not stay at 100 screen pixels");
        Selected=actor.Id;Require(IsNameVisible(actor.Id,inverse*(canvas*anchor+new Vector2(1000,0))),"selected name disappeared away from the cursor");Selected=selected;
        _overheadOccupied.Clear();var center=inverse*(GetViewportRect().Size/2);var wanted=new Rect2(center,new Vector2(34,12));
        for(int i=0;i<8;i++){Require(PlaceOverhead(wanted,out var placed),"crowded overhead label had no bounded placement");for(int j=0;j<_overheadOccupied.Count-1;j++)Require(!_overheadOccupied[j].Intersects(placed),"overhead labels overlap");}
        _overheadOccupied.Clear();
        var original=World;
        try
        {
            var fixture=new SimulationWorld(new WorldSettings{Mode="mock",StartWithEgg=true});fixture.InitializeLifecycle();World=fixture;var egg=fixture.Eggs.Single();Vector2 at=ToScreen(new(egg.Position.X,egg.Position.Y));
            Require(HitEgg(at-new Vector2(0,14))==egg.Id&&HitEgg(at+new Vector2(70,0))==null,"egg hit testing does not follow the visible shell and nest");
            string Hash(Texture2D texture){using var bitmap=texture.GetImage();return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bitmap.GetData()));}
            string intact=Hash(EggTexture(egg));var state=fixture.CaptureLifecycle();fixture.RestoreLifecycle(state with{Eggs=state.Eggs.Select(e=>e with{Incubation=SimulationWorld.EggIncubationSeconds*.9f}).ToList()});
            Require(Hash(EggTexture(fixture.Eggs.Single()))!=intact,"incubation cracks did not change the egg artwork");
        }
        finally{World=original;}
        bool reduced=ReducedMotion;double clock=_ambienceTime;ReducedMotion=true;_Process(.5);Require(_ambienceTime==clock,"reduced-motion mode continued decorative animation");ReducedMotion=reduced;
        GD.Print("FRONGLET_SELECTION_EGG_OK silhouette_variants=64 cursor_radius=100px egg_hit=True cracks=True reduced_motion=True");
    }
}
