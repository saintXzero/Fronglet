using System.Collections.Concurrent;
using Godot;
using Fronglet.Simulation;

namespace Fronglet.Audio;

/// <summary>Bounded procedural voice mixer. Synthesis runs off the Godot thread.</summary>
public partial class FrongVoicePlayer : Node
{
    private enum VoiceKind{Speech,Scream,Preview}
    private sealed record ReadyVoice(byte[] Pcm, Vector2 Position, int Generation,VoiceKind Kind,Guid? MessageId);
    private readonly ConcurrentQueue<ReadyVoice> _ready = new();
    private readonly ConcurrentQueue<ReadyVoice> _screams = new();
    private readonly ConcurrentQueue<ReadyVoice> _previews = new();
    private readonly ConcurrentQueue<string> _errors = new();
    private readonly List<AudioStreamPlayer2D> _players = [];
    private readonly List<AudioStreamWav?> _streams = [];
    private readonly List<VoiceKind> _playingKinds=[];
    private readonly List<Guid?> _playingMessages=[];
    private readonly Dictionary<Guid,SpeechPlayback> _trackedSpeech=[];
    private readonly ConcurrentQueue<Guid> _failedSpeech=new();
    private bool _presentationPaused;
    private readonly Dictionary<Guid, (string Sentence, ulong At)> _lastUtterances = [];
    private readonly Dictionary<Guid,ulong> _lastScreams=[];
    private int _pending;
    private int _generation;
    private volatile bool _stopped;
    private float _volume = .85f;
    private int _maxVoices = 6;

    /// <summary>Maximum simultaneous audible voices, 1–8.</summary>
    public int MaxVoices { get => _maxVoices; set => _maxVoices = Math.Clamp(value, 1, 8); }
    /// <summary>Master creature-voice volume, 0–1. No OS mixer settings are changed.</summary>
    public float Volume { get => _volume; set => _volume = float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0; }
    public string SoundVersion {get;set;}=VoiceSynth.SimpleSound;
    public int ActiveVoices => _players.Count(p => p.Playing);
    public int ActiveWorldAudibleVoices => Enumerable.Range(0,_players.Count).Count(i=>_playingKinds[i]!=VoiceKind.Preview&&_players[i].Playing&&!_players[i].StreamPaused);
    public int ActivePreviewVoices => Enumerable.Range(0,_players.Count).Count(i=>_playingKinds[i]==VoiceKind.Preview&&_players[i].Playing);
    public int PendingVoices => Volatile.Read(ref _pending);
    public int DroppedVoices { get; private set; }

    public override void _Ready()
    {
        for (int i = 0; i < 8; i++)
        {
            var player = new AudioStreamPlayer2D { MaxDistance = 1400, Attenuation = 1.2f, PanningStrength = .7f };
            AddChild(player); _players.Add(player); _streams.Add(null);_playingKinds.Add(VoiceKind.Speech);_playingMessages.Add(null);
        }
    }

    /// <summary>Call once when a validated speech event occurs, using projected world coordinates.</summary>
    public void Say(Guid creatureId, string? sentence, Vector2 position,IReadOnlyList<VocalToken>? words=null)
    {
        if (_stopped || string.IsNullOrWhiteSpace(sentence) || Volume <= 0) return;
        ulong now = Time.GetTicksMsec();
        if (_lastUtterances.TryGetValue(creatureId, out var previous) && previous.Sentence == sentence && now - previous.At < 700) return;
        if (Volatile.Read(ref _pending) >= 7) { DroppedVoices++; return; }
        _lastUtterances[creatureId] = (sentence, now);
        Interlocked.Increment(ref _pending);
        var stableWords=words?.ToArray();
        _ = SynthesizeAsync(creatureId, sentence,VoiceKind.Speech, position, Volatile.Read(ref _generation),stableWords);
    }

