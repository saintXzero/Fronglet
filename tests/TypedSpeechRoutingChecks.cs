using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// Mechanical checks only. Loopback replies are scripted, not semantic/model evidence.
internal static partial class TypedSpeechRoutingChecks
{
    private static readonly Guid Self=Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Peer=Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid Third=Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid Session=Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly PerceivedFrong[] Names=[new(Self,"Moss","ground"),new(Peer,"Moss","sun"),new(Third,"Moss","ground")];
    private static ConversationLine Line(Guid speaker,string text,int ordinal,Guid? recipient=null,Guid? id=null,string delivery="delivered",List<Guid>? audience=null)=>
        new(speaker,text,ordinal,recipient,id??Guid.NewGuid(),audience??[Self,Peer,Third],delivery);

    // Same accepted-line projection as preview, with derived state rather than a
    // hand-authored question/fact. Synthetic ledger rows cover legacy/duplicate
    // edge cases that ordinary gameplay already rejects on admission.
    internal static DecisionContext Fixture(ConversationLine[] lines,PerceivedFrong[]? names=null,int window=6)
    {
        names??=Names;var heard=lines.Where(l=>l.WasHeardBy(Self)).ToArray();
        var latest=heard.LastOrDefault(l=>l.SpeakerId!=Self&&(l.RecipientId==null||l.RecipientId==Self));
        var other=names.FirstOrDefault(p=>p.Id==latest?.SpeakerId)??names.First(p=>p.Id!=Self);
        var state=SimulationWorld.BuildPreviewTurnState(Session,Self,other.Id,lines);
        string? Name(Guid id)=>names.FirstOrDefault(p=>p.Id==id)?.Name;
        return new(Self,Guid.NewGuid(),0,10,90,default,null,default,Nearby:other,Name:Name(Self)!,ConversationMode:true,
            ConversationMessage:string.Join(" | ",heard.TakeLast(window).Select(l=>(Name(l.SpeakerId)??"Someone")+": "+l.Text)),
            ConversationSessionId:Session,GroupMembers:names,RecentOwnSpeech:string.Join(" | ",heard.Where(l=>l.SpeakerId==Self).TakeLast(3).Select(l=>l.Text)),
            CanLeaveConversation:false,PreviewMode:true,TurnState:state,SpeechPacket:TypedSpeechPacket.ProjectPreview(Self,lines,state,Name,window));
    }

    private sealed record Sent(Decision Decision,JsonElement[] Posts,long Calls,long Repairs,long Plans,ModelRequestBudget? Budget)
    {
        internal JsonElement Speech=>Posts.Single(p=>SchemaName(p)=="frong_speech");
        internal JsonElement[] Messages=>Speech.GetProperty("messages").EnumerateArray().ToArray();
        internal string System=>Content(Messages[0]);
        internal string Current=>Content(Messages[^1]);
        internal string All=>string.Join("\n",Messages.Select(Content));
    }
    private static string Content(JsonElement message)=>message.GetProperty("content").GetString()!;
    private static string Role(JsonElement message)=>message.GetProperty("role").GetString()!;
    private static string SchemaName(JsonElement request)=>request.GetProperty("response_format").GetProperty("json_schema").GetProperty("name").GetString()!;
    private static int Count(string text,string value)=>text.Split(value,StringSplitOptions.None).Length-1;
    private static async Task<Sent> Send(Loopback server,HttpClient http,DecisionContext context,bool typed,ModelProfile[]? profiles=null,string control="current",bool taskCard=false,bool grounded=false,bool witness=false)
    {
        int before=server.Posts.Count;
        var provider=new LocalInferenceProvider(profiles??server.Profiles,http){TypedSpeechForEvaluation=typed,TaskCardSpeechForEvaluation=taskCard,GroundedSpeechForEvaluation=grounded,WitnessSpeechCandidate=witness,
            LegacyPromptsForEvaluation=control=="legacy",PreviousSpeechForEvaluation=control=="previous",V034SpeechForEvaluation=control=="v034",V035SpeechForEvaluation=control=="v035"};
        var decision=await provider.DecideAsync(context with{RequestId=Guid.NewGuid()},default);
        return new(decision,server.Posts.ToArray().Skip(before).ToArray(),provider.HttpRequests,provider.Retries,provider.SocialPlanRequests,provider.LastRequestBudget);
    }

