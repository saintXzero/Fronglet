using Fronglet.Actors3D;
using Fronglet.Audio;
using Godot;
namespace Fronglet.UI;

// A menu vignette, not a game session. The stage owns every renderer/audio
// resource, and never opens a file, backend, service, world or vocabulary.
public partial class PorchGarden : Control
{
    internal static readonly Guid GroundId=new("dba86528-e87f-462f-8b23-000000000001"), SunId=new("dba86528-e87f-462f-8b23-000000000002");
    internal readonly record struct Cue(float Start,float End,int Who,string Text,uint Note);
    internal static readonly Cue[] Script=[
        new(.48f,3.8f,0,"Listen. The kettle's singing.",0x5e34),
        new(4.8f,8.0f,1,"It does that when it rains.",0xa043),
        new(10.2f,13.4f,0,"But the sky is clear.",0x2149),
        new(14.3f,17.4f,1,"Then it must be happy.",0x8231),
        new(20.3f,23.5f,0,"One more cup?",0x6109),
        new(24.4f,27.7f,1,"Leave one on the step.",0x36ce)];
    private const float Period=31f;private const int W=360,H=228;
    private SubViewport _view=null!;private Camera3D _camera=null!;private TextureRect _screen=null!;private ShaderMaterial? _aperture;
    private FrongRigBank? _bank;private FrongRigInstance? _ground,_sun;
    private CylinderMesh? _shadowMesh; private StandardMaterial3D? _shadowInk; private MeshInstance3D _gShade=null!,_sShade=null!;
    private ArrayMesh? _stageMesh;private StandardMaterial3D? _stageInk;
    private Godot.Environment? _environment;
    private ColorRect _tail=null!;private PanelContainer _panel=null!;private Label _line=null!;
    private AudioStreamPlayer _voice=null!;private AudioStreamWav? _stream;
    // A retired stage may have one short CPU-only waveform finishing. Drop
    // any overlapping menu request rather than queueing work across lifetimes.
    private static int _synthesisActive;
    private static Task<byte[]>? TryNote(Guid id,uint note,string version)
    {
        if(Interlocked.CompareExchange(ref _synthesisActive,1,0)!=0)return null;
        return Task.Run(()=>{try{return VoiceSynth.SynthesizeWord(id,note,soundVersion:version);}finally{Interlocked.Exchange(ref _synthesisActive,0);}});
    }
    private Task<byte[]>? _synthesis;private (int Turn,int Generation,string Version) _requested;
    private int _turn=-1,_generation;private bool _blocked,_closing,_submittedPcm;
    private float _time,_debt;private string _version="1.0";private float _volume=.85f;private bool _still;
    public void Preferences(bool reduce,float volume,string version)
    {if(_volume!=volume||_version!=version||_still!=reduce){_generation++;CutVoice();}_still=reduce;_volume=Math.Clamp(volume,0,1);_version=version;if(IsNodeReady())Pose(false);}
    public override void _Ready()
    {
        Name="PorchGarden";MouseFilter=MouseFilterEnum.Ignore;TextureFilter=TextureFilterEnum.Nearest;SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _view=new SubViewport{Name="PorchStage",Size=new(W,H),OwnWorld3D=true,TransparentBg=true,
            HandleInputLocally=false,GuiDisableInput=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Once};
        AddChild(_view);
        var stage=new Node3D{Name="Diorama"};_view.AddChild(stage);
        (_stageMesh,_stageInk)=new IslandGeometry().Bake();
        stage.AddChild(new MeshInstance3D{Name="GardenAndCottage",Mesh=_stageMesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        _environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.ClearColor,AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new Color("#eee8cf"),AmbientLightEnergy=.88f};
        stage.AddChild(new WorldEnvironment{Environment=_environment});
        var key=new DirectionalLight3D{LightColor=new Color("#fff1d2"),LightEnergy=.77f,ShadowEnabled=false,RotationDegrees=new(-48,-34,0)};stage.AddChild(key);
        _camera=new Camera3D{Name="PostcardCamera",Projection=Camera3D.ProjectionType.Orthogonal,Size=7.8f,Near=.1f,Far=45,Current=true};
        stage.AddChild(_camera);_camera.Position=new(5.2f,7.15f,12.4f);_camera.LookAt(new(0,.60f,0));
        _bank=new FrongRigBank();_ground=_bank.Add(stage,GroundId,"ground");_sun=_bank.Add(stage,SunId,"sun");
        _shadowInk=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,AlbedoColor=new Color("#818d55")};
        _shadowMesh=new CylinderMesh{TopRadius=.38f,BottomRadius=.38f,Height=.006f,RadialSegments=12,Rings=0,Material=_shadowInk};
        MeshInstance3D Footprint(){var stamp=new MeshInstance3D{Mesh=_shadowMesh,Scale=new(1,1,.65f),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};stage.AddChild(stamp);return stamp;}
        _gShade=Footprint();_sShade=Footprint();
        _ground.Root.Name="Ground";_sun.Root.Name="Sun";_ground.Root.Scale=_sun.Root.Scale=Vector3.One*5.8f;
        _screen=new TextureRect{Name="NearestDisplay",Texture=_view.GetTexture(),MouseFilter=MouseFilterEnum.Ignore,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,TextureFilter=TextureFilterEnum.Nearest};
        _aperture=MenuDreamCloud.CreateAperture();_screen.Material=_aperture;AddChild(_screen);
        _tail=new ColorRect{Color=new Color(SkyPalette.Outline),Size=new(8,8),MouseFilter=MouseFilterEnum.Ignore};AddChild(_tail);
        _panel=new PanelContainer{Name="ScriptBubble",MouseFilter=MouseFilterEnum.Ignore};var box=GameUi.Surface(SkyPalette.Paper,7,0,true);box.BorderColor=new Color(SkyPalette.Outline);box.SetBorderWidthAll(3);box.ShadowSize=0;_panel.AddThemeStyleboxOverride("panel",box);AddChild(_panel);
        _line=GameUi.Label("",19,new Color(SkyPalette.Ink));_line.Name="AuthoredLine";_panel.AddChild(_line);
        _voice=new AudioStreamPlayer{Name="PorchMew",MaxPolyphony=1};AddChild(_voice);_voice.Finished+=CutVoice;
        Resized+=LayoutScreen;LayoutScreen();Pose(false);
    }
    private void LayoutScreen()
    {
        if(_screen==null)return;float fit=Math.Min(Size.X/W,Size.Y/H);var d=new Vector2(W,H)*fit;
        _screen.Size=d.Round();_screen.Position=((Size-_screen.Size)*.5f).Round();
        if(_aperture!=null)MenuDreamCloud.FitAperture(_aperture,new(_screen.Position,_screen.Size),Size);
    }
    private void CutVoice(){if(_voice!=null&&IsInstanceValid(_voice)){_voice.Stop();_voice.Stream=null;}_stream?.Dispose();_stream=null;}
    // A normal hub exit may occur between real audio-mixer callbacks. Stop
    // before SceneTree shutdown, never queue another note while closing, and
    // let the normal exit drain give the mixer its release callback.
    internal bool BeginExitSilence(){_closing=true;_generation++;CutVoice();return _submittedPcm;}
    internal void ResumeAfterExitError()=>_closing=false;
    public override void _Process(double delta)
    {
        if(_closing)return;
        bool blocked=GetLastExclusiveWindow()!=GetWindow()||!IsVisibleInTree();if(blocked){if(!_blocked){_blocked=true;_generation++;CutVoice();}return;}_blocked=false;
        _time=(_time+Math.Min((float)delta,.15f))%Period;
        if(_synthesis is {IsCompleted:true} job){
            _synthesis=null;
            if(job.IsCompletedSuccessfully&&_requested.Turn==_turn&&_requested.Generation==_generation&&_volume>0&&_requested.Version==_version)
            {
                CutVoice();_stream=new AudioStreamWav{Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=VoiceSynth.DefaultSampleRate,Stereo=false,Data=job.Result};
                _voice.Stream=_stream;_voice.VolumeDb=Mathf.LinearToDb(_volume*.28f);_submittedPcm=true;_voice.Play();
            }else if(job.IsFaulted)GD.PushWarning("Porch cue unavailable: "+job.Exception!.GetBaseException().Message);
        }
        // Render at at most 12 pose updates per second; a still menu redraws its
        // small SubViewport only when a speaker changes, never as an idle loop.
        _debt+=(float)delta;if(_debt<1f/12)return;_debt%=1f/12;Pose(true);
    }
    private void Pose(bool sound)
    {
        if(_ground==null||_sun==null)return;
        int next=-1;for(int i=0;i<Script.Length;i++){var cue=Script[i];if(_time>=cue.Start&&_time<cue.End){next=i;break;}}
        if(next==_turn&&_still&&sound)return;
        float t=_still?0:_time;float walk=0;
        if(t is >=8.1f and <10.0f)walk=Mathf.SmoothStep(0,1,(t-8.1f)/1.9f);
        else if(t is >=10f and <=27.8f)walk=1;
        else if(t>27.8f)walk=1-Mathf.SmoothStep(0,1,Math.Min(1,(t-27.8f)/2.2f));
        bool walking=walk is >.005f and <.995f;
        _ground.Root.Position=new(-.28f+.47f*walk,.032f,1.87f-.02f*walk);_sun.Root.Position=new(1.38f,.031f,1.35f);
        _gShade.Position=_ground.Root.Position+new Vector3(.075f,.001f,-.015f);_sShade.Position=_sun.Root.Position+new Vector3(.075f,.001f,-.015f);
        _ground.Root.RotationDegrees=new(0,walking&&t>27? -28:57,0);_sun.Root.RotationDegrees=new(0,-38,0);
        int who=next<0?-1:Script[next].Who;
        _ground.Show(new(walking?FrongPoseMode.Walk:who==0?FrongPoseMode.Talk:who==1?FrongPoseMode.Listen:FrongPoseMode.Idle,walk*16,t,_still,!_still&&t%4.1f>.0f&&t%4.1f<.12f));
        _sun.Show(new(who==1?FrongPoseMode.Talk:who==0?FrongPoseMode.Listen:FrongPoseMode.Idle,0,t+.65f,_still,!_still&&t%3.8f>.5f&&t%3.8f<.62f));
        if(next!=_turn){
            _turn=next;_generation++;CutVoice();
            if(next>=0){var c=Script[next];_line.Text=c.Text;_panel.ResetSize();
                if(sound&&_volume>0&&_synthesis==null){var id=c.Who==0?GroundId:SunId;var version=_version;_requested=(next,_generation,version);
                    _synthesis=TryNote(id,c.Note,version);}}
        }
        _panel.Visible=_tail.Visible=next>=0;
        if(next>=0){
            var head=(who==0?_ground:_sun).Anchor("head");var p=_screen.Position+_camera.UnprojectPosition(head+new Vector3(0,.22f,0))*(_screen.Size/new Vector2(W,H));
            // Avoid hiding the other actor's face. The small pointer sits on
            // the speaker's side of the bubble, not over the listening Frong.
            float bw=_panel.GetCombinedMinimumSize().X;_panel.Size=_panel.GetCombinedMinimumSize();
            _panel.Position=new Vector2(Mathf.Clamp(p.X-(who==0?bw*.84f:bw*.17f),2,Math.Max(2,Size.X-bw-2)),p.Y-_panel.Size.Y-13).Round();
            _tail.Position=new Vector2(Mathf.Clamp(p.X-3,_panel.Position.X+5,_panel.Position.X+bw-11),_panel.Position.Y+_panel.Size.Y-2).Round();
        }
        _view.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
    }
    public override void _ExitTree()
    {
        _generation++;_voice.Finished-=CutVoice;CutVoice();
        // Children have already exited: release immutable shared mesh handles
        // without freeing nodes while their owning viewport is being detached.
        _ground?.ReleaseAfterOwnerExit();_sun?.ReleaseAfterOwnerExit();_bank?.ReleaseAfterOwnerExit();_bank=null;
        if(_screen!=null){_screen.Texture=null;_screen.Material=null;}
        _aperture?.Dispose();_aperture=null;
        _shadowMesh?.Dispose();_shadowInk?.Dispose();
        _stageMesh?.Dispose();_stageInk?.Dispose();_environment?.Dispose();
    }
}

