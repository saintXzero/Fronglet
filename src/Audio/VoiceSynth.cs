using System.Text;

namespace Fronglet.Audio;

/// <summary>
/// Original, deterministic creature-language synthesizer. Sentence rhythm shapes mews;
/// it does not speak, record, or send the human sentence to any speech service.
/// </summary>
public static partial class VoiceSynth
{
    public const int DefaultSampleRate = 22050;
    public const double MaximumDurationSeconds = 3;
    public sealed record VoiceTraits(double PitchHz, double FormantScale, double Tempo, double VibratoHz, double VibratoDepth, double Breathiness);

    public static VoiceTraits TraitsFor(Guid creatureId)
    {
        uint h = Hash(creatureId.ToByteArray());
        return new(285 + h % 210, .83 + ((h >> 9) % 38) / 100.0,
            .88 + ((h >> 16) % 28) / 100.0, 4.6 + ((h >> 21) % 28) / 10.0,
            .009 + ((h >> 4) % 12) / 1000.0, .018 + ((h >> 12) % 15) / 1000.0);
    }

    /// <summary>A short original nonverbal alarm cry, retaining the creature's voice identity.
    /// Strong fast pitch vibrato distinguishes panic from ordinary sentence-shaped meows.</summary>
    public static byte[] SynthesizeScream(Guid creatureId,int sampleRate=DefaultSampleRate)
    {
        if(sampleRate is <8000 or >48000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        var voice=TraitsFor(creatureId);uint identity=Hash(creatureId.ToByteArray());
        double duration=.82+(identity%23)/100.0,vibratoHz=7+(identity>>12)%41/10.0,depth=.08+(identity>>5)%31/1000.0;
        double pitch=voice.PitchHz*2.15,phase=0;
        int count=(int)(sampleRate*duration);var pcm=new byte[count*2];
        for(int i=0;i<count;i++)
        {
            double seconds=i/(double)sampleRate,t=i/(double)(count-1);
            double contour=.92+.23*Smooth(Math.Clamp(t/.18,0,1))-.18*Smooth(Math.Clamp((t-.80)/.20,0,1));
            double pitchWobble=1+depth*Math.Sin(2*Math.PI*vibratoHz*seconds);
            double f0=pitch*contour*pitchWobble;phase+=2*Math.PI*f0/sampleRate;
            // Fundamental-led harmonics keep the cry clear and expressive, rather
            // than a human scream sample or a high-amplitude noise burst.
            double source=Math.Sin(phase)+.16*Math.Sin(phase*2)+(f0*3<sampleRate*.45?.07*Math.Sin(phase*3):0);
            double attack=Smooth(Math.Clamp(seconds/.035,0,1));
            double release=Smooth(Math.Clamp((duration-seconds)/.16,0,1));
            double breath=.92+.08*Math.Sin(2*Math.PI*(voice.VibratoHz*1.8)*seconds);
            double sample=Math.Tanh(source*.95)*.46*attack*release*breath;
            short value=(short)Math.Round(Math.Clamp(sample,-.46,.46)*short.MaxValue);
            pcm[i*2]=(byte)(value&255);pcm[i*2+1]=(byte)((value>>8)&255);
        }
        return pcm;
    }

    /// <returns>Little-endian signed PCM16, mono. Empty speech produces silence.</returns>
    public static byte[] Synthesize(Guid creatureId, string? sentence, int sampleRate = DefaultSampleRate)
    {
        if (sampleRate is < 8000 or > 48000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if (string.IsNullOrWhiteSpace(sentence)) return new byte[(int)(.3 * sampleRate) * 2];
        sentence = sentence.Length > 240 ? sentence[..240] : sentence;
        var voice = TraitsFor(creatureId);
        uint seed = Hash(Encoding.UTF8.GetBytes(sentence));
        uint noise = seed ^ Hash(creatureId.ToByteArray());
        var words = SentenceRhythm(sentence);
        var samples = new List<double>(sampleRate * 3);
        double phase = 0;
        // A small silence pad and zero crossings at each syllable boundary prevent clicks.
        AppendSilence(samples, .025, sampleRate);
        for (int syllable = 0; syllable < words.Count && samples.Count < sampleRate * 2.88; syllable++)
        {
            var (length, punctuation, hash) = words[syllable];
            double duration = Math.Clamp((.19 + Math.Min(9, length) * .017 + (hash % 23) / 1000.0) / voice.Tempo, .21, .42);
            int count = Math.Min((int)(duration * sampleRate), (int)(2.88 * sampleRate) - samples.Count);
            double tune = Math.Pow(2, (((hash >> 5) % 9) - 4.0) / 12);
            double emotionalLift = punctuation == '?' ? 1.13 : punctuation == '!' ? 1.09 : 1;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / Math.Max(1, count - 1);
                double elapsed = (double)samples.Count / sampleRate;
                // Nasal onset -> bright 'ee' -> falling rounded 'ow'. This is a vowel
                // contour, not a phoneme-to-word speech renderer.
                double opening = Smooth(Math.Clamp(t / .26, 0, 1));
                double closing = Smooth(Math.Clamp((t - .30) / .70, 0, 1));
                double contour = Lerp(.77, 1.40, opening) * Lerp(1, .57, closing);
                if (punctuation == '?') contour *= 1 + .28 * t * t;
                double vibrato = 1 + voice.VibratoDepth * Math.Sin(2 * Math.PI * voice.VibratoHz * elapsed);
                double f0 = voice.PitchHz * tune * emotionalLift * contour * vibrato;
                phase += 2 * Math.PI * f0 / sampleRate;
                double f1 = Lerp(Lerp(430, 1050, opening), 390, closing) * voice.FormantScale;
                double f2 = Lerp(Lerp(1350, 2450, opening), 900, closing) * voice.FormantScale;
                double f3 = Lerp(3100, 2450, closing) * voice.FormantScale;
                double source = 0;
                for (int harmonic = 1; harmonic <= 12; harmonic++)
                {
                    double frequency = f0 * harmonic;
                    if (frequency >= sampleRate * .45) break;
                    double resonance = .24 + 1.15 * Bell(frequency, f1, 260)
                        + .65 * Bell(frequency, f2, 430) + .25 * Bell(frequency, f3, 550);
                    double amplitude = resonance / Math.Pow(harmonic, 1.32);
                    source += amplitude * Math.Sin(phase * harmonic + (harmonic % 2) * .15);
                }
                noise ^= noise << 13; noise ^= noise >> 17; noise ^= noise << 5;
                double hiss = (noise / (double)uint.MaxValue * 2 - 1) * voice.Breathiness * opening;
                double attack = Smooth(Math.Clamp(t / .08, 0, 1));
                double release = Smooth(Math.Clamp((1 - t) / .20, 0, 1));
                double envelope = attack * release * (.80 + .20 * Math.Sin(Math.PI * t));
                double purr = .94 + .06 * Math.Sin(2 * Math.PI * (19 + hash % 9) * elapsed);
                samples.Add(Math.Tanh((source * .40 + hiss) * 1.25) * .48 * envelope * purr);
            }
            AppendSilence(samples, punctuation is '.' or '!' or '?' ? .095 : .045 + hash % 28 / 1000.0, sampleRate);
        }
        AppendSilence(samples, .035, sampleRate);
        int sampleCount = Math.Min(samples.Count, (int)(MaximumDurationSeconds * sampleRate));
        double peak = samples.Take(sampleCount).Select(Math.Abs).DefaultIfEmpty(0).Max();
        double normalization = peak > .001 ? Math.Min(2, .42 / peak) : 1;
        var pcm = new byte[sampleCount * 2];
        for (int i = 0; i < sampleCount; i++)
        {
            // Bound the last few milliseconds even if the sentence reached its hard cap.
            double tail = Math.Min(1, (sampleCount - 1 - i) / (sampleRate * .012));
            short value = (short)Math.Round(Math.Clamp(samples[i] * normalization * Math.Max(0, tail), -.48, .48) * short.MaxValue);
            pcm[i * 2] = (byte)(value & 255); pcm[i * 2 + 1] = (byte)((value >> 8) & 255);
        }
        return pcm;
    }

    /// <summary>Creates a standard WAV file buffer suitable for previews or diagnostics.</summary>
    public static byte[] WaveFile(Guid creatureId, string sentence, int sampleRate = DefaultSampleRate)
        => WaveFile(Synthesize(creatureId, sentence, sampleRate), sampleRate);

    public static byte[] WaveFile(byte[] pcm16Mono, int sampleRate = DefaultSampleRate)
    {
        if (sampleRate is < 8000 or > 48000 || pcm16Mono.Length % 2 != 0) throw new ArgumentException("Expected mono PCM16 and a supported sample rate.");
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII, true);
        writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + pcm16Mono.Length);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
        writer.Write(sampleRate); writer.Write(sampleRate * 2); writer.Write((short)2); writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(pcm16Mono.Length); writer.Write(pcm16Mono);
        return stream.ToArray();
    }

    private static List<(int Length, char Punctuation, uint Hash)> SentenceRhythm(string sentence)
    {
        var parts = new List<(int, char, uint)>();
        var word = new StringBuilder();
        foreach (char c in sentence)
        {
            if (char.IsLetterOrDigit(c) || c == '\'') { word.Append(c); continue; }
            if (word.Length == 0) continue;
            parts.Add((word.Length, c is '.' or '?' or '!' ? c : ' ', Hash(Encoding.UTF8.GetBytes(word.ToString()))));
            word.Clear(); if (parts.Count >= 7) break;
        }
        if (word.Length > 0 && parts.Count < 7) parts.Add((word.Length, '.', Hash(Encoding.UTF8.GetBytes(word.ToString()))));
        if (parts.Count == 0) parts.Add((3, '?', Hash(Encoding.UTF8.GetBytes(sentence))));
        // Even a suffix past the bounded seven syllables influences the tune.
        uint sentenceHash = Hash(Encoding.UTF8.GetBytes(sentence));
        return parts.Select((part, i) => (part.Item1, part.Item2, part.Item3 ^ Rotate(sentenceHash, i * 4))).ToList();
    }
    private static uint Rotate(uint value, int count) => count == 0 ? value : (value << count) | (value >> (32 - count));
    private static uint Hash(byte[] data) { uint result = 2166136261; foreach (byte b in data) result = unchecked((result ^ b) * 16777619); return result; }
    private static double Bell(double frequency, double center, double width) => Math.Exp(-Math.Pow((frequency - center) / width, 2));
    private static double Smooth(double x) => x * x * (3 - 2 * x);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static void AppendSilence(List<double> samples, double seconds, int rate)
    {
        int count = Math.Min((int)(seconds * rate), Math.Max(0, (int)(MaximumDurationSeconds * rate) - samples.Count));
        for (int i = 0; i < count; i++) samples.Add(0);
    }
}
