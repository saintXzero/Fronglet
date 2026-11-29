using System.Collections.Concurrent;
using Godot;
using Fronglet.Simulation;

namespace Fronglet.Audio;

/// <summary>Bounded procedural voice mixer. Synthesis runs off the Godot thread.</summary>
public partial class FrongVoicePlayer : Node
{
    private enum VoiceKind{Speech,Scream}
    private sealed record ReadyVoice(byte[] Pcm, Vector2 Position, int Generation,VoiceKind Kind,Guid? MessageId);
    private readonly ConcurrentQueue<ReadyVoice> _ready = new();
    private readonly ConcurrentQueue<ReadyVoice> _screams = new();
    private readonly ConcurrentQueue<string> _errors = new();
    private readonly List<AudioStreamPlayer2D> _players = [];
    private readonly List<AudioStreamWav?> _streams = [];
    private readonly List<VoiceKind> _playingKinds=[];
    private readonly List<Guid?> _playingMessages=[];
    private readonly HashSet<Guid> _trackedSpeech=[];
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
    public int ActiveVoices => _players.Count(p => p.Playing);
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
        if (Volatile.Read(ref _pending) >= 8) { DroppedVoices++; return; }
        _lastUtterances[creatureId] = (sentence, now);
        Interlocked.Increment(ref _pending);
        var stableWords=words?.ToArray();
        _ = SynthesizeAsync(creatureId, sentence,VoiceKind.Speech, position, Volatile.Read(ref _generation),stableWords);
    }

    // All tracking methods are called on the Godot thread. Worker results carry
    // immutable IDs only, and never write simulation state.
    public void SayTracked(Guid messageId,Guid creatureId,string sentence,Vector2 position,IReadOnlyList<VocalToken> words)
    {
        if(_stopped||Volume<=0||string.IsNullOrWhiteSpace(sentence)||_trackedSpeech.Contains(messageId))return;
        if(Volatile.Read(ref _pending)>=8){DroppedVoices++;return;}
        _trackedSpeech.Add(messageId);Interlocked.Increment(ref _pending);
        _=SynthesizeAsync(creatureId,sentence,VoiceKind.Speech,position,Volatile.Read(ref _generation),words.ToArray(),messageId);
    }
    public bool IsTrackedSpeechPending(Guid id)=>_trackedSpeech.Contains(id);
    public void RetainTrackedSpeech(IEnumerable<Guid> liveIds)
    {
        var live=liveIds.ToHashSet();
        _trackedSpeech.RemoveWhere(id=>!live.Contains(id));
        for(int i=0;i<_players.Count;i++)if(_playingMessages[i] is {} id&&!live.Contains(id))
        {_players[i].Stop();ReleaseStream(i);}
    }
    public void SetPresentationPaused(bool paused)
    {
        if(_presentationPaused==paused)return;
        _presentationPaused=paused;
        foreach(var player in _players)player.StreamPaused=paused;
    }

    /// <summary>Queue one nonverbal fear cry for a validated awareness event. Shares the normal pool limits.</summary>
    public void Scream(Guid creatureId,Vector2 position)
    {
        if(_stopped||Volume<=0)return;ulong now=Time.GetTicksMsec();
        if(_lastScreams.TryGetValue(creatureId,out ulong previous)&&now-previous<1000)return;
        if(Volatile.Read(ref _pending)>=8){DroppedVoices++;return;}
        _lastScreams[creatureId]=now;Interlocked.Increment(ref _pending);
        _=SynthesizeAsync(creatureId,null,VoiceKind.Scream,position,Volatile.Read(ref _generation));
    }

    public void TestVoice(Vector2 position,IReadOnlyList<VocalToken>? words=null)
        => Say(Guid.Parse("9e279ea3-519a-4e6d-b5d4-eac304f88b17"), "Hello, friend! What have you found?", position,words??new VocalLanguage(0).Encode("Hello, friend! What have you found?"));

    private async Task SynthesizeAsync(Guid id, string? sentence,VoiceKind kind, Vector2 position, int generation,IReadOnlyList<VocalToken>? words=null,Guid? messageId=null)
    {
        try
        {
            byte[] pcm = await Task.Run(() => kind==VoiceKind.Scream?VoiceSynth.SynthesizeScream(id):words!=null?VoiceSynth.SynthesizeVocabulary(id,words).Pcm:VoiceSynth.Synthesize(id, sentence));
            if (!_stopped && generation == Volatile.Read(ref _generation))
            {var voice=new ReadyVoice(pcm,position,generation,kind,messageId);if(kind==VoiceKind.Scream)_screams.Enqueue(voice);else _ready.Enqueue(voice);}
            else Interlocked.Decrement(ref _pending);
        }
        catch (Exception e)
        {
            Interlocked.Decrement(ref _pending); if(messageId is {} failed)_failedSpeech.Enqueue(failed); _errors.Enqueue(e.Message);
        }
    }

    public override void _Process(double delta)
    {
        while (_errors.TryDequeue(out var message)) GD.PushWarning("Creature voice synthesis failed: " + message);
        while(_failedSpeech.TryDequeue(out var failed))_trackedSpeech.Remove(failed);
        if(_presentationPaused)return;
        int limit = Math.Min(MaxVoices, _players.Count);
        float gain = Volume * Math.Min(.65f, 1.6f / MaxVoices);
        float db = gain > .0001f ? Mathf.LinearToDb(gain) : -80;
        for (int i = 0; i < _players.Count; i++)
        {
            var player = _players[i];
            player.VolumeDb = db;
            if (i >= limit) { if (player.Playing) player.Stop(); ReleaseStream(i); continue; }
            // A local alarm may interrupt speech, but never opens an extra audio
            // channel or interrupts another fear cry. The common gain still applies.
            if(player.Playing&&!_screams.IsEmpty&&_playingKinds[i]!=VoiceKind.Scream)player.Stop();
            if (player.Playing) continue;
            ReleaseStream(i);
            if (!_screams.TryDequeue(out var voice)&&!_ready.TryDequeue(out voice)) continue;
            Interlocked.Decrement(ref _pending);
            if (voice.Generation != Volatile.Read(ref _generation)||voice.MessageId is {} stale&&!_trackedSpeech.Contains(stale)) continue;
            var stream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = VoiceSynth.DefaultSampleRate, Stereo = false, Data = voice.Pcm };
            _streams[i] = stream; player.Stream = stream;_playingKinds[i]=voice.Kind;_playingMessages[i]=voice.MessageId;
            player.Position = voice.Position; player.Play();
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
    }

    private void ReleaseStream(int index)
    {
        if(_playingMessages[index] is {} id)_trackedSpeech.Remove(id);
        _playingMessages[index]=null;
        if (_streams[index] is not { } stream) return;
        _players[index].Stream = null; _streams[index] = null; stream.Dispose();
    }

    public override void _ExitTree() { _stopped = true; StopAll(); }
}
