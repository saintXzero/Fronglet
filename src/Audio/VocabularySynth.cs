using Fronglet.Simulation;
namespace Fronglet.Audio;

public static partial class VoiceSynth
{
    public const double MaximumVocabularyDurationSeconds=24;
    public sealed record SoundSpan(int WordId,uint Seed,int StartSample,int SampleCount);
    public sealed record VocabularyAudio(byte[] Pcm,IReadOnlyList<SoundSpan> Words);

    /// <summary>Every seed defines a distinct reusable mew motif. The speaker changes timbre, never the word's melodic identity.</summary>
    public static byte[] SynthesizeWord(Guid speaker,uint seed,int sampleRate=DefaultSampleRate)
    {
        if(sampleRate is <8000 or >48000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        var voice=TraitsFor(speaker);uint random=seed==0?1:seed;
        double Next(){random^=random<<13;random^=random>>17;random^=random<<5;return random/4294967296.0;}
        int shape=(int)(Next()*8),syllables=1+(int)(Next()*2);double duration=(.125+Next()*.105+syllables*.035)/voice.Tempo;
        double baseNote=(Next()*14-7),interval=(Next()*12-6),brightness=.74+Next()*.62,roundness=.65+Next()*.65,rasp=Next()*.055;
        double onset=220+Next()*390,middle=500+Next()*850,ending=260+Next()*540,second=1050+Next()*1400;
        int count=Math.Max(1,(int)(duration*sampleRate));var pcm=new byte[count*2];double phase=0;
        for(int i=0;i<count;i++)
        {
            double t=i/(double)Math.Max(1,count-1),seconds=i/(double)sampleRate;
            double curve=shape switch{0=>t,1=>1-t,2=>Math.Sin(Math.PI*t),3=>1-Math.Sin(Math.PI*t),4=>Smooth(t),5=>.5+.35*Math.Sin(Math.PI*2*t),6=>t<.5?.25:.75,_=>.5+.4*Math.Sin(Math.PI*3*t)};
            double semitones=baseNote+(curve-.5)*interval;
            double vibrato=1+voice.VibratoDepth*Math.Sin(Math.PI*2*voice.VibratoHz*seconds);
            double f0=voice.PitchHz*Math.Pow(2,semitones/12)*vibrato;phase+=Math.PI*2*f0/sampleRate;
            double opening=Smooth(Math.Clamp(t/.35,0,1)),closing=Smooth(Math.Clamp((t-.4)/.6,0,1));
            double f1=Lerp(Lerp(onset,middle,opening),ending,closing)*voice.FormantScale;
            double f2=Lerp(second,800+brightness*650,closing)*voice.FormantScale;
            double source=0;
            for(int harmonic=1;harmonic<=10;harmonic++)
            {
                double frequency=f0*harmonic;if(frequency>=sampleRate*.45)break;
                double resonance=.18+brightness*Bell(frequency,f1,210+roundness*90)+.64*Bell(frequency,f2,340)+.22*Bell(frequency,2800*voice.FormantScale,450);
                source+=resonance/Math.Pow(harmonic,1.2+roundness*.18)*Math.Sin(phase*harmonic+(harmonic%2)*.14);
            }
            double noise=(Next()*2-1)*(voice.Breathiness+rasp)*.14;
            double attack=Smooth(Math.Clamp(t/.09,0,1)),release=Smooth(Math.Clamp((1-t)/.16,0,1));
            double articulation=syllables==1?1:.78+.22*Math.Cos(Math.PI*4*t);
            double sample=Math.Tanh((source*.56+noise)*1.2)*.43*attack*release*articulation;
            short value=(short)Math.Round(Math.Clamp(sample,-.45,.45)*short.MaxValue);pcm[i*2]=(byte)value;pcm[i*2+1]=(byte)(value>>8);
        }
        return pcm;
    }
    /// <summary>Concatenation preserves each complete word waveform; punctuation adds only a pause.</summary>
    public static VocabularyAudio SynthesizeVocabulary(Guid speaker,IReadOnlyList<VocalToken> words,int sampleRate=DefaultSampleRate)
    {
        if(sampleRate is <8000 or >48000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if(words.Count>128)throw new ArgumentException("An utterance may contain at most 128 sound words.",nameof(words));
        using var stream=new MemoryStream();var spans=new List<SoundSpan>(words.Count);var cache=new Dictionary<uint,byte[]>();
        void Pause(double seconds){stream.Write(new byte[(int)(seconds*sampleRate)*2]);}
        Pause(.025);
        foreach(var word in words)
        {
            if(!cache.TryGetValue(word.Seed,out var sound)){sound=SynthesizeWord(speaker,word.Seed,sampleRate);cache[word.Seed]=sound;}
            if(stream.Length+sound.Length>MaximumVocabularyDurationSeconds*sampleRate*2)throw new ArgumentException("Utterance exceeds the bounded vocabulary playback duration.",nameof(words));
            spans.Add(new(word.Id,word.Seed,(int)stream.Length/2,sound.Length/2));stream.Write(sound);
            Pause(word.Boundary is '.' or '!' or '?'?.095:word.Boundary==','?.065:.025);
        }
        Pause(.035);return new(stream.ToArray(),spans);
    }
}