public partial class MenuIsland : Control
{
    private PorchGarden? _garden;private bool _ready,_reduce;private float _volume;private string _version="1.0";
    public void Preferences(bool reduce,float volume,string version){_reduce=reduce;_volume=volume;_version=version;_garden?.Preferences(reduce,volume,version);}
    internal async Task DrainForExitAsync()
    {
        if(_garden?.BeginExitSilence()!=true)return;
        // Renderer clocks can be accelerated, but Godot's audio server releases
        // playback on real mixer blocks. Only a stage that submitted PCM waits.
        double seconds=Math.Clamp(AudioServer.GetTimeToNextMix()+AudioServer.GetOutputLatency()+.08,.16,.35);
        await Task.Delay(TimeSpan.FromSeconds(seconds));
    }
    internal void ResumeAfterExitError()=>_garden?.ResumeAfterExitError();
    public override void _Ready(){_ready=true;MouseFilter=MouseFilterEnum.Ignore;AddChild(new MenuDreamCloud());VisibilityChanged+=Sync;Sync();}
    private void Sync()
    {
        if(!_ready||!IsInsideTree())return;
        if(IsVisibleInTree()){if(_garden==null){_garden=new PorchGarden();_garden.Preferences(_reduce,_volume,_version);AddChild(_garden);}}
        else if(_garden!=null){var old=_garden;_garden=null;RemoveChild(old);old.QueueFree();}
    }
    public override void _ExitTree(){_ready=false;VisibilityChanged-=Sync;}
}
