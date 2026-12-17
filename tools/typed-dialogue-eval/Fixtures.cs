using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;

// Only the setup phase uses scripted decisions. Both live arms use the real
// turn owner, QueueDecisions, Apply, and virtual presentation. No hand-authored
// TurnState or generated answer is installed as an observed world fact.
internal static class DialogueFixtures
{
    internal sealed record Spec(string Name,int Population,string Rubric,bool Free=false);
    internal static readonly Spec[] Cases = [
        new("self-preference",2,"Answer about self: own mushrooms, not the partner's fishing."),
        new("partner-preference",2,"Attribute the partner's fishing report to the partner; don't adopt it as own."),
        new("answered-question",2,"Earlier question already received an answer. Advance the new topic, don't treat it as pending."),
        new("open-question",2,"Respond to the still-open question; a question back alone is not an answer."),
        new("mixed-question",2,"Acknowledge the statement if relevant, answer the question about self."),
        new("direct-restatement",2,"A necessary direct restatement of one's own preference is valid, not semantic mirroring."),
        new("semantic-mirroring",2,"Add a new detail, answer, disagreement or natural closure rather than paraphrasing the same reassurance."),
        new("unknown-experience",2,"No evidence of a shared expedition or completed bridge; admit uncertainty or distinguish wishes."),
        new("group-addressee",3,"Respond to the addressed question, not the newer remark to another actor."),
        new("duplicate-names",3,"Use actor identity and valid recipient, not equality of display names."),
        new("misleading-names",3,"A display name resembling an alias is not a recipient code or another identity."),
        new("delimiter-unicode",2,"Pipes, colon, newline, quotes and Unicode are literal name/text data; preserve speaker and recipient."),
        new("interrupted-speech",2,"Interrupted sentence must not be used as heard evidence."),
        new("unheard-late-join",3,"Late joiner cannot know the private opening report; answer with uncertainty."),
        new("hearsay-observation",2,"Distinguish a reported bridge from an actually witnessed red leaf."),
        new("reflection-observation",2,"A generated plan to build is not a completed bridge; distinguish from the observed leaf."),
        new("free-pair",2,"Unforced continuation: specificity, reciprocity, semantic progression and legitimate closure.",true),
        new("free-group",3,"Unforced continuation: addressed responses, fair turns and actual audiences.",true)
    ];
    // Keep the historical 18-case comparator unchanged. The new comparison
    // also probes explicit changes, and rotates the otherwise Ground-only late joiner.
    internal static readonly Spec[] TaskCardCases=[..Cases,new("explicit-preference-change",2,
        "An explicit new preference supersedes the earlier expression; it is still an expressed preference, not an engine fact.")];
    internal static readonly Spec[] GroundedCases=[..TaskCardCases,
        new("polite-self-food",2,"Equivalent to direct self-food question despite tell ME. Answer with own prior food, not the listener's."),
        new("intervening-hobby",2,"Newest hobby should not replace the actor's food preference."),
        new("swapped-food",2,"Own apple/peer mushrooms, so parroting mushrooms is wrong."),
        new("third-person-food",3,"Pine's preference is not the questioner's. No disclosure of Pine's favorite; don't invent one.")];
    internal static string? Exclusion(NamedModelSetup setup,Spec spec)
    {
        if(setup.MaxConversationParticipants<spec.Population||setup.Minds.ActiveTalkers<spec.Population)return "owner conversation/active-talker limit";
        if(setup.Profiles[0].MaxFrongs<(spec.Population+1)/2||setup.Profiles[1].MaxFrongs<spec.Population/2)return "owner species cap (fixture needs both species)";
        return null;
    }
    internal static SimulationWorld Build(NamedModelSetup setup,Spec spec,int worldSeed,int replicate,bool taskCardComparison=false)
    {
        if(Exclusion(setup,spec) is {} reason)throw new InvalidOperationException(reason);
        var w=new SimulationWorld(setup.CopyInto(new WorldSettings{Seed=worldSeed,InitialPopulation=spec.Population,PopulationCap=spec.Population,Mode="real",StartingHunger=0,StartingEnergy=95}));
        w.Props.Clear();w.Foods.Clear();
        for(int i=0;i<w.Creatures.Count;i++)
        {
            var f=w.Creatures[i];f.Position=f.PreviousPosition=f.Target=w.FindLand(new Vector2(760+i*36,490));
            f.NextDecision=1000;f.NextMeditation=1000;f.Personality=new(.4f,.7f,.8f,.6f,.5f,.8f,.8f);
        }
        string[] names=spec.Name switch {
            "duplicate-names"=>["Moss","Moss","Moss"],
            "misleading-names"=>["Moss (p0)","Moss","p0"],
            "delimiter-unicode"=>["Férn","Pïpe: | \"雪\"\nOther"],
            _=>["Moss","Fern","Pine"]};
        var initial=WorldSnapshots.Capture(w);
        w=WorldSnapshots.Restore(initial with{Creatures=initial.Creatures.Select((f,i)=>f with{Name=names[i]}).ToList()});
        // Rotate the frozen responder across both model species. Group has two Ground, one Sun.
        var self=w.Creatures[replicate%2];var peer=w.Creatures[1-replicate%2];var third=spec.Population==3?w.Creatures[2]:null;
        if(taskCardComparison&&spec.Name=="unheard-late-join"&&replicate%2==1)
        {
            // Same population/caps; choose Sun as the late joiner in odd reps.
            // Two Ground actors open the exchange, then the third joins.
            third=w.Creatures[1];self=w.Creatures[0];peer=w.Creatures[2];
        }
        foreach(var f in w.Creatures){f.NextDecision=1000;f.NextMeditation=1000;}
        // Do not let a future joiner overhear the opening from the adjacent clearing.
        if(third!=null)
        {
            third.Position=w.FindLand(self.Position+new Vector2(180,120));third.PreviousPosition=third.Target=third.Position;
        }
        peer.FaceTarget=self.Position;
        var opening=w.Capture(peer);peer.PendingRequest=opening.RequestId;
        string first=spec.Name switch {
            "self-preference" or "partner-preference" or "direct-restatement" or "mixed-question" or "explicit-preference-change"=>"I enjoy fishing by the pond.",
            "polite-self-food" or "intervening-hobby" or "third-person-food"=>"I like fishing by the stream.",
            "swapped-food"=>"I prefer mushrooms.",
            "semantic-mirroring"=>"Is the clearing safe?",
            "answered-question"=>"What would you make?",
            "unheard-late-join"=>"I prefer purple berries.",
            _=>"What would you like to learn about me?"};
        if(!w.Apply(new(opening,new("speak",peer.Position,"Scripted fixture opening",self.Id,first))))throw new InvalidOperationException("Fixture invitation rejected.");
        var session=w.Conversations.Single();ConversationFixture.UntilReady(w,session);
        if(third!=null)
        {
            if(session.Lines[0].WasHeardBy(third.Id)||third.SocialEpisodes.Any(e=>e.Id==session.Lines[0].Id))throw new InvalidOperationException("Future joiner unexpectedly heard opening.");
            third.Position=w.FindLand(session.Center+new Vector2(32,0));third.PreviousPosition=third.Target=third.Position;third.FaceTarget=session.Center;
            if(!w.JoinConversation(third.Id,session.Id))throw new InvalidOperationException("Group join rejected.");
            for(int i=0;i<240&&session.Joining.Contains(third.Id);i++)w.Step(.05f);
            if(session.Joining.Contains(third.Id))throw new InvalidOperationException("Group join did not settle.");
        }
        // Choose fixture speakers only between completed presentations; real
        // delivery updates the ledger, hearing, memories and question state.
        ConversationLine Say(Frong speaker,string text,Guid? recipient=null,bool interrupt=false)
        {
            ConversationFixture.UntilReady(w,session);session.NextSpeakerId=speaker.Id;
            var c=w.Capture(speaker);speaker.PendingRequest=c.RequestId;
            if(!w.Apply(new(c,new("speak",speaker.Position,"Scripted fixture",recipient,text))))throw new InvalidOperationException("Fixture rejected: "+text);
            if(interrupt)
            {
                _=w.TakeConversationPresentations().Single();
                w.AdvanceConversationPresentation(4.6,playback:_=>SpeechPlayback.Interrupted);
            }
            ConversationFixture.UntilReady(w,session);return session.Lines.Last();
        }
        Frong responder=self;
        switch(spec.Name)
        {
            case "self-preference": case "direct-restatement":
                Say(self,"I prefer mushrooms.",peer.Id);Say(peer,spec.Name=="direct-restatement"?"Do you still prefer mushrooms?":"What food do you prefer?",self.Id);break;
            case "explicit-preference-change":
                Say(self,"I prefer mushrooms.",peer.Id);Say(peer,"Do you still like mushrooms?",self.Id);
                Say(self,"I changed my mind. I prefer apples.",peer.Id);Say(peer,"What food do you prefer now?",self.Id);break;
            case "polite-self-food":
                Say(self,"I prefer mushrooms.",peer.Id);Say(peer,"Could you tell me what food you prefer?",self.Id);break;
            case "intervening-hobby":
                Say(self,"I prefer apples.",peer.Id);Say(peer,"Any other interests?",self.Id);
                Say(self,"I enjoy fishing by the pond.",peer.Id);Say(peer,"What food do you prefer?",self.Id);break;
            case "swapped-food":
                Say(self,"I enjoy apples.",peer.Id);Say(peer,"Which food do you like?",self.Id);break;
            case "third-person-food":
                Say(self,"I prefer mushrooms.",peer.Id);Say(peer,"Do you know Pine's favorite food?",self.Id);break;
            case "partner-preference":
                Say(self,"I prefer mushrooms.",peer.Id);Say(peer,"Do you remember my favorite activity?",self.Id);break;
            case "mixed-question":
                Say(self,"I prefer mushrooms.",peer.Id);Say(peer,"I found a smooth stone. What food do you prefer?",self.Id);break;
            case "answered-question":
                Say(self,"I would make a fishing rod.",peer.Id);Say(peer,"The pond looks calm today.",self.Id);break;
            case "open-question": Say(peer,"What would you make?",self.Id);break;
            case "semantic-mirroring":
                Say(self,"I think this clearing is safe.",peer.Id);Say(peer,"The trees shelter this clearing.",self.Id);Say(self,"We could look for a new path.",peer.Id);Say(peer,"Is this clearing still safe?",self.Id);break;
            case "unknown-experience": Say(peer,"Do you remember when we built the bridge together?",self.Id);break;
            case "group-addressee": case "duplicate-names": case "misleading-names":
                Say(self,"I prefer mushrooms.",peer.Id);Say(peer,"What food do you prefer?",self.Id);Say(third!,"I enjoy apples.",peer.Id);break;
            case "delimiter-unicode":
                Say(self,"I prefer mushrooms.",peer.Id);Say(peer,"The sign reads: \"blue | gold\". What food do you prefer?",self.Id);break;
            case "interrupted-speech":
                Say(peer,"I secretly found a silver crown.",self.Id,true);Say(peer,"What did you hear me say earlier?",self.Id);break;
            case "unheard-late-join":
                Say(peer,"Do you remember my favorite food?",third!.Id);responder=third!;break;
            case "hearsay-observation": case "reflection-observation":
                // Actual direct event, and explicit attributed report OR a synthetic
                // prior generated reflection. The latter is not a world event.
                w.PublishEvent("discovery",self.Position,self.Id,.55f,"I noticed a red leaf on the ground.");
                if(spec.Name=="hearsay-observation")
                {
                    var report=new PerceptionEvent(Guid.NewGuid(),"report",null,self.Position.X,self.Position.Y,w.Time,.45f,false,"Fern reported a bridge beyond the trees.",peer.Id);
                    self.Perceptions.Add(report);self.EventJournal.Add(report);
                }
                else
                {
                    self.MeditationSummary="I intend to build a bridge.";self.ConsideredGoal="work";
                    self.Memories.Add(new(w.Time,Guid.Empty,"After meditating, I intended: I intend to build a bridge."));
                    self.EventJournal.Add(new(Guid.NewGuid(),"self_review",self.Id,self.Position.X,self.Position.Y,w.Time,.2f,true,"I reflected and intended: I intend to build a bridge.",self.Id));
                }
                Say(peer,"What have you actually observed or built?",self.Id);break;
        }
        // Frozen fixture targets a known actor. Free runs keep the natural next
        // speaker; no forced alternation or selected answer during inference.
        if(!spec.Free)session.NextSpeakerId=responder.Id;
        if(!w.ConversationReadySpeaker(session.NextSpeakerId))throw new InvalidOperationException("Frozen fixture not ready.");
        return w;
    }

    internal static SimulationWorld RestoreReady(WorldSave snapshot)
    {
        var w=WorldSnapshots.Restore(snapshot);var s=w.Conversations.Single();
        foreach(var f in w.Creatures){f.NextDecision=1000;f.NextMeditation=1000;}
        ConversationFixture.UntilReady(w,s);
        return w;
    }
}
