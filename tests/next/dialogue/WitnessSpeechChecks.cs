using Fronglet.Inference;
using Fronglet.Simulation;

internal static partial class TypedSpeechRoutingChecks
{
    internal static async Task RunWitnessAsync(Action<bool,string> check)
    {
        await using var server=new Loopback();using var http=new HttpClient(new HttpClientHandler{UseProxy=false});
        var profiles=server.Profiles.Select(p=>p with {ContextLength=2048,MaxOutputTokens=120}).ToArray();
        var names=new[]{Names[0] with{Name="Moss"},Names[1] with{Name="Fern"},Names[2] with{Name="Pine"}};
        var own=Line(Self,"I prefer mushrooms.",0,Peer);var ask=Line(Peer,"I found a smooth stone. What food do you prefer?",1,Self);
        var intro=Line(Peer,"What would you like to learn about me?",0,Self);
        PerceptionEvent Event(string kind,bool direct,string text,Guid? source=null)=>new(Guid.NewGuid(),kind,null,0,0,1,.6f,direct,text,source);
        var discovery=Event("discovery",true,"A red leaf fell.");var report=Event("reported_claim",false,"There may be a bridge.",Peer);
        var idea=Event("self_review",true,"I intended to build a bridge. PRIVATE_REFLECTION");var noise=Event("living",true,"An unrelated neighbour. PRIVATE_OTHER");
        DecisionContext Context(ConversationLine[] lines,PerceptionEvent[] rows,PerceivedFrong[]? nn=null)
        {
            nn??=names;var context=Fixture(lines,nn);var latest=lines.LastOrDefault(l=>l.WasHeardBy(Self)&&l.SpeakerId!=Self&&(l.RecipientId==null||l.RecipientId==Self));
            return context with {PreviewMode=false,SpeechPacket=TypedSpeechPacket.Project(Self,lines,latest,context.TurnState,id=>nn.FirstOrDefault(x=>x.Id==id)?.Name,journal:rows)};
        }
        var c=Context([intro,own,ask],[]);var baseline=await Send(server,http,c,false,profiles);
        var witness=await Send(server,http,c,false,profiles,witness:true);
        check(witness.Current.Contains("What food do you prefer?")&&!witness.All.Contains("smooth stone")&&!witness.All.Contains(intro.Text)&&witness.Current.Contains(own.Text),"witness mixed utterance: only final clearly separated question and the correctly attributed earlier preference reach the served request");
        check(witness.Repairs==0&&witness.Calls==1&&witness.Plans==0&&witness.Decision.RecipientId==Peer,"single real provider route, unchanged turn owner and recipient mapping; no new model decision");
        check(witness.System.Contains("EXACT OWNER SYSTEM")&&witness.System.Contains("EXACT OWNER SOCIAL")&&
            new[]{"model","response_format","max_tokens","temperature","top_p","enable_thinking","presence_penalty","reasoning_effort","chat_template_kwargs"}.All(k=>baseline.Speech.GetProperty(k).GetRawText()==witness.Speech.GetProperty(k).GetRawText()),"both guides, selected registry/model, sampler, thinking, leave/recipient schema and configured budget preserved");
        foreach(var mode in new[]{"typed","task-card","grounded","previous","v035","v034","legacy"}){
            Task<Sent> Request(bool flag)=>Send(server,http,c,mode=="typed",profiles,mode,mode=="task-card",mode=="grounded",flag);
            var expected=await Request(false);var actual=await Request(true);
            check(actual.Speech.GetRawText()==expected.Speech.GetRawText(),"existing "+mode+" builder takes priority byte for byte");
        }
        var noPacket=c with{SpeechPacket=null};var old=await Send(server,http,noPacket,false,profiles);var absent=await Send(server,http,noPacket,false,profiles,witness:true);
        check(old.Speech.GetRawText()==absent.Speech.GetRawText(),"missing packet preserves canonical string control");
        var done=Context([Line(Peer,"What would you make?",0,Self),Line(Self,"I would make a fishing rod.",1,Peer),Line(Peer,"The pond is calm today.",2,Self)],[]);
        var closed=await Send(server,http,done,false,profiles,witness:true);
        check(closed.Current.Contains("pond is calm")&&!closed.All.Contains("fishing rod")&&!closed.All.Contains("What would you make"),"an answered question and its reply cannot distract a new live turn");
        var newQuestion=Line(Peer,"What have you actually observed or built?",2,Self);
        var various=Context([intro,newQuestion],[discovery,report,idea,noise]);
        var evidence=await Send(server,http,various,false,profiles,witness:true);
        check(evidence.Current.Contains("You directly noticed:")&&evidence.Current.Contains(discovery.Description)&&evidence.Current.Contains("Only a report from Fern:")&&evidence.Current.Contains(report.Description)&&!evidence.All.Contains("PRIVATE_")&&!evidence.All.Contains(intro.Text),"witnessed, heard and generated data stay distinct on actual serialized POST; unrelated greetings absent");
        var unverified=Context([intro,newQuestion with{Text="Do you remember when we built the bridge together?"}],[discovery,report,idea]);
        var unproven=await Send(server,http,unverified,false,profiles,witness:true);
        check(unproven.Current.Contains(report.Description)&&unproven.Current.Contains("No matching personal observation")&&!unproven.Current.Contains(discovery.Description)&&!unproven.Current.Contains(idea.Description),"specific bridge claim never borrows a different observation or reflection as proof");
        var refusal=Context([intro,newQuestion with{Text="Did you deliver the food?"}],[]) with{ActionOutcome="The recipient declined the food. Nothing was transferred."};
        var refusalPost=await Send(server,http,refusal,false,profiles,witness:true);
        check(refusalPost.Current.Contains(refusal.ActionOutcome)&&refusalPost.Current.Contains("recorded outcome (possibly unsuccessful)")&&!refusalPost.Current.Contains("completed action:")&&!refusalPost.Current.Contains("No matching personal observation"),"verified refusal rendered as an outcome, not completion, success or absence of known evidence");
        var changed=Context([intro,newQuestion],[discovery,report,idea with{Description="DIFFERENT_PRIVATE"},noise]);
        check((await Send(server,http,changed,false,profiles,witness:true)).Speech.GetRawText()==evidence.Speech.GetRawText(),"changing only unsupported source kinds does not change actor-visible request");
        var hidden=Context([Line(Third,"I saw a purple bird.",0,Peer,delivery:"interrupted",audience:[]),ask],[]);
        check(!(await Send(server,http,hidden,false,profiles,witness:true)).All.Contains("purple bird"),"interrupted and unaddressed content cannot become a question or world evidence");
        var tests=Enumerable.Range(0,100).Select(i=>Event("discovery",true,"material "+i)).Append(report).Append(report).ToArray();
        var bounded=WitnessTurn.Capture(tests);check(bounded.Length==4&&bounded.Count(x=>x.Kind=="heard")==1&&bounded.Any(x=>x.Text=="material 99")&&bounded.All(x=>x.Text!="material 10"),"bounded last-32 scan, at most three per source class, duplicate IDs suppressed");
        check(WitnessTurn.Capture([Event("discovery",false,"forged"),Event("unknown",true,"unknown"),Event("self_review",true,"plan")]).Length==0,"ambiguous records, generated reflection and unverified discovery excluded");
        var same=Context([Line(Peer,"What would you make?",0,Self)],[],Names);
        server.Replies.Enqueue("I am Moss. I would make a pot.");var named=await Send(server,http,same,false,profiles,witness:true);
        check(named.Repairs==0&&named.Calls==1&&named.System.Contains("Moss (self)")&&named.System.Contains("Moss (p0)"),"own name shared by a peer does not cause a false identity repair; recipient aliases distinct");
        foreach(var scaffold in new[]{"As an AI, I have no preferences.","Only a report: a bridge.","You directly noticed: the leaf."}){
            int n=server.Posts.Count;server.Replies.Enqueue(scaffold);bool failed=false;try{_=await Send(server,http,c,false,profiles,witness:true);}catch(ModelResponseException e)when(e.Category=="InvalidSpeech"){failed=true;}
            check(failed&&server.Posts.Count==n+1,"explicit disclaimer/label rejected after one dispatch, without fabricated substitute or retry");
        }
        server.Replies.Enqueue("I wonder what AI means.");check((await Send(server,http,c,false,profiles,witness:true)).Decision.Message=="I wonder what AI means.","ordinary discussion is not rejected merely for the word AI");
        check(WitnessTurn.Focus("First? Second?")=="First? Second?"&&WitnessTurn.Focus("She said, \"Go!\" What now?").Contains("She said"),"ambiguous multiple/quoted punctuation does not invent a different question");
        var planView=new TypedSpeechView(done,[names[1],names[2]],witness:true){WitnessPlanGoal="clarify"};
        string PlanText(DecisionContext x,TypedSpeechView v)=>System.Text.Json.JsonSerializer.Serialize(WitnessTurn.Messages(x,profiles[0],"Configured system. ","",v));
        check(PlanText(done,planView).Contains("You could ask what they meant."),"only a recognized non-factual plan goal can guide a non-question reply");
        planView.WitnessPlanGoal="I secretly built a bridge.";
        check(!PlanText(done,planView).Contains("secretly built"),"arbitrary generated plan prose cannot become a completed event");
        foreach(var p in profiles){
            var focused=await Send(server,http,c with {ModelProfile=p.RegistryId},false,profiles.Select(k=>k with{ContextLength=1024}).ToArray(),witness:true);
            check(focused.Budget is{} b&&b.EstimatedPromptTokens+b.TotalTokenLimit<=1024&&b.VisibleTokenAllowance==120&&focused.Current.Contains(own.Text),p.RegistryId+": effective bounded provider budget recorded without altering the visible allowance");
        }
    }
}
