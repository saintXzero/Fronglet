using Fronglet.Inference;
using Fronglet.Simulation;

// Runs through the standalone harness's real serializing provider and loopback HTTP. No live model.
internal static partial class TypedSpeechRoutingChecks
{
    internal static async Task RunGroundedAsync(Action<bool,string> check)
    {
        await using var server=new Loopback();using var http=new HttpClient(new HttpClientHandler{UseProxy=false});
        var names=new[]{Names[0] with{Name="Moss"},Names[1] with{Name="Fern"},Names[2] with{Name="Pine"}};
        server.Recipient="p0";
        var a=Line(Self,"I prefer apples.",0,Peer);var b=Line(Peer,"I prefer mushrooms.",1,Self);
        var h=Line(Self,"I enjoy fishing by the pond.",2,Peer);
        var q=Line(Peer,"Could you tell me what food you prefer?",3,Self);
        var c=Fixture([a,b,h,q],names);var g=GroundedTurn.From(c);
        check(g.Subject==Self&&g.Domain=="food"&&g.QuoteId==a.Id&&g.QuoteOwner==Self&&g.Questioner==Peer&&g.QuestionId==q.Id,"grounded lens binds polite direct question and earliest relevant FOOD, not newest hobby or partner");
        var p=server.Profiles.Select(x=>x with{ContextLength=2048,MaxOutputTokens=120}).ToArray();
        var canonical=await Send(server,http,c,false,p);var typed=await Send(server,http,c,true,p);
        var card=await Send(server,http,c,false,p,taskCard:true);var next=await Send(server,http,c,false,p,grounded:true);
        check(next.Calls==1&&next.Repairs==0&&next.Plans==0&&next.Decision.RecipientId==Peer,"grounded loopback: one ordinary POST, same recipient, no new planner or repair");
        check(next.Current.Contains(a.Text)&&next.Current.Contains(q.Text)&&!next.Current.Contains(b.Text)&&!next.Current.Contains(h.Text)&&Count(next.All,a.Text)==1&&!next.All.Contains(Self.ToString()),"actual serialized candidate contains single correct attributable quote; competing claims omitted");
        check(next.System.Contains("EXACT OWNER SYSTEM")&&next.System.Contains("EXACT OWNER SOCIAL")&&
            new[]{"model","response_format","max_tokens","temperature","top_p","enable_thinking","presence_penalty","reasoning_effort","chat_template_kwargs"}.All(k=>canonical.Speech.GetProperty(k).GetRawText()==next.Speech.GetProperty(k).GetRawText()),"exact model/guidance/schema/parameters preserved for ample matched context");
        var lone=await Send(server,http,c with{SpeechPacket=null},false,p,grounded:true);var ctrl=await Send(server,http,c with{SpeechPacket=null},false,p);
        check(lone.Speech.GetRawText()==ctrl.Speech.GetRawText(),"missing packet uses byte-identical string control, never reconstructs hidden history");
        var oldTyped=await Send(server,http,c,true,p,grounded:true);var oldCard=await Send(server,http,c,false,p,taskCard:true,grounded:true);
        check(typed.Speech.GetRawText()==oldTyped.Speech.GetRawText()&&card.Speech.GetRawText()==oldCard.Speech.GetRawText(),"original typed and task-card controls have priority and remain byte-identical");
        var ownQ=q with{Text="Which food do you prefer?"};var updated=a with{Id=Guid.NewGuid(),Text="I changed my mind. I prefer berries.",Time=2};
        var changed=GroundedTurn.From(Fixture([a,b,updated,ownQ],names));
        check(changed.Subject==Self&&changed.QuoteId==updated.Id,"latest explicit expression of a changed preference supersedes past one");
        var partner=q with{Text="Do you remember my favorite food?"};
        check(GroundedTurn.From(Fixture([a,b,partner],names)) is{Subject:var s,QuoteId:var e}&&s==Peer&&e==b.Id,"partner food question anchors questioner's own report");
        var ambiguous=q with{Text="Do you know Pine's favorite food?"};
        check(GroundedTurn.From(Fixture([a,b,ambiguous],names)) is{Subject:null,QuoteId:null,Move:"answer"},"third person not assigned to a listener or questioner");
        var quote=a with{Text="Fern said, “I prefer mushrooms.”"};
        check(GroundedTurn.From(Fixture([quote,b,ownQ],names)).QuoteId==null,"quoting somebody else does not become one's own preference");
        foreach(var l in new[]{b with{Delivery="interrupted"},b with{HeardBy=[Peer,Third]},b with{Delivery="pending"}})
        {
            var hidden=Fixture([a,l,partner],names);var paired=Fixture([a,l with{Text="I prefer seeds."},partner],names);
            var one=await Send(server,http,hidden,false,p,grounded:true);var two=await Send(server,http,paired,false,p,grounded:true);
            check(GroundedTurn.From(hidden).QuoteId==null&&one.Speech.GetRawText()==two.Speech.GetRawText()&&!one.All.Contains(b.Text),"inaccessible "+l.Delivery+" or unheard preference: change only hidden content, actual actor-visible POST remains identical");
        }
        var done=Fixture([partner,a,q with{Text="The pond looks calm."}],names);
        check(GroundedTurn.From(done).QuestionId==null,"already addressed question does not reopen on a new topic");
        var pos=Line(Self,"I feel safe in this clearing.",0,Peer);var peer=Line(Peer,"It feels secure here.",1,Self);
        var repeat=Fixture([pos,peer],names);
        check(GroundedTurn.From(repeat).Move=="change-or-close","independent safety paraphrases flagged as optional progression, not rejected speech");
        check(GroundedTurn.From(Fixture([a,q with{Text="What did we build together?"}],names)).Subject==null,"a joint experience question has no substituted preference");
        var tight=await Send(server,http,c,false,p.Select(x=>x with{ContextLength=1024}).ToArray(),grounded:true);
        check(tight.Current.Contains(q.Text)&&tight.Budget is{} lim&&lim.EstimatedPromptTokens+lim.TotalTokenLimit<=1024,"bounded candidate preserves exact request under normal constrained budget");
        var skip=c with{ConversationMode=false,PlanSocialTurn=false};
        var x=await Send(server,http,skip,false,p);var y=await Send(server,http,skip,false,p,grounded:true);
        check(x.Posts[0].GetRawText()==y.Posts[0].GetRawText(),"grounded opt-in leaves non-speech request unchanged");
    }
}