    public static async Task RunAsync(Action<bool,string> check)
    {
        await using var server=new Loopback();using var http=new HttpClient(new HttpClientHandler{UseProxy=false});
        const string literal="The sign reads: \"blue | gold\".";
        var own=Line(Self,"I marked a path.",0,Peer);var first=Line(Peer,literal,1,Self);var second=Line(Third,literal,2);var latest=Line(Peer,"Clouds look different today.",3,Self);
        var context=Fixture([own,first,second,latest]);server.Recipient="p1";
        var routed=await Send(server,http,context,true);
        check(routed.Calls==1&&routed.Repairs==0&&routed.Plans==0&&routed.Decision.RecipientId==Third,"typed request uses one ordinary speech call and p1 still resolves to the exact third GUID");
        var history=routed.Messages.Skip(1).SkipLast(1).ToArray();
        var assistant=history.Single(m=>Role(m)=="assistant");using(var json=JsonDocument.Parse(Content(assistant)))
            check(json.RootElement.GetProperty("speech").GetString()==own.Text&&json.RootElement.GetProperty("to").GetString()=="p0","same-name self is the only assistant turn and its historical private recipient is preserved");
        var peerTurns=history.Where(m=>Role(m)=="user").Select(Content).ToArray();
        check(peerTurns.Length==2&&peerTurns[0].StartsWith("Moss (p0) said to you ")&&peerTurns[1].StartsWith("Moss (p1) said to everyone ")&&peerTurns.All(t=>JsonSerializer.Deserialize<string>(t[t.IndexOf('"')..])==literal),"duplicate peer names and equal text retain separate GUID roles; literal pipes, colons and quotes survive one record each");
        check(routed.System.Contains("Your conversation label: Moss (self).")&&routed.System.Contains("p0=Moss (p0), p1=Moss (p1)")&&routed.Current.StartsWith("Moss (p0) just said to you ")&&!routed.All.Contains(Self.ToString())&&!routed.All.Contains(first.Id!.Value.ToString()),"per-request aliases are stable, and internal GUIDs are not exposed as names");
        var schema=routed.Speech.GetProperty("response_format").GetProperty("json_schema").GetProperty("schema");
        check(schema.GetProperty("required").EnumerateArray().Select(e=>e.GetString()).SequenceEqual(new[]{"speech","leave","to"})&&!schema.GetProperty("additionalProperties").GetBoolean()&&schema.GetProperty("properties").GetProperty("to").GetProperty("enum").EnumerateArray().Select(e=>e.GetString()).SequenceEqual(new[]{"all","p0","p1"}),"typed routing does not change the strict speech schema or recipient enum");

        int invalidBefore=server.Posts.Count;server.Recipient="p9";bool invalidRejected=false;
        try{await Send(server,http,context,true);}catch(ModelResponseException e)when(e.Category=="UnavailableAction"){invalidRejected=true;}
        check(invalidRejected&&server.Posts.Count==invalidBefore+1,"unavailable recipient code is rejected by the existing parser without another request");server.Recipient="p1";

        // The current default and every historical builder ignore the packet.
        var control=await Send(server,http,context,false);var oldStrings=await Send(server,http,context with{SpeechPacket=null},false);
        check(control.Speech.GetRawText()==oldStrings.Speech.GetRawText()&&!control.System.Contains("Your conversation label:"),"default-off current builder serializes exactly the same request with or without a packet");
        var fallback=await Send(server,http,context with{SpeechPacket=null},true);
        check(fallback.Speech.GetRawText()==oldStrings.Speech.GetRawText(),"explicit null packet uses the original string-only fixture path");
        foreach(string mode in new[]{"legacy","previous","v034","v035"})
        {
            var a=await Send(server,http,context,false,control:mode);var b=await Send(server,http,context,true,control:mode);
            check(a.Posts.Select(p=>p.GetRawText()).SequenceEqual(b.Posts.Select(p=>p.GetRawText())),mode+" control is byte-equal with typed switch off or on");
        }
        var actionContext=context with{ConversationMode=false,PlanSocialTurn=false};
        var actionA=await Send(server,http,actionContext,false);var actionB=await Send(server,http,actionContext,true);
        check(actionA.Calls==1&&actionB.Calls==1&&actionB.Decision.Action=="wait"&&actionA.Posts[0].GetRawText()==actionB.Posts[0].GetRawText(),"typed opt-in has no effect on the action-only request");
        var thinkingProfiles=server.Profiles.Select(p=>p with{EnableThinking=true,ReasoningTokenBudget=512}).ToArray();
        var thinkingA=await Send(server,http,context,false,thinkingProfiles);var thinkingB=await Send(server,http,context,true,thinkingProfiles);
        check(new[]{"response_format","temperature","top_p","presence_penalty","max_tokens","enable_thinking","reasoning_effort","chat_template_kwargs"}.All(key=>thinkingA.Speech.GetProperty(key).GetRawText()==thinkingB.Speech.GetProperty(key).GetRawText())&&thinkingB.Budget?.ReasoningTokenAllowance==512&&thinkingB.System.Contains("EXACT OWNER SYSTEM")&&thinkingB.System.Contains("EXACT OWNER SOCIAL"),"owner guidance, Thinking, sampling, output limit and schema are preserved in an ample matched context");

        // Legacy null IDs are scoped to ordinal, not a fabricated message GUID.
        var duplicate=Line(Peer,"A green stone.",0);var legacy=Line(Peer,"A yellow leaf.",1) with{Id=null,Delivery="legacy"};
        var legacyAgain=legacy with{Time=2};var nullLatest=Line(Third,"The wind is cool.",3,Self) with{Id=null,Delivery="legacy"};
        var duplicates=Fixture([duplicate,duplicate,legacy,legacyAgain,nullLatest]);var dedup=await Send(server,http,duplicates,true);
        check(Count(dedup.All,duplicate.Text)==1&&Count(dedup.All,legacy.Text)==2&&Count(dedup.All,nullLatest.Text)==1&&duplicates.SpeechPacket!.Window.Where(l=>l.MessageId==null).Select(l=>l.Ordinal).Distinct().Count()==3&&duplicates.SpeechPacket.LatestOther!.MessageId==null,"same delivered ID deduplicates; distinct null-ID ordinals retain equal text and latest ordinal appears once");
        var privateOwn=Line(Self,"My own quiet thought.",0,Peer) with{Id=null,Delivery="legacy"};
        var ownFallback=Fixture([privateOwn,Line(Peer,"A twig.",1,Third),Line(Third,"A seed.",2,Peer),Line(Peer,"A rock.",3,Third),Line(Third,"A cloud.",4,Peer)]);
        var ownSent=await Send(server,http,ownFallback,true);
        check(ownSent.Messages.Count(m=>Role(m)=="assistant")==1&&Count(ownSent.All,privateOwn.Text)==1,"last-own fallback and the window share one packet ordinal instead of duplicating an assistant turn");

        var report=Line(Peer,"I prefer berries.",0,Self);var ask=Line(Peer,"Do you remember my favorite food?",1,Self);var thirdReport=Line(Third,report.Text,2,Self);
        var attributed=Fixture([report,ask,thirdReport]);var attribution=await Send(server,http,attributed,true);
        check(attributed.TurnState is {} turnState&&turnState.QuestionId==ask.Id&&turnState.Facts.Single().MessageId==report.Id&&attributed.SpeechPacket!.OpenQuestion?.MessageId==ask.Id&&attributed.SpeechPacket.LatestOther?.MessageId==thirdReport.Id,"question and third-party fact derive from real delivered line identities, independently of the latest speaker");
        check(attribution.System.Contains("Moss (p0) earlier said (self-report): \"I prefer berries.\"")&&attribution.Current.Contains("Moss (p1) just said to you \"I prefer berries.\"")&&attribution.Current.Contains("Earlier question from Moss (p0): \"Do you remember my favorite food?\"")&&Count(attribution.All,report.Text)==2&&Count(attribution.All,ask.Text)==1,"fact from questioner and equal text from latest third speaker remain attributed; open question is rendered once");
        var question2=Line(Third,"What is your name?",3,Self);
        var competing=Fixture([report,ask,question2]) with{PlanSocialTurn=true,PlanningKey="typed-check-competing"};
        check(competing.TurnState?.PlanningReason=="competing_questions","competing-question fixture exercises existing optional planner policy");
        var planA=await Send(server,http,competing,false);var planB=await Send(server,http,competing,true);
        check(planA.Calls==2&&planB.Calls==2&&planA.Plans==1&&planB.Plans==1&&planB.Repairs==0&&planA.Posts[0].GetRawText()==planB.Posts[0].GetRawText(),"optional existing planner sees identical legacy input and no new call or repair is introduced");

        // An older addressed line can be outside the six retained records.
        var distant=Line(Peer,"What would you make?",0,Self);
        var privateTail=Enumerable.Range(1,6).Select(i=>Line(i%2==0?Peer:Third,"Side note "+i+".",i,i%2==0?Third:Peer)).ToArray();
        var outside=Fixture(new[]{distant}.Concat(privateTail).ToArray());var oldQuestion=await Send(server,http,outside,true);
        check(outside.SpeechPacket!.Window.All(l=>l.MessageId!=distant.Id)&&outside.SpeechPacket.LatestOther?.MessageId==distant.Id&&outside.SpeechPacket.OpenQuestion?.MessageId==distant.Id&&oldQuestion.Current.Contains(distant.Text)&&Count(oldQuestion.All,distant.Text)==1,"selected addressed question outside the six-line window remains the exact current reference");
        var notMine=Line(Peer,"What food do you prefer?",0,Third);
        var unheard=Line(Third,"UNHEARD SECRET",1,Self,audience:[Third,Peer]);
        var pending=Line(Peer,"PENDING SECRET",2,Self,delivery:"pending",audience:[]);
        var interrupted=Line(Third,"INTERRUPTED SECRET",3,Self,delivery:"interrupted",audience:[]);
        var none=Fixture([notMine,unheard,pending,interrupted]);var noAddressed=await Send(server,http,none,true);
        check(none.SpeechPacket!.Window.Count==1&&none.SpeechPacket.LatestOther==null&&none.SpeechPacket.OpenQuestion==null&&noAddressed.Current.StartsWith("Begin the conversation.")&&!noAddressed.Current.Contains(notMine.Text)&&!noAddressed.All.Contains("SECRET"),"unaddressed audible history does not become current question; pending, interrupted and unheard lines never serialize");
        var distinctNames=new[]{Names[0],Names[1] with{Name="Fern"},Names[2] with{Name="Pine"}};
        var framedNames=new[]{Names[0] with{Name="Férn"},Names[1] with{Name="Pïpe: | \"雪\"\nOther"},Names[2] with{Name="p0"}};
        var framed=Fixture([Line(Peer,"What food do you prefer?",0,Self)],framedNames);
        var framedView=new TypedSpeechView(framed,[framedNames[1],framedNames[2]]);
        string peerLabel=TypedSpeechView.Quote(framedNames[1].Name)+" (p0)",thirdLabel="\"p0\" (p1)";
        check(framedView.Alias(Self)=="Férn"&&framedView.Alias(Peer)==peerLabel&&framedView.Alias(Third)==thirdLabel&&
            !framedView.Alias(Peer).Contains('\n')&&framedView.Code(Peer)=="p0"&&framedView.Code(Third)=="p1",
            "typed labels frame delimiter/control/code-like names without changing ordinary Unicode or recipient identities");
        var framedSent=await Send(server,http,framed,true);
        check(framedSent.Current.StartsWith(peerLabel+" just said to you ")&&framedSent.System.Contains("p0="+peerLabel+", p1="+thirdLabel)&&framedSent.Calls==1&&framedSent.Decision.RecipientId==Third,
            "framed typed labels survive request serialization and preserve the existing recipient mapping");
        var framedControl=await Send(server,http,framed,false);var framedNull=await Send(server,http,framed with{SpeechPacket=null},false);
        check(framedControl.Speech.GetRawText()==framedNull.Speech.GetRawText(),"delimiter name framing has no effect on the default builder");
        var empty=Fixture([],distinctNames) with{ConversationMessage="Fern: STALE LEGACY LINE",RecentOwnSpeech="STALE OWN LINE"};
        var emptySent=await Send(server,http,empty,true);var nullSent=await Send(server,http,empty with{SpeechPacket=null},true);
        check(!emptySent.All.Contains("STALE")&&emptySent.Current.StartsWith("Begin the conversation.")&&nullSent.All.Contains("STALE LEGACY LINE"),"empty packet is authoritative absence, not permission to fall back to stale strings");
        var mutableAudience=new List<Guid>{Self,Peer};var heardCopy=Line(Peer,"A private thought.",0,Self,audience:mutableAudience);
        var immutable=Fixture([heardCopy]);mutableAudience.Clear();
        check(immutable.SpeechPacket!.LatestOther?.Text==heardCopy.Text&&immutable.SpeechPacket.LatestOther.ExplicitAudience&&immutable.SpeechPacket.LatestOther.Delivery=="delivered"&&!heardCopy.WasHeardBy(Self),"projection copies observed delivery provenance without retaining mutable audience lists");

        var longHistory=new[]{Line(Self,new string('x',110),0),Line(Peer,new string('y',110),1),Line(Third,new string('z',110),2),ask with{Time=3},Line(Third,"I saw a cloud.",4,Self)};
        var tight=Fixture(longHistory);var ample=await Send(server,http,tight,true);
        int tightLength=Math.Max(512,ModelRequestPolicy.EstimatePromptTokens(ample.System+ample.Current)+server.Profiles[0].MaxOutputTokens+64);
        var constrained=await Send(server,http,tight,true,server.Profiles.Select(p=>p with{ContextLength=tightLength}).ToArray());
        check(constrained.Messages.Length<ample.Messages.Length&&constrained.Current.Contains(ask.Text)&&constrained.Budget is {} budget&&budget.EstimatedPromptTokens+budget.TotalTokenLimit<=tightLength,"tight context evicts whole history records, retains the exact earlier question and obeys the existing context allowance");

        await WorldChecks(check,server,http);
        await PreviewChecks(check,server,http,2);await PreviewChecks(check,server,http,3);
    }

