using Fronglet.Simulation;
namespace Fronglet.Audio;

public static partial class VoiceSynth
{
    public const double MaximumVocabularyDurationSeconds=24;
    public const string SimpleSound="1.0",AdvancedSound="2.0";
    public static void ValidateSoundVersion(string version){if(version is not(SimpleSound or AdvancedSound))throw new ArgumentException("Choose Sound 1.0 or Sound 2.0.",nameof(version));}
    public sealed record SoundSpan(int WordId,uint Seed,int StartSample,int SampleCount);
    public sealed record VocabularyAudio(byte[] Pcm,IReadOnlyList<SoundSpan> Words);

    /// <summary>Every seed defines a distinct reusable mew motif. The speaker changes timbre, never the word's melodic identity.</summary>
    public static byte[] SynthesizeWord(Guid speaker,uint seed,int sampleRate=DefaultSampleRate,string soundVersion=SimpleSound)=>RenderWord(speaker,seed,sampleRate,soundVersion,' ',false);
    private static byte[] RenderWord(Guid speaker,uint seed,int sampleRate,string soundVersion,char expression,bool terminal)
    {
        ValidateSoundVersion(soundVersion);bool advanced=soundVersion==AdvancedSound;
        if(sampleRate is <8000 or >48000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        var voice=TraitsFor(speaker);uint random=seed==0?1:seed;
        double Next(){random^=random<<13;random^=random>>17;random^=random<<5;return random/4294967296.0;}
        int shape=(int)(Next()*(advanced?16:8)),syllables=1+(int)(Next()*(advanced?3:2));double duration=(.125+Next()*.105+syllables*.035)/voice.Tempo;
        double baseNote=(Next()*14-7),interval=(Next()*12-6),brightness=.74+Next()*.62,roundness=.65+Next()*.65,rasp=Next()*.055;
        double onset=220+Next()*390,middle=500+Next()*850,ending=260+Next()*540,second=1050+Next()*1400;
        double ornament=advanced?Next()*Math.PI*2:0,texture=advanced?.12+Next()*.16:0;
        int count=Math.Max(1,(int)(duration*sampleRate));var pcm=new byte[count*2];double phase=0;
        for(int i=0;i<count;i++)
        {
            double t=i/(double)Math.Max(1,count-1),seconds=i/(double)sampleRate;
            double curve=shape switch{0=>t,1=>1-t,2=>Math.Sin(Math.PI*t),3=>1-Math.Sin(Math.PI*t),4=>Smooth(t),5=>.5+.35*Math.Sin(Math.PI*2*t),6=>t<.5?.25:.75,7=>.5+.4*Math.Sin(Math.PI*3*t),8=>Math.Sqrt(t),9=>t*t,10=>.5+.4*Math.Sin(Math.PI*4*t),11=>Math.Abs(2*t-1),12=>1-Math.Abs(2*t-1),13=>Smooth(t)*Smooth(t),14=>.5+.3*Math.Sin(Math.PI*2*t+ornament),_=>t+.12*Math.Sin(Math.PI*6*t)};
            double semitones=baseNote+(curve-.5)*interval;
            double vibrato=1+voice.VibratoDepth*(advanced?1.3:1)*Math.Sin(Math.PI*2*voice.VibratoHz*seconds);
            double questioning=expression=='?'&&terminal?1+.34*Smooth(Math.Clamp((t-.25)/.75,0,1)):1;
            double flourish=advanced?1+.018*Math.Sin(2*Math.PI*11*seconds+ornament)*Math.Sin(Math.PI*t):1;
            double f0=voice.PitchHz*Math.Pow(2,semitones/12)*vibrato*questioning*flourish;phase+=Math.PI*2*f0/sampleRate;
            double opening=Smooth(Math.Clamp(t/.35,0,1)),closing=Smooth(Math.Clamp((t-.4)/.6,0,1));
            double f1=Lerp(Lerp(onset,middle,opening),ending,closing)*voice.FormantScale;
            double f2=Lerp(second,800+brightness*650,closing)*voice.FormantScale;
            double source=0;
            for(int harmonic=1;harmonic<=(advanced?14:10);harmonic++)
            {
                double frequency=f0*harmonic;if(frequency>=sampleRate*.45)break;
                double resonance=.18+brightness*Bell(frequency,f1,210+roundness*90)+.64*Bell(frequency,f2,340)+.22*Bell(frequency,2800*voice.FormantScale,450);
                source+=resonance/Math.Pow(harmonic,1.2+roundness*.18)*Math.Sin(phase*harmonic+(harmonic%2)*.14);
            }
            double noise=(Next()*2-1)*(voice.Breathiness+rasp)*.14;
            double attack=Smooth(Math.Clamp(t/.09,0,1)),release=Smooth(Math.Clamp((1-t)/.16,0,1));
            double articulation=syllables==1?1:.78+.22*Math.Cos(Math.PI*4*t);
            if(advanced)articulation*=1-texture+texture*Math.Cos(Math.PI*2*syllables*t+ornament)*Math.Cos(Math.PI*2*syllables*t+ornament);
            double sample=Math.Tanh((source*.56+noise)*1.2)*.43*attack*release*articulation*(expression=='!'?1.22:1);
            short value=(short)Math.Round(Math.Clamp(sample,-.60,.60)*short.MaxValue);pcm[i*2]=(byte)value;pcm[i*2+1]=(byte)(value>>8);
        }
        return pcm;
    }
    /// <summary>Stable word motifs with sentence emphasis and a rising question ending. Vocabulary IDs and seeds never change.</summary>
    public static VocabularyAudio SynthesizeVocabulary(Guid speaker,IReadOnlyList<VocalToken> words,int sampleRate=DefaultSampleRate,string soundVersion=SimpleSound)
    {
        if(sampleRate is <8000 or >48000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        ValidateSoundVersion(soundVersion);
        if(words.Count>128)throw new ArgumentException("An utterance may contain at most 128 sound words.",nameof(words));
        using var stream=new MemoryStream();var spans=new List<SoundSpan>(words.Count);var cache=new Dictionary<(uint Seed,char Expression,bool Terminal),byte[]>();
        var expressions=new char[words.Count];char ending=' ';for(int i=words.Count-1;i>=0;i--){if(words[i].Boundary is '.' or '!' or '?')ending=words[i].Boundary;expressions[i]=ending;}
        void Pause(double seconds){stream.Write(new byte[(int)(seconds*sampleRate)*2]);}
        Pause(.025);
        for(int index=0;index<words.Count;index++)
        {
            var word=words[index];char expression=expressions[index] is '!' or '?'?expressions[index]:' ';
            bool terminal=word.Boundary=='?';var key=(word.Seed,expression,terminal);
            if(!cache.TryGetValue(key,out var sound)){sound=RenderWord(speaker,word.Seed,sampleRate,soundVersion,expression,terminal);cache[key]=sound;}
            if(stream.Length+sound.Length>MaximumVocabularyDurationSeconds*sampleRate*2)throw new ArgumentException("Utterance exceeds the bounded vocabulary playback duration.",nameof(words));
            spans.Add(new(word.Id,word.Seed,(int)stream.Length/2,sound.Length/2));stream.Write(sound);
            Pause(word.Boundary is '.' or '!' or '?'?.095:word.Boundary==','?.065:.025);
        }
        Pause(.035);return new(stream.ToArray(),spans);
    }
}
