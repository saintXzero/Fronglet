using Fronglet.Audio;

internal static class ScreamChecks
{
    public static void Run(Action<bool,string> check)
    {
        Guid id=Guid.Parse("9e279ea3-519a-4e6d-b5d4-eac304f88b17");int rate=VoiceSynth.DefaultSampleRate;
        byte[] pcm=VoiceSynth.SynthesizeScream(id);double[] samples=Enumerable.Range(0,pcm.Length/2).Select(i=>BitConverter.ToInt16(pcm,i*2)/(double)short.MaxValue).ToArray();double duration=samples.Length/(double)rate;
        check(pcm.SequenceEqual(VoiceSynth.SynthesizeScream(id))&&!pcm.SequenceEqual(VoiceSynth.Synthesize(id,"A frightened cry!")),"fear scream is deterministic and distinct from sentence speech");
        check(duration is >=.7 and <=1.2&&samples.Max(Math.Abs) is >.2 and <=.461,"fear scream has bounded short duration and amplitude");
        check(samples[0]==0&&Math.Abs(samples[^1])<.001&&Math.Abs(samples.Average())<.01,"fear scream has click-free boundaries and negligible DC offset");
        check(!pcm.SequenceEqual(VoiceSynth.SynthesizeScream(Guid.Parse("1a1627c8-dc81-46cf-9755-f57fd371cc31"))),"fear scream retains distinct creature voice identities");
        var crossings=new List<double>();
        for(int i=1;i<samples.Length;i++)if(samples[i-1]<=0&&samples[i]>0)
        {double crossing=(i-1-samples[i-1]/(samples[i]-samples[i-1]))/rate;if(crossing>duration*.22&&crossing<duration*.72)crossings.Add(crossing);}
        var pitches=new List<(double Time,double Pitch)>();
        for(int i=5;i<crossings.Count;i++)pitches.Add(((crossings[i]+crossings[i-5])*.5,5/(crossings[i]-crossings[i-5])));
        double mean=pitches.Average(p=>p.Pitch);double bestHz=0,bestAmplitude=0;
        for(double hz=3;hz<=18;hz+=.05)
        {
            double cosine=0,sine=0;foreach(var pitch in pitches){double residual=pitch.Pitch-mean;cosine+=residual*Math.Cos(2*Math.PI*hz*pitch.Time);sine+=residual*Math.Sin(2*Math.PI*hz*pitch.Time);}
            double amplitude=2*Math.Sqrt(cosine*cosine+sine*sine)/pitches.Count;if(amplitude>bestAmplitude){bestAmplitude=amplitude;bestHz=hz;}
        }
        double excursion=(pitches.Max(p=>p.Pitch)-pitches.Min(p=>p.Pitch))/mean;
        check(mean>500&&bestHz is >=6.7 and <=11.3&&bestAmplitude/mean>.055&&excursion>.12,"fear scream PCM contains strong rapid pitch vibrato rather than volume wobble alone");
        Console.WriteLine($"SCREAM_AUDIO duration_s={duration:F3} carrier_hz={mean:F1} vibrato_hz={bestHz:F2} pitch_modulation={bestAmplitude/mean:P1} excursion={excursion:P1}");
        check(new[]{8000,48000}.All(r=>VoiceSynth.SynthesizeScream(id,r).Length is >0&&VoiceSynth.SynthesizeScream(id,r).Length<=r*2*1.2),"fear scream supports the existing PCM sample-rate range");
        bool invalid=false;try{VoiceSynth.SynthesizeScream(id,7999);}catch(ArgumentOutOfRangeException){invalid=true;}check(invalid,"fear scream rejects unsupported sample rates");
    }
}