    internal static async Task RunTaskCardAsync(Action<bool,string> check)
    {
        await using var server=new Loopback();using var http=new HttpClient(new HttpClientHandler{UseProxy=false});
        var names=new[]{Names[0] with{Name="Moss"},Names[1] with{Name="Fern"},Names[2] with{Name="Pine"}};
        var own=Line(Self,"I prefer mushrooms.",0,Peer);var other=Line(Peer,"I enjoy fishing by the pond.",1,Self);
        var question=Line(Peer,"What food do you prefer?",2,Self);
        var context=Fixture([own,other,question,Line(Third,"I like apples.",3,Peer)],names);
        var profiles=server.Profiles.Select(p=>p with{ContextLength=2048,MaxOutputTokens=120}).ToArray();
        var canonical=await Send(server,http,context,false,profiles);
        var typed=await Send(server,http,context,true,profiles);
        server.Replies.Enqueue(own.Text);
        var card=await Send(server,http,context,false,profiles,taskCard:true);
        check(card.Calls==1&&card.Repairs==0&&card.Plans==0&&card.Decision.Message==own.Text&&card.Decision.RecipientId==Peer,
            "task card permits direct own restatement, exact recipient and one ordinary POST");
        check(card.Messages.Length==2&&card.Current.Contains("Focus: Fern asked you")&&card.Current.Contains("Answer about yourself")&&
            card.Current.Contains("your earlier words (your expression, not a verified event): "+TypedSpeechView.Quote(own.Text))&&
            card.Current.Contains("Heard from: Fern")&&card.Current.IndexOf(own.Text,StringComparison.Ordinal)<card.Current.IndexOf("Focus:",StringComparison.Ordinal),
            "task card places the attributed own expression adjacent to the addressed question, not the side remark");
        check(new[]{"response_format","temperature","top_p","presence_penalty","max_tokens","enable_thinking","reasoning_effort","chat_template_kwargs","model"}.All(k=>
            canonical.Speech.GetProperty(k).GetRawText()==card.Speech.GetProperty(k).GetRawText()&&typed.Speech.GetProperty(k).GetRawText()==card.Speech.GetProperty(k).GetRawText())&&
            card.Budget is{VisibleTokenAllowance:120,ReasoningTokenAllowance:0}&&card.Budget.EstimatedPromptTokens+card.Budget.TotalTokenLimit<=2048&&
            card.System==typed.System&&card.System.Contains("EXACT OWNER SYSTEM")&&card.System.Contains("EXACT OWNER SOCIAL"),
            "2048/120 request preserves schema, model, guidance, sampling and allowance");
        var againA=await Send(server,http,context,false,profiles);var againB=await Send(server,http,context,true,profiles);
        check(canonical.Speech.GetRawText()==againA.Speech.GetRawText()&&typed.Speech.GetRawText()==againB.Speech.GetRawText(),
            "canonical and typed controls byte-equal before and after independent candidate request");
        var both=await Send(server,http,context,true,profiles,taskCard:true);
        check(both.Speech.GetRawText()==card.Speech.GetRawText(),"explicit card takes precedence if both evaluation flags set");
        var missing=context with{SpeechPacket=null};
        var fallback=await Send(server,http,missing,false,profiles,taskCard:true);var defaultMissing=await Send(server,http,missing,false,profiles);
        check(fallback.Speech.GetRawText()==defaultMissing.Speech.GetRawText(),"null packet keeps exact string-fixture fallback");
        foreach(string mode in new[]{"legacy","previous","v034","v035"})
        {
            var a=await Send(server,http,context,false,profiles,control:mode);var b=await Send(server,http,context,false,profiles,control:mode,taskCard:true);
            check(a.Posts.Select(p=>p.GetRawText()).SequenceEqual(b.Posts.Select(p=>p.GetRawText())),mode+" precedence unchanged with task card");
        }
        var thinking=server.Profiles.Select(p=>p with{EnableThinking=true,ReasoningTokenBudget=512,MaxOutputTokens=120}).ToArray();
        var thinkingControl=await Send(server,http,context,true,thinking);var thinkingCard=await Send(server,http,context,false,thinking,taskCard:true);
        check(new[]{"response_format","temperature","top_p","presence_penalty","max_tokens","enable_thinking","reasoning_effort","chat_template_kwargs"}.All(k=>
            thinkingControl.Speech.GetProperty(k).GetRawText()==thinkingCard.Speech.GetProperty(k).GetRawText())&&thinkingCard.Budget?.ReasoningTokenAllowance==512,
            "ample context preserves enabled Thinking allowance and transport");
        var action=context with{ConversationMode=false,PlanSocialTurn=false};
        var actionA=await Send(server,http,action,false);var actionB=await Send(server,http,action,false,taskCard:true);
        check(actionA.Posts.Single().GetRawText()==actionB.Posts.Single().GetRawText(),"task card does not alter action-only path");
        var plan=Fixture([own,other,question,Line(Third,"What is your name?",4,Self)],names) with{PlanSocialTurn=true,PlanningKey="task-card-check"};
        var planA=await Send(server,http,plan,true);var planB=await Send(server,http,plan,false,taskCard:true);
        check(planA.Calls==2&&planB.Calls==2&&planA.Plans==1&&planB.Plans==1&&planA.Posts.Where(p=>SchemaName(p)=="social_focus").Select(p=>p.GetRawText())
            .SequenceEqual(planB.Posts.Where(p=>SchemaName(p)=="social_focus").Select(p=>p.GetRawText())),"existing optional planner call/inputs unchanged");

        // A constrained transport may evict whole optional records or lower
        // allowance via the existing policy; it must retain the current task.
        var compact=await Send(server,http,context,false,profiles.Select(p=>p with{ContextLength=1024}).ToArray(),taskCard:true);
        check(compact.Calls==1&&compact.Current.Contains(question.Text)&&compact.Budget is{} limited&&
            limited.EstimatedPromptTokens+limited.TotalTokenLimit<=1024,"task remains grounded under actual constrained provider budget");
        server.Leave=true;server.Replies.Enqueue("");
        var leave=await Send(server,http,context with{CanLeaveConversation=true},false,profiles,taskCard:true);
        check(leave.Calls==1&&leave.Decision.Action=="leave","offered voluntary departure remains a valid choice");
        server.Replies.Enqueue("");bool leaveRejected=false;
        try{await Send(server,http,context,false,profiles,taskCard:true);}catch(ModelResponseException e)when(e.Category=="InvalidSpeech"){leaveRejected=true;}
        check(leaveRejected,"unoffered opening departure stays rejected");server.Leave=false;
        var observationQuestion=Line(Peer,"What have you actually observed or built?",2,Self);
        var evidence=Fixture([observationQuestion],names) with{
            Concern=new PerceptionEvent(Guid.NewGuid(),"discovery",Self,0,0,0,.55f,true,"I noticed a red leaf."),
            SocialMemory="m0: Heard, unverified: Fern reported a bridge.\nm1: My memory: After meditating, I intended to build a bridge."};
        var epistemic=await Send(server,http,evidence,false,profiles,taskCard:true);
        check(epistemic.System.Contains("Observed: I noticed a red leaf.")&&epistemic.System.Contains("Heard, unverified: Fern reported a bridge.")&&
            epistemic.System.Contains("After meditating, I intended to build a bridge.")&&epistemic.Current.Contains("plans and reflections are not completed actions")&&
            epistemic.Current.Contains("admit unknowns"),"actual observation, reported claim and generated intention retain distinct original epistemic labels");
        var framedNames=new[]{names[0],names[1] with{Name="Pïpe: | \"雪\"\nOther"},names[2] with{Name="p0"}};
        server.Recipient="p1";
        var framed=await Send(server,http,Fixture([own,question],framedNames),false,profiles,taskCard:true);
        check(framed.Current.Contains(TypedSpeechView.Quote(framedNames[1].Name)+" (p0)")&&framed.System.Contains("p1=\"p0\" (p1)")&&
            !framed.Current.Contains(Peer.ToString())&&framed.Decision.RecipientId==Third,"candidate identity framing and exact group recipient survive escaped names");
        server.Recipient="p0";
        foreach(string leak in new[]{"Focus: answer about yourself.","Known evidence: your earlier words.","Heard from: Fern."})
        {
            int before=server.Posts.Count;server.Replies.Enqueue(leak);bool rejected=false;
            try{await Send(server,http,context,false,profiles,taskCard:true);}catch(ModelResponseException e)when(e.Category=="InvalidSpeech"){rejected=true;}
            check(rejected&&server.Posts.Count==before+1,"existing scaffold rejection blocks "+leak.Split(':')[0]+" without additional retry");
        }
        server.Recipient="p9";int invalidBefore=server.Posts.Count;bool invalid=false;
        try{await Send(server,http,context,false,profiles,taskCard:true);}catch(ModelResponseException e)when(e.Category=="UnavailableAction"){invalid=true;}
        check(invalid&&server.Posts.Count==invalidBefore+1,"invalid recipient remains rejected without retry");server.Recipient="p0";

        // Real scheduler + delivery path, using the existing disposable pair.
        var pair=P2ConversationRun.MakeWorld("off","preference");var session=pair.Conversations.Single();
        var provider=new LocalInferenceProvider(profiles,http){TaskCardSpeechForEvaluation=true};
        await using var scheduler=new CognitionScheduler(provider,2,2,10);
        int lines=session.Lines.Count;
        check(pair.QueueDecisions(scheduler)==1&&pair.QueueDecisions(scheduler)==0&&pair.Creatures.Count(f=>f.PendingRequest.HasValue)==1,
            "task card ordinary queue reserves exactly one turn owner");
        DecisionResult? result;using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while(!scheduler.TryTake(out result))await Task.Delay(10,timeout.Token);
        check(result!=null&&result.Error==null&&provider.HttpRequests==1&&provider.Retries==0&&pair.Apply(result)&&session.Lines.Count==lines+1,
            "task card loopback reply applied through unchanged world path");
        ConversationFixture.UntilReady(pair,session);
        var line=session.Lines.Last();
        check(line.Delivery=="delivered"&&result!=null&&line.RecipientId==result.Decision?.RecipientId&&line.HeardBy?.Contains(line.RecipientId!.Value)==true,
            "task card delivered line preserves real recipient and hearing audience");
    }

