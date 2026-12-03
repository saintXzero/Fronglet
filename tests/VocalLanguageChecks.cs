using System.Text.Json;
using Fronglet.Audio;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;

internal static class VocalLanguageChecks
{
    public static void Run(Action<bool,string> check)
    {
        var book=new VocalLanguage(4317);var first=book.Encode("Hello friend come see this tree.");
        check(first.Select(w=>w.Id).SequenceEqual(new[]{1,2,3,4,5,6})&&first.Select(w=>w.Seed).Distinct().Count()==6,"first six distinct words receive consecutive IDs and unique sound seeds");
        var repeat=book.Encode("FRIEND, hello! Friend?");
        check(repeat.Select(w=>w.Id).SequenceEqual(new[]{2,1,2})&&book.Count==6&&repeat[0].Seed==first[1].Seed,"repeated words reuse their dictionary identity across case, punctuation and sentences");
        var unicode=book.Encode("We're Bii-kru-pi. WE’RE BII-KRU-PI!");
        check(unicode.Count==4&&unicode[0].Id==unicode[2].Id&&unicode[1].Id==unicode[3].Id,"apostrophes and compound names normalize without splitting a known word");
        check(new VocalLanguage(4317).Encode("Hello friend come see this tree.").Select(w=>w.Seed).SequenceEqual(first.Select(w=>w.Seed))&&!new VocalLanguage(1).Encode("Hello friend come see this tree.").Select(w=>w.Seed).SequenceEqual(first.Select(w=>w.Seed)),"world seed reproduces a vocabulary while another world can have another language");
        var snapshot=book.Capture();var restored=new VocalLanguage(4317);restored.Restore(JsonSerializer.Deserialize<VocalLanguageSnapshot>(JsonSerializer.Serialize(snapshot)));
        check(restored.Encode("friend")[0].Seed==first[1].Seed&&restored.Encode("tomorrow")[0].Id==snapshot.NextId,"serialized vocabulary preserves old sounds and continues its next ID");
        bool rejected=false;try{restored.Restore(snapshot with{NextId=1});}catch(InvalidDataException){rejected=true;}
        check(rejected&&restored.Encode("friend")[0].Seed==first[1].Seed,"invalid vocabulary restore is rejected before replacing a valid dictionary");
        rejected=false;try{VocalLanguage.Validate(snapshot with{Words=snapshot.Words.Select((w,i)=>i==1?w with{Seed=first[0].Seed}:w).ToList()});}catch(InvalidDataException){rejected=true;}
        check(rejected,"saved sound seeds cannot alias two different word IDs");
        Guid speaker=Guid.Parse("2a2dd87b-39ef-4b41-a3f0-caa1b9832751");var sound=VoiceSynth.SynthesizeVocabulary(speaker,first);var later=VoiceSynth.SynthesizeVocabulary(speaker,book.Encode("tree hello friend tree."));
        byte[] Segment(VoiceSynth.VocabularyAudio audio,int index){var span=audio.Words[index];return audio.Pcm.AsSpan(span.StartSample*2,span.SampleCount*2).ToArray();}
        check(Segment(sound,0).SequenceEqual(Segment(later,1))&&Segment(later,0).SequenceEqual(Segment(later,3)),"each word waveform is identical in different sentence positions and repeats");
        check(!Segment(sound,0).SequenceEqual(Segment(sound,1))&&!VoiceSynth.SynthesizeWord(speaker,first[0].Seed).SequenceEqual(VoiceSynth.SynthesizeWord(Guid.NewGuid(),first[0].Seed)),"word seeds create distinct motifs while speakers keep their own timbre");
        var twelve=book.Encode("one two three four five six seven eight nine ten eleven twelve");var twelveSound=VoiceSynth.SynthesizeVocabulary(speaker,twelve);
        check(twelveSound.Words.Count==12&&twelveSound.Words.Last().StartSample+twelveSound.Words.Last().SampleCount<=twelveSound.Pcm.Length/2,"all twelve words are voiced without the old seven-syllable truncation");
        var variants=Enumerable.Range(1,64).Select(i=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(VoiceSynth.SynthesizeWord(speaker,(uint)i)))).ToHashSet();
        check(variants.Count==64,"64 distinct sound seeds produce 64 different original waveforms");
        short peak=0;for(int i=0;i<sound.Pcm.Length;i+=2)peak=(short)Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(sound.Pcm,i)));
        check(peak>1000&&peak<short.MaxValue*.46&&sound.Pcm[0]==0&&sound.Pcm[^1]==0,"vocabulary audio has smooth silent boundaries and bounded non-clipping amplitude");
        var plain=VoiceSynth.SynthesizeVocabulary(speaker,book.Encode("hello friend."));
        var excited=VoiceSynth.SynthesizeVocabulary(speaker,book.Encode("hello friend!"));
        var question=VoiceSynth.SynthesizeVocabulary(speaker,book.Encode("hello friend?"));
        double Rms(byte[] pcm){double sum=0;for(int i=0;i<pcm.Length;i+=2){double v=BitConverter.ToInt16(pcm,i);sum+=v*v;}return Math.Sqrt(sum/(pcm.Length/2));}
        check(Rms(excited.Pcm)/Rms(plain.Pcm) is >1.20 and <1.24,"exclamation sentences are measurably a little louder without normalizing away emphasis");
        check(Segment(question,0).SequenceEqual(Segment(plain,0))&&!Segment(question,1).SequenceEqual(Segment(plain,1)),"question prosody changes the final word's pitch while preserving earlier word motifs");
        var expressive=VoiceSynth.SynthesizeVocabulary(speaker,book.Encode("hello friend?"),soundVersion:"2.0");
        check(!expressive.Pcm.SequenceEqual(question.Pcm)&&expressive.Pcm.SequenceEqual(VoiceSynth.SynthesizeVocabulary(speaker,book.Encode("hello friend?"),soundVersion:"2.0").Pcm),"Sound 2.0 adds deterministic articulation and melodic variations while Sound 1.0 remains selectable");
        check(expressive.Words.Select(w=>(w.WordId,w.Seed)).SequenceEqual(question.Words.Select(w=>(w.WordId,w.Seed))),"switching sound systems preserves the saved word IDs and language seeds");
        var advancedVariants=Enumerable.Range(1,64).Select(i=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(VoiceSynth.SynthesizeWord(speaker,(uint)i,soundVersion:"2.0")))).ToHashSet();
        check(advancedVariants.Count==64,"the expressive voice system retains 64 distinct seeded motifs");
        var soundSettings=new WorldSettings{VoiceSoundVersion="2.0"};check(WorldSnapshots.Restore(WorldSnapshots.Capture(new SimulationWorld(soundSettings))).Settings.VoiceSoundVersion=="2.0","speech system selection persists in world snapshots");
        Directory.CreateDirectory("work/creation-ui");File.WriteAllBytes("work/creation-ui/sound-1.0-neutral.wav",VoiceSynth.WaveFile(plain.Pcm));File.WriteAllBytes("work/creation-ui/sound-1.0-exclamation.wav",VoiceSynth.WaveFile(excited.Pcm));File.WriteAllBytes("work/creation-ui/sound-1.0-question.wav",VoiceSynth.WaveFile(question.Pcm));File.WriteAllBytes("work/creation-ui/sound-2.0-question.wav",VoiceSynth.WaveFile(expressive.Pcm));
        var world=new SimulationWorld(new(){Mode="mock",InitialPopulation=2,StartWithEgg=false});world.EncodeSpeech("hello friend");
        var profiles=new[]{new ModelProfile{RegistryId="ground-default",ApiModelId="mock-ground"},new ModelProfile{RegistryId="sun-default",ApiModelId="mock-sun"}};
        var library=new WorldLibrary(Path.GetFullPath(Path.Combine("work","vocabulary-"+Guid.NewGuid().ToString("N"))));var session=library.Create("Language",world.Settings,profiles);string id=session.Entry.Id;
        library.Save(id,"Language",WorldSnapshots.Capture(world),profiles);var file=JsonSerializer.Deserialize<VocalLanguageSnapshot>(File.ReadAllText(library.VocabularyPath(id)))!;
        check(file.Words.Select(w=>w.Text).SequenceEqual(new[]{"hello","friend"})&&library.VocabularyExportWarning==null,"each world writes its readable word/ID/seed dictionary beside the SQLite save");
        var backup=library.ListBackups(id).First();world.EncodeSpeech("tomorrow");library.Save(id,"Language",WorldSnapshots.Capture(world),profiles);backup=library.ListBackups(id).First();
        var loaded=library.Load(id).World;check(loaded.Language.Count==3&&loaded.EncodeSpeech("friend")[0].Seed==world.EncodeSpeech("friend")[0].Seed,"world database round-trip retains the vocabulary and exact sound identity");
        var rolled=library.RestoreBackup(id,backup.BackupId,WorldSnapshots.Capture(world),profiles);
        check(rolled.World.Language.Count==2&&JsonSerializer.Deserialize<VocalLanguageSnapshot>(File.ReadAllText(library.VocabularyPath(id)))!.Words.Count==2,"rollback restores the matching dictionary and readable sidecar together");
        var forward=library.RestoreBackup(id,library.ListBackups(id).First().BackupId);
        check(forward.World.Language.Count==3&&forward.World.EncodeSpeech("tomorrow")[0].Id==3,"roll-forward recovers vocabulary learned in the preserved future");
        File.WriteAllText(library.VocabularyPath(id),"corrupt projection");library.Load(id);
        check(JsonSerializer.Deserialize<VocalLanguageSnapshot>(File.ReadAllText(library.VocabularyPath(id)))!.Words.Count==3,"a damaged dictionary export repairs from the authoritative snapshot without losing IDs");
        var legacy=WorldSnapshots.Restore(WorldSnapshots.Capture(world) with{VocalLanguage=null});
        check(legacy.Language.Count==0&&legacy.EncodeSpeech("hello")[0].Id==1,"older saves gain an empty additive vocabulary without changing their creatures");
        Directory.CreateDirectory("work");File.WriteAllBytes("work/frong-vocabulary-example.wav",VoiceSynth.WaveFile(sound.Pcm));File.WriteAllBytes("work/frong-vocabulary-repeated.wav",VoiceSynth.WaveFile(later.Pcm));File.WriteAllText("work/frong-language-example.json",JsonSerializer.Serialize(book.Capture(),new JsonSerializerOptions{WriteIndented=true}));
    }
}
