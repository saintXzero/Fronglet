using System.Collections.Concurrent;
using Fronglet.Audio;
using Fronglet.Inference;
using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public partial class ConversationPreviewPanel : VBoxContainer
{
    private sealed record Incoming(ChatPreviewMessage Message,TaskCompletionSource Done,CancellationToken Token);
    private readonly ConcurrentQueue<Incoming> _incoming=new();
    private readonly ConcurrentQueue<ModelLoadProgress> _progress=new();
    private Func<NewWorldDraft> _draft=null!;private CancellationToken _lifetime;
    private CancellationTokenSource? _stop;private Task? _runTask;private ConversationPreviewSession? _session;
    private VBoxContainer _chat=null!;private ScrollContainer _scroll=null!;private Label _status=null!;
    private OptionButton _soundVersion=null!;public Action<string>? SoundVersionChanged {get;set;}
    private CheckButton _keep=null!;private double _checkElapsed;
    private HSlider _participants=null!,_messages=null!;private CheckBox _sound=null!;private Button _start=null!,_cancel=null!,_retry=null!;
    private AudioStreamPlayer _voice=null!;private AudioStreamWav? _stream;private TaskCompletionSource? _voiceDone;private VocalLanguage _language=new(0);
    public Action<bool>? BusyChanged {get;set;}
    public bool Busy=>_runTask!=null||_session?.NeedsCleanup==true;
    internal string? LastSoundVersion {get;private set;}
    internal bool ModelsRetained=>_session?.ModelsLoaded==true;
    internal bool SoundPlaying=>IsInstanceValid(_voice)&&_voice.Playing;
    internal int ChatRows=>_chat.GetChildren().Count(c=>!c.HasMeta("summary"));
    internal int SummaryRows=>_chat.GetChildren().Count(c=>c.HasMeta("summary"));
    internal List<ChatPreviewMessage> Transcript {get;}=[];
    internal string StatusText=>_status.Text;
    internal ChatPreviewResult? LastResult {get;private set;}
    internal Func<ConversationPreviewSession> SessionFactory {get;set;}=()=>new();
    public void Initialize(Func<NewWorldDraft> draft,CancellationToken lifetime)
    {
        _draft=draft;_lifetime=lifetime;AddThemeConstantOverride("separation",8);
        var intro=GameUi.Label("Try the selected models and personalities in a text-only chat. No world is loaded or saved. Replies use up to 180 tokens and aim for three short sentences.",14,GameUi.Muted);intro.AutowrapMode=TextServer.AutowrapMode.WordSmart;AddChild(intro);
        _participants=Slider("Participants",2,16,2);_messages=Slider("Messages",1,40,12);
        var actions=new HBoxContainer();actions.AddThemeConstantOverride("separation",10);AddChild(actions);
        _start=GameUi.Button("Test conversation",Start,true);actions.AddChild(_start);_cancel=GameUi.Button("Stop",()=>{_stop?.Cancel();StopSound();_status.Text="Stopping and cleaning up. An active model load may need to finish first.";});_cancel.Disabled=true;actions.AddChild(_cancel);
        _sound=new CheckBox{Text="Sound",ButtonPressed=true};actions.AddChild(_sound);_sound.Toggled+=enabled=>{if(!enabled)StopSound();};
        _soundVersion=new OptionButton{Name="SpeechSystem"};_soundVersion.AddItem("Sound 1.0");_soundVersion.AddItem("Sound 2.0");_soundVersion.Select(_draft().Settings.VoiceSoundVersion=="2.0"?1:0);_soundVersion.ItemSelected+=index=>SoundVersionChanged?.Invoke(index==1?"2.0":"1.0");var soundOptions=new HBoxContainer();AddChild(soundOptions);soundOptions.AddChild(GameUi.Label("Speech system",13,GameUi.Muted));soundOptions.AddChild(_soundVersion);
        _retry=GameUi.Button("Retry cleanup",RetryCleanup);_retry.Visible=false;actions.AddChild(_retry);
        _keep=new CheckButton{Text="Keep models loaded",TooltipText="Load now and retain the selected models between tests. Changing models or leaving creation unloads owned models."};AddChild(_keep);_keep.Toggled+=enabled=>ManualModels(enabled);
        _status=GameUi.Label("Choose your settings, then start a conversation.",13,GameUi.Gold);_status.AutowrapMode=TextServer.AutowrapMode.WordSmart;AddChild(_status);
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,"#122e28");panel.SizeFlagsVertical=SizeFlags.ExpandFill;panel.CustomMinimumSize=new(0,80);AddChild(panel);
        _scroll=new ScrollContainer{HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,SizeFlagsVertical=SizeFlags.ExpandFill};panel.AddChild(_scroll);
        _chat=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};_chat.AddThemeConstantOverride("separation",12);_scroll.AddChild(_chat);
        _voice=new AudioStreamPlayer();AddChild(_voice);_voice.Finished+=()=>_voiceDone?.TrySetResult();
    }
    private HSlider Slider(string caption,int minimum,int maximum,int value)
    {
        var row=new HBoxContainer();row.AddChild(new Label{Text=caption,CustomMinimumSize=new(130,32),VerticalAlignment=VerticalAlignment.Center});AddChild(row);
        var slider=new HSlider{Name=caption,MinValue=minimum,MaxValue=maximum,Step=1,Value=value,CustomMinimumSize=new(120,32),SizeFlagsHorizontal=SizeFlags.ExpandFill};row.AddChild(slider);
        var label=GameUi.Label(value.ToString(),14);label.CustomMinimumSize=new(32,32);label.VerticalAlignment=VerticalAlignment.Center;row.AddChild(label);slider.ValueChanged+=v=>label.Text=((int)v).ToString();return slider;
    }
    public void RefreshLimits()
    {
        if(Busy)return;
        try{var d=_draft();_soundVersion.Select(d.Settings.VoiceSoundVersion=="2.0"?1:0);int maximum=ConversationPreviewSession.MaximumParticipants(d.Settings,d.Profiles);_participants.MaxValue=Math.Max(2,maximum);_start.Disabled=maximum<2;if(maximum<2)_status.Text="Enable at least two participants in the selected model setup.";}
        catch(Exception error){_status.Text=error.Message;_start.Disabled=true;}
    }
    private async void Start()
    {
        if(Busy)return;
        try
        {
            var draft=_draft();LastResult=null;Transcript.Clear();_session??=SessionFactory();_stop=CancellationTokenSource.CreateLinkedTokenSource(_lifetime);_stop.CancelAfter(TimeSpan.FromMinutes(20));
            foreach(var child in _chat.GetChildren()){_chat.RemoveChild(child);child.QueueFree();}_language=new(draft.Settings.Seed);StopSound();
            _status.Text=draft.Settings.Mode=="mock"?"Mock chat · no real models":"Connecting to the selected models…";
            SetBusy(true);
            _runTask=_session.RunAsync(draft.Settings,draft.Profiles,(int)_participants.Value,(int)_messages.Value,DeliverAsync,new Progress<ModelLoadProgress>(p=>_progress.Enqueue(p)),_stop.Token,_keep.ButtonPressed);
            var report=await (Task<ChatPreviewResult>)_runTask;LastResult=report;
            DrainEvents();PresentSummaries(report);_status.Text=$"{(report.Mock?"Mock · ":"")}{report.Accepted}/{report.Attempts} responses accepted · prompt {report.InputTokens?.ToString()??"unknown"} / output {report.OutputTokens?.ToString()??"unknown"} tokens";
        }
        catch(OperationCanceledException){if(IsInstanceValid(this))_status.Text="Conversation stopped.";}
        catch(Exception error){if(IsInstanceValid(this))_status.Text=error.Message;}
        finally
        {
            _runTask=null;_stop?.Dispose();_stop=null;StopSound();if(IsInstanceValid(this)){_keep.SetPressedNoSignal(_session?.ModelsLoaded==true);DrainEvents();SetBusy(false);if(_session?.NeedsCleanup==true)_status.Text="Cleanup needs attention. Retry before creating a world.";}
        }
    }
    private async Task DeliverAsync(ChatPreviewMessage message,CancellationToken token)
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);using var registration=token.Register(()=>done.TrySetCanceled(token));
        _incoming.Enqueue(new(message,done,token));await done.Task.ConfigureAwait(false);
    }
    public override void _Process(double delta)
    {
        DrainEvents();_checkElapsed+=delta;if(_checkElapsed<.35||Busy||_session?.ModelsLoaded!=true)return;_checkElapsed=0;
        bool changed;try{var d=_draft();changed=d.Settings.Mode=="mock"||!_session.MatchesModels(d.Profiles);}catch{changed=true;}
        if(changed){_keep.SetPressedNoSignal(false);ManualModels(false);}
    }
    private async void ManualModels(bool load)
    {
        if(Busy)return;
        try
        {
            _session??=SessionFactory();_stop=CancellationTokenSource.CreateLinkedTokenSource(_lifetime);SetBusy(true);
            var draft=load?_draft():null;if(load&&draft!.Settings.Mode=="mock")throw new InvalidOperationException("Mock mode does not load models.");
            _runTask=load?_session.LoadAsync(draft!.Profiles,new Progress<ModelLoadProgress>(p=>_progress.Enqueue(p)),_stop.Token):_session.CleanupAsync();
            await _runTask;_status.Text=load?"Models loaded. Tests will reuse these weights.":"Preview models released.";
        }
        catch(Exception error){_status.Text=error.Message;_keep.SetPressedNoSignal(false);}
        finally{_runTask=null;_stop?.Dispose();_stop=null;SetBusy(false);}
    }
    private void PresentSummaries(ChatPreviewResult report)
    {
        foreach(var summary in report.Summaries??[])
        {
            var card=GameUi.Panel(Vector2.Zero,Vector2.Zero,"#203d36");card.SetMeta("summary",true);_chat.AddChild(card);var box=new VBoxContainer();card.AddChild(box);
            box.AddChild(GameUi.Label(summary.Speaker.Name+" · personal summary",13,GameUi.Gold));
            var line=GameUi.Label(summary.Error==null?summary.Text:"Summary unavailable: "+summary.Error,14);line.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(line);
        }
        CallDeferred(nameof(ScrollToBottom));
    }
    private void DrainEvents()
    {
        while(_progress.TryDequeue(out var progress))if(_runTask!=null)_status.Text=progress.Message;
        while(_incoming.TryDequeue(out var incoming))Present(incoming);
    }
    private async void Present(Incoming incoming)
    {
        try
        {
            incoming.Token.ThrowIfCancellationRequested();var m=incoming.Message;Transcript.Add(m);
            bool follow=_scroll.ScrollVertical+_scroll.Size.Y>=_scroll.GetVScrollBar().MaxValue-28;
            var card=GameUi.Panel(Vector2.Zero,Vector2.Zero,m.Speaker.Species=="ground"?"#294b3b":"#344c36");_chat.AddChild(card);
            var lines=new VBoxContainer();lines.AddThemeConstantOverride("separation",5);card.AddChild(lines);lines.AddChild(GameUi.Label(m.Speaker.Name,13,GameUi.Gold));
            var text=GameUi.Label(m.Accepted?(m.Text.Length==0?"Left the conversation.":m.Text):"Reply rejected: "+m.Error,15);text.AutowrapMode=TextServer.AutowrapMode.WordSmart;lines.AddChild(text);
            if(follow)CallDeferred(nameof(ScrollToBottom));
            if(m.Accepted&&m.Text.Length>0&&_sound.ButtonPressed)
            {
                var words=_language.Encode(m.Text);string version=_draft().Settings.VoiceSoundVersion;LastSoundVersion=version;byte[] pcm=await Task.Run(()=>VoiceSynth.SynthesizeVocabulary(m.Speaker.Id,words,soundVersion:version).Pcm,incoming.Token);
                incoming.Token.ThrowIfCancellationRequested();
                if(_sound.ButtonPressed&&pcm.Length>0)
                {
                    StopSound();_stream=new AudioStreamWav{Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=VoiceSynth.DefaultSampleRate,Stereo=false,Data=pcm};_voice.Stream=_stream;
                    _voice.VolumeDb=Mathf.LinearToDb(Math.Max(.0001f,_draft().Settings.VoiceVolume));_voiceDone=new(TaskCreationOptions.RunContinuationsAsynchronously);
                    _voice.Play();await _voiceDone.Task.WaitAsync(TimeSpan.FromSeconds(pcm.Length/(2d*VoiceSynth.DefaultSampleRate)+2),incoming.Token);
                }
            }
            // Brief reading time when muted; synthesis/playback already paces voiced turns.
            else await Task.Delay(350,incoming.Token);
            incoming.Done.TrySetResult();
        }
        catch(OperationCanceledException){incoming.Done.TrySetCanceled(incoming.Token);}
        catch(Exception error){incoming.Done.TrySetException(error);}
    }
    private void ScrollToBottom()=>_scroll.ScrollVertical=(int)_scroll.GetVScrollBar().MaxValue;
    private void StopSound(){if(IsInstanceValid(_voice)){_voice.Stop();_voice.Stream=null;}_voiceDone?.TrySetResult();_stream?.Dispose();_stream=null;}
    private void SetBusy(bool busy)
    {
        bool blocked=busy||_session?.NeedsCleanup==true;_keep.Disabled=blocked;_start.Disabled=blocked;_cancel.Disabled=!busy;_participants.Editable=_messages.Editable=!blocked;_retry.Visible=!busy&&blocked;BusyChanged?.Invoke(blocked);
    }
    private async void RetryCleanup(){try{if(_session!=null)await _session.CleanupAsync();SetBusy(false);_status.Text="Cleanup complete.";}catch(Exception error){_status.Text=error.Message;}}
    public async Task StopAndDrainAsync()
    {
        _stop?.Cancel();StopSound();if(_runTask!=null)await _runTask.ContinueWith(_=>{});if(_session?.CleanupPending==true)await _session.CleanupAsync();
    }
    public override void _ExitTree(){_stop?.Cancel();StopSound();}
}