    private static async Task WorldChecks(Action<bool,string> check,Loopback server,HttpClient http)
    {
        // Actual world admission, delivered presentation and join cutoff. No
        // forged TurnState/HeardBy. Select the fixture speaker deterministically
        // only after the real readiness barrier (as GroupConversationChecks).
        var world=new SimulationWorld(new(){InitialPopulation=3,PopulationCap=3,Mode="mock",StartingHunger=0,StartingEnergy=90,Minds=new(){Planning="off"}});world.Props.Clear();world.Foods.Clear();
        for(int i=0;i<world.Creatures.Count;i++){var f=world.Creatures[i];f.Position=f.PreviousPosition=f.Target=world.FindLand(new(760+i*36,490));f.NextDecision=1000;f.Personality=new(.4f,.7f,.8f,.6f,.5f,.8f,.8f);}
        var setup=WorldSnapshots.Capture(world);
        world=WorldSnapshots.Restore(setup with{Creatures=setup.Creatures.Select(f=>f with{Name="Moss"}).ToList()});
        var a=world.Creatures[0];var b=world.Creatures[1];var late=world.Creatures[2];a.FaceTarget=b.Position;
        foreach(var f in world.Creatures)f.NextDecision=1000;
        var opening=world.Capture(a);a.PendingRequest=opening.RequestId;
        check(world.Apply(new(opening,new("speak",a.Position,"typed fixture",b.Id,"I saw a beetle near the pond."))),"real fixture opens a paired conversation");
        var session=world.Conversations.Single();ConversationFixture.UntilReady(world,session);
        var delivered=session.Lines.Single();check(delivered.Delivery=="delivered"&&delivered.WasHeardBy(a.Id)&&delivered.WasHeardBy(b.Id),"headless presentation delivered the opening to the original pair");
        late.Position=world.FindLand(session.Center+new Vector2(32,0));late.FaceTarget=session.Center;
        check(world.JoinConversation(late.Id,session.Id),"real late join enters the session");
        check(world.Capture(late).SpeechPacket!.Window.All(l=>l.MessageId!=delivered.Id),"late join packet cannot read a prejoin line, even if an observer had heard it");
        for(int i=0;i<240&&session.Joining.Contains(late.Id);i++)world.Step(.05f);
        check(!session.Joining.Contains(late.Id),"late join physically reaches its seat");
        ConversationLine Say(Frong speaker,string text,Guid? recipient,bool deliver=true)
        {
            ConversationFixture.UntilReady(world,session);session.NextSpeakerId=speaker.Id;var c=world.Capture(speaker);speaker.PendingRequest=c.RequestId;
            if(!world.Apply(new(c,new("speak",speaker.Position,"typed fixture",recipient,text))))throw new InvalidOperationException("real fixture speech rejected: "+text);
            if(deliver)ConversationFixture.UntilReady(world,session);return session.Lines.Last();
        }
        var pending=Say(b,"A sentence that should not be heard.",a.Id,false);
        check(pending.Delivery=="pending"&&world.Capture(a).SpeechPacket!.Window.All(l=>l.MessageId!=pending.Id),"actual accepted but pending speech is absent from capture");
        check(world.TakeConversationPresentations().Single().MessageId==pending.Id,"actual pending line was submitted for presentation");
        world.AdvanceConversationPresentation(4.6,playback:_=>SpeechPlayback.Interrupted);ConversationFixture.UntilReady(world,session);
        check(session.Lines.Last().Delivery=="interrupted"&&world.Capture(a).SpeechPacket!.Window.All(l=>l.MessageId!=pending.Id),"actual interrupted presentation remains absent from capture");
        var question=Say(b,"What would you make?",a.Id);var departed=Say(late,"I picked a red leaf.",a.Id);
        check(question.WasHeardBy(a.Id)&&departed.WasHeardBy(a.Id)&&world.LeaveConversation(late.Id)&&world.Conversations.Contains(session),"departing speaker leaves behind only actual delivered history");
        var captured=world.Capture(a);check(captured.SpeechPacket!.Window.Any(l=>l.MessageId==departed.Id)&&captured.SpeechPacket.LatestOther?.MessageId==question.Id&&captured.GroupMembers!.All(p=>p.Id!=late.Id),"Capture retains departed speaker history without treating them as current active addressee");
        server.Recipient="p0";var routed=await Send(server,http,captured,true);
        check(routed.Messages.Any(m=>Role(m)=="user"&&Content(m).Contains(departed.Text))&&routed.Current.Contains(question.Text)&&routed.Decision.RecipientId==b.Id,"departed speaker serializes as user history and cannot be selected as active recipient");
        var snapshot=WorldSnapshots.Capture(world);var savedJson=JsonSerializer.Serialize(snapshot);var restored=WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(savedJson)!);
        var after=restored.Capture(restored.Creatures.Single(f=>f.Id==a.Id));
        check(!savedJson.Contains("SpeechPacket")&&after.SpeechPacket!.Window.SequenceEqual(captured.SpeechPacket.Window)&&after.SpeechPacket.LatestOther==captured.SpeechPacket.LatestOther&&after.SpeechPacket.OpenQuestion==captured.SpeechPacket.OpenQuestion,"v3 save/reload reconstructs the delivered packet from existing ledger, with no saved packet field");