    // All tracking methods are called on the Godot thread. Worker results carry
    // immutable IDs only, and never write simulation state.
    public void SayTracked(Guid messageId,Guid creatureId,string sentence,Vector2 position,IReadOnlyList<VocalToken> words)
    {
        if(_trackedSpeech.ContainsKey(messageId))return;
        if(_stopped||string.IsNullOrWhiteSpace(sentence)){_trackedSpeech[messageId]=SpeechPlayback.Interrupted;return;}
        if(Volume<=0||Volatile.Read(ref _pending)>=7){_trackedSpeech[messageId]=SpeechPlayback.Virtual;if(Volume>0)DroppedVoices++;return;}
        _trackedSpeech.Add(messageId,SpeechPlayback.Pending);Interlocked.Increment(ref _pending);
        _=SynthesizeAsync(creatureId,sentence,VoiceKind.Speech,position,Volatile.Read(ref _generation),words.ToArray(),messageId);
    }
    public SpeechPlayback TrackedSpeechState(Guid id)=>_trackedSpeech.GetValueOrDefault(id,SpeechPlayback.Interrupted);
    public bool IsTrackedSpeechPending(Guid id)=>TrackedSpeechState(id)==SpeechPlayback.Pending;
    public void RetainTrackedSpeech(IEnumerable<Guid> liveIds)
    {
        var live=liveIds.ToHashSet();
        foreach(var id in _trackedSpeech.Keys.Where(id=>!live.Contains(id)).ToArray())_trackedSpeech.Remove(id);
        for(int i=0;i<_players.Count;i++)if(_playingMessages[i] is {} id&&!live.Contains(id))
        {_players[i].Stop();ReleaseStream(i);}
    }
    public void SetPresentationPaused(bool paused)
    {
        if(_presentationPaused==paused)return;
        _presentationPaused=paused;
        for(int i=0;i<_players.Count;i++)_players[i].StreamPaused=paused&&_playingKinds[i]!=VoiceKind.Preview;
    }

    /// <summary>Queue one nonverbal fear cry for a validated awareness event. Shares the normal pool limits.</summary>
    public void Scream(Guid creatureId,Vector2 position)
    {
        if(_stopped||Volume<=0)return;ulong now=Time.GetTicksMsec();
        if(_lastScreams.TryGetValue(creatureId,out ulong previous)&&now-previous<1000)return;
        if(Volatile.Read(ref _pending)>=7){DroppedVoices++;return;}
        _lastScreams[creatureId]=now;Interlocked.Increment(ref _pending);
        _=SynthesizeAsync(creatureId,null,VoiceKind.Scream,position,Volatile.Read(ref _generation));
    }

    public void TestVoice(Vector2 position,IReadOnlyList<VocalToken>? words=null,string? soundVersion=null)
    {
        if(_stopped||Volume<=0||Volatile.Read(ref _pending)>=8)return;
        const string text="Hello, friend! What have you found?";
        Interlocked.Increment(ref _pending);
        _=SynthesizeAsync(Guid.Parse("9e279ea3-519a-4e6d-b5d4-eac304f88b17"),text,VoiceKind.Preview,position,Volatile.Read(ref _generation),(words??new VocalLanguage(0).Encode(text)).ToArray(),soundVersion:soundVersion);
    }

    private async Task SynthesizeAsync(Guid id, string? sentence,VoiceKind kind, Vector2 position, int generation,IReadOnlyList<VocalToken>? words=null,Guid? messageId=null,string? soundVersion=null)
    {
        string version=soundVersion??SoundVersion;
        try
        {
            byte[] pcm = await Task.Run(() => kind==VoiceKind.Scream?VoiceSynth.SynthesizeScream(id):words!=null?VoiceSynth.SynthesizeVocabulary(id,words,soundVersion:version).Pcm:VoiceSynth.Synthesize(id, sentence));
            if (!_stopped && generation == Volatile.Read(ref _generation))
            {var voice=new ReadyVoice(pcm,position,generation,kind,messageId);if(kind==VoiceKind.Scream)_screams.Enqueue(voice);else if(kind==VoiceKind.Preview)_previews.Enqueue(voice);else _ready.Enqueue(voice);}
            else Interlocked.Decrement(ref _pending);
        }
        catch (Exception e)
        {
            Interlocked.Decrement(ref _pending); if(messageId is {} failed&&generation==Volatile.Read(ref _generation))_failedSpeech.Enqueue(failed); _errors.Enqueue(e.Message);
        }
    }

