using System.Collections.Concurrent;
using Godot;

namespace Fronglet.Audio;

/// <summary>Bounded procedural voice mixer. Synthesis runs off the Godot thread.</summary>
public partial class FrongVoicePlayer : Node
{
    private sealed record ReadyVoice(byte[] Pcm, Vector2 Position, int Generation);
    private readonly ConcurrentQueue<ReadyVoice> _ready = new();
    private readonly ConcurrentQueue<string> _errors = new();
    private readonly List<AudioStreamPlayer2D> _players = [];
    private readonly List<AudioStreamWav?> _streams = [];
    private readonly Dictionary<Guid, (string Sentence, ulong At)> _lastUtterances = [];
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
            AddChild(player); _players.Add(player); _streams.Add(null);
        }
    }

    /// <summary>Call once when a validated speech event occurs, using projected world coordinates.</summary>
    public void Say(Guid creatureId, string? sentence, Vector2 position)
    {
        if (_stopped || string.IsNullOrWhiteSpace(sentence) || Volume <= 0) return;
        ulong now = Time.GetTicksMsec();
        if (_lastUtterances.TryGetValue(creatureId, out var previous) && previous.Sentence == sentence && now - previous.At < 700) return;
        if (Volatile.Read(ref _pending) >= 8) { DroppedVoices++; return; }
        _lastUtterances[creatureId] = (sentence, now);
        Interlocked.Increment(ref _pending);
        _ = SynthesizeAsync(creatureId, sentence, position, Volatile.Read(ref _generation));
    }

    public void TestVoice(Vector2 position)
        => Say(Guid.Parse("9e279ea3-519a-4e6d-b5d4-eac304f88b17"), "Hello, friend! What have you found?", position);

    private async Task SynthesizeAsync(Guid id, string sentence, Vector2 position, int generation)
    {
        try
        {
            byte[] pcm = await Task.Run(() => VoiceSynth.Synthesize(id, sentence));
            if (!_stopped && generation == Volatile.Read(ref _generation)) _ready.Enqueue(new(pcm, position, generation));
            else Interlocked.Decrement(ref _pending);
        }
        catch (Exception e)
        {
            Interlocked.Decrement(ref _pending); _errors.Enqueue(e.Message);
        }
    }

    public override void _Process(double delta)
    {
        while (_errors.TryDequeue(out var message)) GD.PushWarning("Creature voice synthesis failed: " + message);
        int limit = Math.Min(MaxVoices, _players.Count);
        float gain = Volume * Math.Min(.65f, 1.6f / MaxVoices);
        float db = gain > .0001f ? Mathf.LinearToDb(gain) : -80;
        for (int i = 0; i < _players.Count; i++)
        {
            var player = _players[i];
            player.VolumeDb = db;
            if (i >= limit) { if (player.Playing) player.Stop(); ReleaseStream(i); continue; }
            if (player.Playing) continue;
            ReleaseStream(i);
            if (!_ready.TryDequeue(out var voice)) continue;
            Interlocked.Decrement(ref _pending);
            if (voice.Generation != Volatile.Read(ref _generation)) continue;
            var stream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = VoiceSynth.DefaultSampleRate, Stereo = false, Data = voice.Pcm };
            _streams[i] = stream; player.Stream = stream;
            player.Position = voice.Position; player.Play();
        }
    }

    public void StopAll()
    {
        Interlocked.Increment(ref _generation);
        _lastUtterances.Clear();
        for (int i = 0; i < _players.Count; i++) { _players[i].Stop(); ReleaseStream(i); }
        while (_ready.TryDequeue(out _)) Interlocked.Decrement(ref _pending);
    }

    private void ReleaseStream(int index)
    {
        if (_streams[index] is not { } stream) return;
        _players[index].Stream = null; _streams[index] = null; stream.Dispose();
    }

    public override void _ExitTree() { _stopped = true; StopAll(); }
}