        var pair=P2ConversationRun.MakeWorld("off","preference");var provider=new LocalInferenceProvider(server.Profiles,http){TypedSpeechForEvaluation=true};
        await using var scheduler=new CognitionScheduler(provider,2,2,10);
        int posts=server.Posts.Count;int enqueued=pair.QueueDecisions(scheduler);int repeated=pair.QueueDecisions(scheduler);
        check(enqueued==1&&repeated==0&&pair.Creatures.Count(f=>f.PendingRequest.HasValue)==1,"ordinary scheduler still reserves one request for the active turn");
        DecisionResult? result=null;using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));while(!scheduler.TryTake(out result))await Task.Delay(10,timeout.Token);
        check(result!=null&&result.Error==null&&provider.HttpRequests==1&&provider.Retries==0&&server.Posts.Count==posts+1&&pair.Apply(result),"one queued typed turn makes one actual loopback POST and is accepted through unchanged game admission");
    }

    private static async Task PreviewChecks(Action<bool,string> check,Loopback server,HttpClient http,int participants)
    {
        int turns=participants+2,before=server.Posts.Count;server.Recipient=participants==2?"p0":"p1";
        foreach(string text in new[]{"I like the quiet clearing.","We could make a small shelter.","My favorite flower is yellow.","I wonder where rain comes from.","A warm bed would feel nice."}.Take(turns))server.Replies.Enqueue(text);
        string root=Path.Combine(Path.GetTempPath(),"fronglet-typed-preview-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            var settings=new WorldSettings{Mode="real",Seed=123,StartingHunger=10,StartingEnergy=90,Minds=new(){Planning="off"}};
            var speakers=ConversationPreviewSession.Participants(settings,server.Profiles,participants);var messages=new List<ChatPreviewMessage>();
            var session=new ConversationPreviewSession(new(){Acquire=()=>BackendWorkloadLock.AcquireAt(Path.Combine(root,"lock")),Prepare=(_,_,_)=>Task.CompletedTask,Release=_=>Task.CompletedTask,Provider=p=>new LocalInferenceProvider(p,http){TypedSpeechForEvaluation=true}});
            var result=await session.RunAsync(settings,server.Profiles,participants,turns,(m,_)=>{messages.Add(m);return Task.CompletedTask;},null,default);
            var posts=server.Posts.ToArray().Skip(before).ToArray();var speech=posts.Where(p=>SchemaName(p)=="frong_speech").ToArray();
            check(result.Accepted==turns&&result.Attempts==turns&&speech.Length==turns&&posts.Count(p=>SchemaName(p)=="self_review")==participants&&result.Summaries?.Count==participants&&!session.CleanupPending,"preview "+participants+" participants retains accepted turns and existing explicit summary path, with no extra speech call");
            for(int i=0;i<turns;i++)
            {
                var actor=messages[i].Speaker;var peers=speakers.Where(p=>p.Id!=actor.Id).ToArray();var expected=peers[participants==2?0:1].Id;
                var body=speech[i].GetProperty("messages").EnumerateArray().ToArray();var latest=messages.Take(i).LastOrDefault(m=>m.Speaker.Id!=actor.Id&&(m.Recipient==null||m.Recipient==actor.Id));
                check(messages[i].Recipient==expected&&Content(body[0]).Contains("First meeting; no earlier shared history or world observations.")&&(latest==null?Content(body[^1]).StartsWith("Begin the conversation."):Content(body[^1]).Contains(latest.Text)),"preview "+participants+" turn "+i+" uses accepted addressed speech and exact pN recipient");
            }
            check(speech.Skip(participants).Any(p=>p.GetProperty("messages").EnumerateArray().Any(m=>Role(m)=="assistant")),"preview "+participants+" retains own accepted turns as assistant roles");
        }
        finally{Directory.Delete(root,true);}
    }

    private sealed class Loopback:IAsyncDisposable
    {
        private readonly HttpListener _listener=new();private readonly Task _loop;
        internal readonly ConcurrentQueue<JsonElement> Posts=new();internal readonly ConcurrentQueue<string> Replies=new();
        internal string Recipient="p0";internal bool Leave;
        internal ModelProfile[] Profiles {get;}
        internal Loopback()
        {
            var reservation=new TcpListener(IPAddress.Loopback,0);reservation.Start();int port=((IPEndPoint)reservation.LocalEndpoint).Port;reservation.Stop();
            string endpoint=$"http://127.0.0.1:{port}";_listener.Prefixes.Add(endpoint+"/");_listener.Start();
            Profiles=new[]{"ground-default","sun-default"}.Select(id=>new ModelProfile{RegistryId=id,ApiModelId="typed-fixture-"+id,Endpoint=endpoint+"/v1",ResponseMode="schema",ContextLength=8192,MaxOutputTokens=180,MaxFrongs=4,SystemPrompt="EXACT OWNER SYSTEM",SocialPrompt="EXACT OWNER SOCIAL"}).ToArray();
            _loop=Listen();
        }
        private async Task Listen()
        {
            while(true)
            {
                HttpListenerContext context;try{context=await _listener.GetContextAsync();}catch(Exception e)when(e is HttpListenerException or ObjectDisposedException){break;}
                try
                {
                    string body;
                    if(context.Request.HttpMethod=="GET")body=JsonSerializer.Serialize(new{data=Profiles.Select(p=>new{id=p.ApiModelId})});
                    else
                    {
                        using var reader=new StreamReader(context.Request.InputStream);using var request=JsonDocument.Parse(await reader.ReadToEndAsync());var post=request.RootElement.Clone();Posts.Enqueue(post);
                        string visible=SchemaName(post) switch
                        {
                            "frong_action"=>"{\"action\":\"wait\"}",
                            "frong_speech"=>JsonSerializer.Serialize(new{speech=Replies.TryDequeue(out var reply)?reply:"I could look for a quiet clearing.",leave=Leave,to=Recipient}),
                            "social_focus"=>"{\"goal\":\"answer\",\"memory\":\"none\"}",
                            "self_review"=>"{\"goal\":\"remember\",\"summary\":\"We shared some thoughts.\"}",
                            _=>throw new InvalidOperationException("unexpected fixture schema")
                        };
                        body=JsonSerializer.Serialize(new{model=post.GetProperty("model").GetString(),choices=new[]{new{finish_reason="stop",message=new{content=visible}}},usage=new{prompt_tokens=20,completion_tokens=10,completion_tokens_details=new{reasoning_tokens=0}}});
                    }
                    byte[] bytes=Encoding.UTF8.GetBytes(body);context.Response.ContentType="application/json";context.Response.ContentLength64=bytes.Length;await context.Response.OutputStream.WriteAsync(bytes);context.Response.Close();
                }
                catch{context.Response.Abort();throw;}
            }
        }
        public async ValueTask DisposeAsync(){_listener.Stop();try{await _loop;}finally{_listener.Close();}}
    }
}