    public override void _Process(double delta)
    {
        while (_errors.TryDequeue(out var message)) GD.PushWarning("Creature voice synthesis failed: " + message);
        while(_failedSpeech.TryDequeue(out var failed))if(_trackedSpeech.ContainsKey(failed))_trackedSpeech[failed]=SpeechPlayback.Virtual;
        int limit = Math.Min(MaxVoices, _players.Count);
        float gain = Volume * Math.Min(.65f, 1.6f / MaxVoices);
        float db = gain > .0001f ? Mathf.LinearToDb(gain) : -80;
        for (int i = 0; i < _players.Count; i++)
        {
            var player = _players[i];
            player.VolumeDb = db;
            if(i>=limit){if(player.Playing)player.Stop();ReleaseStream(i,SpeechPlayback.Interrupted);continue;}
            // A preview can take one paused world slot if the shared pool is full.
            // Interrupted real speech must never be treated as completely heard.
            bool Occupied(int slot)=>_players[slot].Playing||(_players[slot].StreamPaused&&_streams[slot]!=null);
            bool previewNeedsSlot=_presentationPaused&&!_previews.IsEmpty&&Enumerable.Range(0,limit).All(Occupied)&&_playingKinds[i]!=VoiceKind.Preview;
            if(Occupied(i)&&(previewNeedsSlot||(!_presentationPaused&&!_screams.IsEmpty&&_playingKinds[i]==VoiceKind.Speech)))
            {player.Stop();ReleaseStream(i,SpeechPlayback.Interrupted);}
            if(Occupied(i))continue;
            ReleaseStream(i,SpeechPlayback.Completed);
            ReadyVoice? voice;
            if(!_previews.TryDequeue(out voice))
            {
                if(_presentationPaused)continue;
                if(!_screams.TryDequeue(out voice)&&!_ready.TryDequeue(out voice))continue;
            }
            Interlocked.Decrement(ref _pending);
            if(voice==null)continue;
            if(voice.Generation!=Volatile.Read(ref _generation)||voice.MessageId is {} stale&&TrackedSpeechState(stale)!=SpeechPlayback.Pending)continue;
            if(Volume<=0){if(voice.MessageId is {} muted)_trackedSpeech[muted]=SpeechPlayback.Virtual;continue;}
            var stream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = VoiceSynth.DefaultSampleRate, Stereo = false, Data = voice.Pcm };
            _streams[i] = stream; player.Stream = stream;_playingKinds[i]=voice.Kind;_playingMessages[i]=voice.MessageId;
            player.Position = voice.Position;player.StreamPaused=false;player.Play();
        }
    }

    public void StopAll()
    {
        Interlocked.Increment(ref _generation);
        _lastUtterances.Clear();
        _lastScreams.Clear();
        _trackedSpeech.Clear();
        while(_failedSpeech.TryDequeue(out _)){}
        for (int i = 0; i < _players.Count; i++) { _players[i].Stop(); ReleaseStream(i); }
        while (_ready.TryDequeue(out _)) Interlocked.Decrement(ref _pending);
        while (_screams.TryDequeue(out _)) Interlocked.Decrement(ref _pending);
        while (_previews.TryDequeue(out _)) Interlocked.Decrement(ref _pending);
    }

    private void ReleaseStream(int index,SpeechPlayback outcome=SpeechPlayback.Interrupted)
    {
        if(_playingMessages[index] is {} id&&_trackedSpeech.ContainsKey(id))_trackedSpeech[id]=outcome;
        _playingMessages[index]=null;
        if (_streams[index] is not { } stream) return;
        _players[index].Stream = null; _streams[index] = null; stream.Dispose();
    }

    public override void _ExitTree() { _stopped = true; StopAll(); }
}
