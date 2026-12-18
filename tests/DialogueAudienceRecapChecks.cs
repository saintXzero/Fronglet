using Fronglet.Simulation;
using Fronglet.Persistence;

// Exercise the actual close/leave boundary, not a pure text formatter.
internal static class DialogueAudienceRecapChecks
{
    internal static void Run(Action<bool,string> check)
    {
        SimulationWorld World()
        {
            var w=new SimulationWorld(new WorldSettings{Seed=4317,InitialPopulation=3});
            foreach(var f in w.Creatures){f.Hunger=0;f.Energy=90;f.NextDecision=1000;}
            return w;
        }
        // Capture → Apply → virtual presentation → heard ledger → voluntary leave.
        var live=World();live.Props.Clear();var opener=live.Creatures[0];var speaker=live.Creatures[1];var witness=live.Creatures[2];
        for(int i=0;i<3;i++){var f=live.Creatures[i];f.PreviousPosition=f.Position=live.FindLand(new(760+i*12,490));}
        opener.FaceTarget=speaker.Position;
        var open=live.Capture(opener);opener.PendingRequest=open.RequestId;
        check(live.Apply(new(open,new("speak",opener.Position,"Greeting",speaker.Id,"Hello there"))),"native recap fixture opens a conversation");
        var session=live.Conversations.Single();ConversationFixture.UntilReady(live,session);
        check(live.JoinConversation(witness.Id,session.Id),"third participant joins after the opening");
        for(int i=0;i<200&&session.Joining.Contains(witness.Id);i++)live.Step(.05f);
        ConversationFixture.UntilReady(live,session);session.NextSpeakerId=speaker.Id;
        var ctx=live.Capture(speaker);speaker.PendingRequest=ctx.RequestId;
        const string warm="You are a good friend";
        check(live.Apply(new(ctx,new("speak",speaker.Position,"Reply",opener.Id,warm))),"positive line addressed to the opener is admitted");
        ConversationFixture.UntilReady(live,session);
        var actual=session.Lines.Single(l=>l.Text==warm);
        check(actual.Delivery=="delivered"&&actual.RecipientId==opener.Id&&actual.WasHeardBy(opener.Id)&&actual.WasHeardBy(witness.Id),"one addressed line was actually delivered to both recipient and witness");
        // Save before closing: the same delivered group line must lead to the
        // same personal memory and affinity when closed after the SQLite reload.
        string path=Path.Combine(Path.GetTempPath(),"fronglet-recap-"+Guid.NewGuid().ToString("N")+".sqlite");
        SimulationWorld replay;
        try
        {
            SqliteWorldStore.Save(path,WorldSnapshots.Capture(live));
            replay=WorldSnapshots.Restore(SqliteWorldStore.Load(path));
        }
        finally { File.Delete(path); }
        float before=witness.Relationships.GetValueOrDefault(speaker.Id,50);
        int start=witness.Memories.Count;
        check(live.LeaveConversation(witness.Id),"witness leaves while the recipient stays in the conversation");
        string recap=witness.Memories.Skip(start).Single(m=>m.OtherId==speaker.Id).Text;
        check(recap.Contains(warm)&&recap.Contains(speaker.Name)&&recap.Contains("someone else",StringComparison.OrdinalIgnoreCase)&&!recap.Contains("told me",StringComparison.OrdinalIgnoreCase),"overheard words remain speaker-attributed evidence, not a private exchange");
        check(!recap.Contains("I said: I listened",StringComparison.OrdinalIgnoreCase),"a silent participant is not quoted as speaking");
        check(witness.Relationships.GetValueOrDefault(speaker.Id,50)==before,$"witness affinity stays {before}, actual {witness.Relationships.GetValueOrDefault(speaker.Id,50)}");

        var reWitness=replay.Creatures.Single(f=>f.Id==witness.Id);
        var reSession=replay.ConversationFor(reWitness.Id)!;
        var reLine=reSession.Lines.Single(l=>l.Id==actual.Id);
        check(reLine.RecipientId==opener.Id&&reLine.WasHeardBy(reWitness.Id)&&reLine.Delivery=="delivered","SQLite preserves the original addressee and hearing evidence");
        check(replay.LeaveConversation(reWitness.Id)&&reWitness.Memories.Skip(start).Single(m=>m.OtherId==speaker.Id).Text==recap&&reWitness.Relationships.GetValueOrDefault(speaker.Id,50)==before,"closing after SQLite reload gives the identical situated recap and unchanged witness affinity");
        check(!replay.LeaveConversation(reWitness.Id)&&reWitness.Memories.Count==start+1,"a second leave cannot double-count the recap");

        // Construct explicit transcript records at the producer/consumer boundary. Same
        // text, same hearing, different recipient must change affinity; gossip after a
        // legitimate exchange must not overwrite the tone of that exchange.
        (float affinity,bool hasEntry,string memory) Close(params (string kind,string text)[] entries)
        {
            var w=World();var actor=w.Creatures[0];var peer=w.Creatures[1];var other=w.Creatures[2];
            var c=new ConversationState(Guid.NewGuid(),peer.Id,other.Id,w.Time);c.Participants.Add(actor.Id);c.HistoryParticipants.Add(actor.Id);
            w.Conversations.Add(c);const string end="left voluntarily";
            foreach(var (kind,line) in entries)
            {
                if(kind=="join"){c.HeardFrom[actor.Id]=c.Lines.Count;continue;}
                bool own=kind=="own-else";var id=own?actor.Id:peer.Id;
                var recipient=kind is "else" or "own-else"?other.Id:kind is "broadcast" or "legacy"?(Guid?)null:actor.Id;
                string delivery=kind is "pending" or "interrupted" or "legacy"?kind:"delivered";
                List<Guid>? heard=kind=="legacy"?null:kind is "pending" or "interrupted"?[]:kind=="miss"?[peer.Id,other.Id]:[actor.Id,peer.Id,other.Id];
                c.Lines.Add(new(id,line,w.Time,recipient,Guid.NewGuid(),heard,delivery));
            }
            if(!w.LeaveConversation(actor.Id,end))throw new Exception("Fixture could not close");
            return (actor.Relationships.GetValueOrDefault(peer.Id,50),actor.Relationships.ContainsKey(peer.Id),string.Join("\n",actor.Memories.Where(m=>m.OtherId==peer.Id).Select(m=>m.Text)));
        }
        var direct=Close(("me",warm));check(direct.hasEntry&&direct.affinity==53&&direct.memory.Contains(warm)&&direct.memory.Contains("told me",StringComparison.OrdinalIgnoreCase),"identical praise still counts for its actual recipient");
        var observed=Close(("else",warm));check(!observed.hasEntry&&observed.memory.Contains(warm),"overhearing alone does not materialize a neutral relationship entry");
        var broadcast=Close(("broadcast",warm));check(broadcast.affinity==53&&broadcast.memory.Contains(warm)&&broadcast.memory.Contains("group",StringComparison.OrdinalIgnoreCase)&&!broadcast.memory.Contains("told me",StringComparison.OrdinalIgnoreCase),"a public comment still updates participating hearers as group speech");
        var mixed=Close(("me","Go away"),("else",warm));check(mixed.affinity==48&&mixed.memory.Contains(warm)&&mixed.memory.Contains("Go away"),"later overheard praise cannot reverse the tone of a directly addressed rebuff");
        var mine=Close(("own-else","Private target"),("else",warm));check(!mine.memory.Contains("Private target")&&!mine.hasEntry,"what I said to a different participant is not a two-person exchange");
        var cutoff=Close(("me","Before joining"),("join",""),("else",warm),("miss","Missed"),("pending","Pending"),("interrupted","Interrupted"));
        check(!cutoff.hasEntry&&cutoff.memory.Contains(warm)&&new[]{"Before joining","Missed","Pending","Interrupted"}.All(x=>!cutoff.memory.Contains(x)),"prejoin, unheard, pending and interrupted turns cannot enter affinity or recap");
        var silent=Close(("miss","No evidence"));check(!silent.hasEntry&&silent.memory.Length==0,"no heard peer means no recap or relationship");
        var legacy=Close(("legacy","A message from an old save"));check(!legacy.hasEntry&&legacy.memory.Contains("A message from an old save")&&!legacy.memory.Contains("told me",StringComparison.OrdinalIgnoreCase),"addressless legacy content can be recalled, without inventing a private addressee");
    }
}
