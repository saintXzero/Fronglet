using Fronglet.Inference;
using Fronglet.Simulation;
using System.Text.Json;

internal static class TaskCardSpeechChecks
{
    internal static async Task RunAsync(Action<bool,string> check)
    {
        var self=Guid.NewGuid();var peer=Guid.NewGuid();var third=Guid.NewGuid();var session=Guid.NewGuid();
        PerceivedFrong[] people=[new(peer,"Fern","sun"),new(third,"Pine","ground")];
        ConversationLine Line(Guid speaker,string text,int time,Guid? to=null,string delivery="delivered",List<Guid>? audience=null)=>
            new(speaker,text,time,to,Guid.NewGuid(),audience??[self,peer,third],delivery);
        DecisionContext Context(params ConversationLine[] lines)
        {
            var state=SimulationWorld.BuildPreviewTurnState(session,self,peer,lines);
            var packet=TypedSpeechPacket.ProjectPreview(self,lines,state,id=>id==self?"Moss":people.Single(p=>p.Id==id).Name,6);
            return new(self,Guid.NewGuid(),0,0,90,default,null,default,Nearby:people[0],Name:"Moss",ConversationMode:true,
                GroupMembers:people,TurnState:state,SpeechPacket:packet,CanLeaveConversation:true);
        }
        string Card(DecisionContext c,int context=2048)
        {
            var view=new TypedSpeechView(c,people,true);
            var messages=TaskCardSpeechCandidate.TaskCardMessages(c,new ModelProfile{ContextLength=context,MaxOutputTokens=120},
                "owner instruction","existing state","",view);
            return JsonSerializer.SerializeToElement(messages)[1].GetProperty("content").GetString()!;
        }
        var own=Line(self,"I prefer mushrooms.",0,peer);
        var report=Line(peer,"I enjoy fishing by the pond.",1,self);
        var question=Line(peer,"What food do you prefer?",2,self);
        string card=Card(Context(own,report,question));
        check(card.Contains("Answer about yourself")&&card.Contains(TypedSpeechView.Quote(own.Text))&&card.Contains("Heard from: Fern")&&card.Contains(report.Text)&&
            card.Contains("if your preference changed")&&card.Contains("not a verified event"),"own expression separate from partner report; change allowed");
        var changed=Line(self,"I now prefer apples.",3,peer);
        var repeated=Line(peer,"Do you still prefer mushrooms?",4,self);
        string change=Card(Context(own,report,question,changed,repeated));
        check(change.Contains("your earlier words (your expression, not a verified event): "+TypedSpeechView.Quote(changed.Text))&&change.Contains(repeated.Text),
            "latest expressed preference is available as a quote, not forced to old preference");
        string aboutPeer=Card(Context(own,report,Line(peer,"Do you remember my favorite activity?",3,self)));
        check(aboutPeer.Contains("Answer about the questioner")&&aboutPeer.Contains("their words, not yours or a verified event): "+TypedSpeechView.Quote(report.Text)),
            "questioner report, not respondent preference, is the answer subject");
        string unknown=Card(Context(Line(peer,"Do you remember when we built the bridge together?",0,self)));
        check(unknown.Contains("Answer the question as yourself")&&unknown.Contains("reports are claims")&&unknown.Contains("admit unknowns")&&!unknown.Contains("your earlier words"),"shared premise stays a question; no fabricated evidence or forced answer");
        string answered=Card(Context(question,own,Line(peer,"The pond is quiet.",4,self)));
        check(answered.Contains("received a response attempt")&&!answered.Contains("Answer about yourself"),"answered question does not become an active answer task");
        var aside=Line(third,"What would you build?",4,peer);
        var group=Card(Context(own,report,question,aside));
        check(group.Contains("Focus: Fern asked you "+TypedSpeechView.Quote(question.Text))&&!group.Contains("Focus: Pine"),"unaddressed group remark cannot replace current answer subject");
        var side=Line(third,"A new topic.",4,self);
        string pending=Card(Context(own,report,question,side));
        check(pending.Contains("Focus: Fern asked you")&&pending.Contains("Heard from: Pine"),"earlier open question remains the focus despite newer delivered remark");
        var interrupted=Line(peer,"INTERRUPTED SECRET",5,self,"interrupted",[]);
        var unheard=Line(third,"UNHEARD SECRET",6,self,"delivered",[third,peer]);
        var notYet=Line(peer,"PENDING SECRET",7,self,"pending",[]);
        var isolated=Card(Context(own,report,question,interrupted,unheard,notYet));
        check(!isolated.Contains("SECRET")&&isolated.Contains(question.Text),"card uses only actual heard eligible packet lines");
        var longRows=Enumerable.Range(1,6).Select(i=>Line(third,new string('中',120)+i,i,peer)).ToArray();
        var constrained=Card(Context(new[]{question}.Concat(longRows).ToArray()),512);
        check(constrained.Contains(question.Text)&&!constrained.Contains(new string('中',120)),"tight context evicts whole background rows but preserves addressed question outside window");
        var empty=Card(Context() with{ConversationMessage="STALE STRING",RecentOwnSpeech="STALE OWN LINE"});
        check(empty.Contains("no addressed question is available")&&!empty.Contains("STALE"),"empty typed packet is absence, not stale string fallback");
        await TypedSpeechRoutingChecks.RunTaskCardAsync(check);
    }
}
