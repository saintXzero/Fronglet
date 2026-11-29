using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.Persistence;
internal static class PerceptionKnowledgeChecks
{
    public static void Run(Action<bool,string> check)
    {
        SimulationWorld World(int n=4)
        {
            var w=new SimulationWorld(new(){InitialPopulation=n});w.Props.Clear();w.Foods.Clear();
            for(int i=0;i<n;i++){var f=w.Creatures[i];f.Position=f.PreviousPosition=f.Target=new(760+i*30,490);f.FacingDirection=Vector2.UnitX;f.Hunger=0;f.Energy=90;f.NextDecision=1000;}
            return w;
        }
        void Tick(SimulationWorld w,double duration){for(int i=0;i<(int)Math.Ceiling(duration/.05);i++)w.Step(.05f);}
        bool Rejects(Action action){try{action();return false;}catch(InvalidDataException){return true;}}
        var senses=World();var eye=senses.Creatures[0];
        check(senses.CanHear(eye,eye.Position-new Vector2(40,0))&&!senses.CanHear(eye,eye.Position+new Vector2(40.01f,0)),"hearing is circular with a four-tile diameter, including behind the observer");
        check(senses.CanSee(eye,eye.Position+new Vector2(160,0))&&!senses.CanSee(eye,eye.Position+new Vector2(160.01f,0)),"vision reaches eight tiles and no farther");
        check(senses.CanSee(eye,eye.Position+new Vector2(60,60))&&!senses.CanSee(eye,eye.Position+new Vector2(59,61))&&!senses.CanSee(eye,eye.Position-new Vector2(2,0)),"vision is a ninety-degree forward cone even at close range");
        foreach(int x in new[]{800,820})senses.Props.Add(new(Guid.NewGuid(),"tree",PlotTerrain.At(new(x,490))));
        check(!senses.CanSee(eye,eye.Position+new Vector2(120,0))&&senses.CanHear(eye,eye.Position+new Vector2(35,0)),"dense tree crowns occlude sight without changing circular hearing");senses.Props.Clear();
        eye.FaceTarget=eye.Position-new Vector2(20,0);check(senses.CanSee(eye,eye.Position-new Vector2(10,0))&&!senses.CanSee(eye,eye.Position+new Vector2(10,0)),"stationary conversation facing also controls actual vision");eye.FaceTarget=null;
        eye.Action="sleep";check(!senses.CanSee(eye,eye.Position+Vector2.UnitX)&&!senses.CanHear(eye,eye.Position),"sleeping creatures do not see events or understand speech");eye.Action="wait";
        var source=senses.Creatures[1];source.Position=eye.Position-new Vector2(35,0);
        check(senses.LearnReport(eye.Id,source.Id,"I found berries.",Guid.NewGuid()),"speech behind a creature is audible inside the hearing circle");source.Position=eye.Position+new Vector2(41,0);
        check(!senses.LearnReport(eye.Id,source.Id,"I found berries.",Guid.NewGuid()),"visible speech outside hearing distance cannot be learned");
        var hidden=source.Position=eye.Position-new Vector2(20,0);senses.PublishEvent("fire",hidden,null,.9f,"An unseen fire started.");eye.FaceTarget=hidden;senses.Step(.05f);
        check(!eye.Perceptions.Any(p=>p.Description=="An unseen fire started."),"turning after an event cannot retroactively create a witness");
        var deaths=World();var body=deaths.Creatures[1];var witness=deaths.Creatures[0];var hearer=deaths.Creatures[2];var distant=deaths.Creatures[3];
        witness.Personality=witness.Personality with{Fearfulness=.95f};hearer.Position=witness.Position-new Vector2(30,0);hearer.FacingDirection=-Vector2.UnitX;distant.Position=witness.Position+new Vector2(300,0);
        for(int i=0;i<4;i++)deaths.Stab(body.Id);
        check(body.IsDead&&witness.Beliefs[body.Id].Proof=="witnessed_death"&&witness.Beliefs[body.Id].Confirmed,"death proof is recorded only for a creature looking when it happens");
        check(witness.DeathResponse?.Phase=="panic"&&witness.FearScreamSerial==1&&witness.Beliefs[body.Id].Cause=="stab wounds and blood loss","witnessing death starts a panic, vibrato scream and evidence-based cause appraisal");
        check(witness.Beliefs[body.Id].AttackerId==Guid.Empty&&deaths.BeliefSummary(witness,body.Id).Contains("Matching attack witnessed: the observer"),"responsibility is linked only when the matching attack was actually witnessed");
        check(!distant.Beliefs.ContainsKey(body.Id),"distant relationship knowledge does not reveal the world's actual death flag");
        hearer.FacingDirection=-Vector2.UnitX;var claim=Guid.NewGuid();
        check(deaths.LearnReport(hearer.Id,witness.Id,body.Name+" is dead from stab wounds!",claim)&&hearer.Beliefs[body.Id].Proof=="reported"&&!hearer.Beliefs[body.Id].Confirmed&&hearer.Beliefs[body.Id].SourceId==witness.Id,"a named death warning creates attributed hearsay rather than proof");
        check(hearer.Beliefs[body.Id].CauseConfidence<=.55f&&hearer.Beliefs[body.Id].CauseProof=="reported","retelling a witnessed cause cannot copy the witness's certainty");
        int count=hearer.Appraisals.Count;deaths.LearnReport(hearer.Id,witness.Id,body.Name+" is dead!",claim);
        check(hearer.Appraisals.Count==count,"repeated death reports do not accumulate duplicate emotional penalties");
        hearer.FaceTarget=body.Position;deaths.Step(.05f);
        check(hearer.Beliefs[body.Id].Proof=="body_seen"&&hearer.Beliefs[body.Id].Confirmed&&hearer.Beliefs[body.Id].Cause=="unknown","seeing the body upgrades rumor to proof without inventing a witnessed mechanism");
        check(!hearer.Perceptions.Any(p=>p.Type=="death"),"a late observer records body discovery, never witnessing the earlier death");
        var checkpoint=WorldSnapshots.Capture(deaths);var load=WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(checkpoint))!);
        check(load.Creatures[0].Beliefs[body.Id]==witness.Beliefs[body.Id]&&load.Creatures[2].DeathResponse==hearer.DeathResponse,"personal proof, cause confidence and active panic/investigation survive a save roundtrip");
        var state=checkpoint.Awareness!;var bad=state with{Frongs=state.Frongs.Select(s=>s.Id==witness.Id?s with{Beliefs=[witness.Beliefs[body.Id] with{CauseConfidence=float.NaN}]}:s).ToList()};
        check(Rejects(()=>WorldSnapshots.Restore(checkpoint with{Awareness=bad})),"invalid saved belief confidence is rejected before replacing a world");
        var legacy=checkpoint with{Awareness=state with{Frongs=state.Frongs.Select(s=>s with{Beliefs=null,DeathResponse=null}).ToList()}};
        check(WorldSnapshots.Restore(legacy).Creatures.All(f=>f.Beliefs.Count==0),"older v3 saves migrate without inventing life/death knowledge");
        var investigation=World(2);var investigator=investigation.Creatures[0];var corpse=investigation.Creatures[1];corpse.IsDead=true;corpse.Health=0;corpse.DeathCause="stabbed";corpse.Action="dead";
        investigator.Personality=investigator.Personality with{Fearfulness=.8f,Empathy=.9f};investigator.Relationships[corpse.Id]=90;investigation.Step(.05f);
        check(investigator.Beliefs[corpse.Id].Cause=="unknown","initial corpse discovery leaves the cause unresolved until examination");
        float angerBefore=investigator.Emotions.Anger;Tick(investigation,16);
        check(investigator.Beliefs[corpse.Id].Cause=="stab wounds and blood loss"&&investigator.Beliefs[corpse.Id].CauseProof=="body examined"&&investigator.Beliefs[corpse.Id].CauseConfidence==.85f,"a survivor returns after panic, examines the body and forms a qualified conclusion");
        check(investigator.Emotions.Anger>angerBefore&&investigator.Emotions.Cause.Contains("stab wounds"),"the discovered mechanism reappraises causal emotion instead of directly adding mood points");
        check(investigator.Appraisals.Count(e=>e.SubjectId==corpse.Id&&e.Cause.Contains("stab wounds"))==1&&!investigator.Memories.Any(m=>m.Text.Contains("observer",StringComparison.OrdinalIgnoreCase)),"body examination replaces the death appraisal without assigning an unseen attacker");
        var beforeReload=WorldSnapshots.Capture(investigation);var afterReload=WorldSnapshots.Restore(beforeReload);Tick(afterReload,5);
        check(afterReload.Creatures[0].FearScreamSerial==investigator.FearScreamSerial&&afterReload.Creatures[0].Beliefs[corpse.Id].Warned,"completed warnings and screams remain deduplicated after reload");
        var warningWorld=World(3);var warn=warningWorld.Creatures[0];var lost=warningWorld.Creatures[1];var listener=warningWorld.Creatures[2];listener.Position=new(710,490);listener.FacingDirection=-Vector2.UnitX;warn.Personality=warn.Personality with{Fearfulness=.95f};
        for(int i=0;i<4;i++)warningWorld.Stab(lost.Id);
        for(int i=0;i<100&&!warn.Beliefs[lost.Id].Warned;i++)warningWorld.Step(.05f);
        check(warn.LastSpeech?.Contains(lost.Name)==true&&listener.Beliefs.TryGetValue(lost.Id,out var heard)&&heard.Proof=="reported"&&heard.SourceId==warn.Id,"panic automatically produces an audible named warning and nearby non-witnesses learn it as testimony");
        check(warningWorld.Language.Count>0,"emergency warnings register their words in the same persistent sound dictionary");
        var unspoken=WorldSnapshots.Restore(checkpoint);var unspokenListener=unspoken.Creatures[3];unspokenListener.Position=unspoken.Creatures[0].Position-new Vector2(30,0);
        unspoken.LearnReport(unspokenListener.Id,unspoken.Creatures[0].Id,body.Name+" is dead!",Guid.NewGuid());
        check(unspokenListener.Beliefs[body.Id].Cause=="unknown","hearing that someone died does not expose an unspoken cause known only to the speaker");
        var negated=World(3);negated.LearnReport(negated.Creatures[0].Id,negated.Creatures[1].Id,negated.Creatures[2].Name+" is not dead.",Guid.NewGuid());
        check(!negated.Creatures[0].Beliefs.ContainsKey(negated.Creatures[2].Id),"a negated death statement does not create a false death belief");
        var falseReport=World(3);var a=falseReport.Creatures[0];var b=falseReport.Creatures[1];var alive=falseReport.Creatures[2];
        falseReport.LearnReport(a.Id,b.Id,alive.Name+" is dead.",Guid.NewGuid());
        check(a.Beliefs[alive.Id].Status=="dead"&&!a.Beliefs[alive.Id].Confirmed&&a.Beliefs[alive.Id].X==b.Position.X,"an unsupported spoken claim can form a mistaken belief without exposing hidden coordinates");
        a.FaceTarget=alive.Position;falseReport.Step(.05f);
        check(a.Beliefs[alive.Id].Status=="alive"&&a.Beliefs[alive.Id].Proof=="seen_alive","seeing someone alive corrects an unconfirmed death claim");
        var pair=World(2);var first=pair.Creatures[0];var second=pair.Creatures[1];var context=pair.Capture(first);first.PendingRequest=context.RequestId;
        check(pair.Apply(new(context,new("speak",first.Position,"Greeting",second.Id,"What do you like doing?")))&&pair.Conversations.Single().Lines.Count==0,"greetings wait until both creatures reach their meeting positions");
        for(int i=0;i<240&&pair.Conversations.Single().Phase=="approach";i++)pair.Step(.05f);var conversation=pair.Conversations.Single();float separation=Vector2.Distance(first.Position,second.Position);
        check(separation>=32&&separation<=40&&pair.CanHear(first,second.Position)&&pair.CanSee(first,second.Position)&&pair.CanSee(second,first.Position),"paired creatures settle at a comfortable audible separation and face each other");
        check(conversation.Lines.Count==1&&!pair.ConversationReadySpeaker(second.Id),"reply cannot start during the greeting presentation");
        ConversationFixture.UntilReady(pair,conversation);
        check(pair.ConversationReadySpeaker(second.Id)&&conversation.Lines[0].Delivery=="delivered","reply generation becomes eligible after the complete greeting and comprehension");
        var detached=WorldSnapshots.Capture(pair);detached.Gameplay!.Conversations[0].Lines[0].HeardBy!.Clear();
        check(conversation.Lines[0].HeardBy!.Count==2,"captured hearing audiences do not retain a live mutable simulation collection");
        var audience=conversation.Lines[0].HeardBy!.ToList();conversation.Lines[0]=conversation.Lines[0] with{HeardBy=[first.Id]};
        check(!pair.Capture(second).ConversationMessage!.Contains("What do you like"),"a conversation member cannot read a turn they did not hear");conversation.Lines[0]=conversation.Lines[0] with{HeardBy=audience};
        var interrupted=WorldSnapshots.Restore(WorldSnapshots.Capture(pair));for(int i=0;i<4;i++)interrupted.Stab(first.Id);
        check(interrupted.Creatures[1].Beliefs.TryGetValue(first.Id,out var seen)&&seen.Proof=="witnessed_death","interrupting a conversation preserves its real facing for subsequent event witnesses");
        second.PendingRequest=Guid.NewGuid();pair.AdvanceConversationPresentation(21);
        check(pair.Conversations.Count==1,"a pending model reply is not discarded by the ordinary idle timeout");
        pair.AdvanceConversationPresentation(300-conversation.PresentationAge+.01);check(pair.Conversations.Count==0&&pair.ConversationDiagnostics.Any(d=>d.SessionId==conversation.Id&&d.Cause=="watchdog"),"a stalled conversation still has a hard bounded lifetime");
        string root=Path.Combine(Directory.GetCurrentDirectory(),"work","checks-beliefs-"+Guid.NewGuid().ToString("N"));var library=new WorldLibrary(root);
        ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="mock-ground"},new(){RegistryId="sun-default",ApiModelId="mock-sun"}];
        var entry=library.Create("Belief rollback",investigation.Settings,profiles).Entry;
        library.Save(entry.Id,entry.Name,beforeReload,profiles);var earlier=library.ListBackups(entry.Id).First();
        var rolled=library.RestoreBackup(entry.Id,earlier.BackupId,beforeReload,profiles);
        check(rolled.World.Creatures.All(f=>f.Beliefs.Count==0),"SQLite rollback restores earlier personal knowledge rather than today's world truth");
        var forward=library.RestoreBackup(entry.Id,library.ListBackups(entry.Id).First().BackupId);
        check(forward.World.Creatures[0].Beliefs[corpse.Id]==investigator.Beliefs[corpse.Id],"roll-forward restores unsaved personal evidence and conclusions exactly");
    }
}
