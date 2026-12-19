using System.Net;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using System.Numerics;

public static class LocalProviderChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        ModelProfile[] Profiles(int max=120,int timeout=2)=>[new(){RegistryId="ground-default",ApiModelId="ground-model",Endpoint="http://127.0.0.1:9999/v1",MaxOutputTokens=max,RequestTimeoutSeconds=timeout,ConcurrencyLimit=1},new(){RegistryId="sun-default",ApiModelId="sun-model",Endpoint="http://127.0.0.1:9999/v1",MaxOutputTokens=max,RequestTimeoutSeconds=timeout,ConcurrencyLimit=1}];
        DecisionContext Context(bool talk=false)=>new(Guid.NewGuid(),Guid.NewGuid(),0,30,100,new(0,0),null,new(20,20),talk?new(Guid.NewGuid(),"Neighbor","sun"):null,ModelProfile:"ground-default",ConversationMode:talk);
        HttpResponseMessage Envelope(string content,string finish="stop",string model="ground-model",bool usage=true)=>new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model,choices=new[]{new{finish_reason=finish,message=new{content}}},usage=usage?new{prompt_tokens=20,completion_tokens=7,completion_tokens_details=new{reasoning_tokens=0}}:null}),Encoding.UTF8,"application/json")};
        async Task<string?> Failure(Func<Task> operation){try{await operation();return null;}catch(ModelResponseException failure){return failure.Category;}catch(OperationCanceledException){return "Cancelled";}}

        string longReply="I enjoy looking for berries near the trees.\nWould you like to come with me and tell me which food you prefer, so we can choose something together?";
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope(JsonSerializer.Serialize(new{speech=longReply,leave=false,to="all"})))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(512),http);var reply=await provider.DecideAsync(Context(true) with{SpeechCharacterLimit=4096,PreviewMode=true},default);
            using var body=JsonDocument.Parse(transport.Bodies.Single());
            check(reply.Message==longReply&&body.RootElement.GetProperty("max_tokens").GetInt32()==180&&body.RootElement.GetProperty("response_format").GetProperty("json_schema").GetProperty("schema").GetProperty("properties").GetProperty("speech").GetProperty("maxLength").GetInt32()==1440,"preview preserves complete replies within the 180-token speech ceiling even when 512 is selected");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope(JsonSerializer.Serialize(new{speech=longReply,leave=false,to="all"})))))
        using(var http=new HttpClient(transport))
        {var provider=new LocalInferenceProvider(Profiles(512),http);check(await Failure(()=>provider.DecideAsync(Context(true),default))=="InvalidSpeech","gameplay speech retains its bounded short-message validation");}
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope(JsonSerializer.Serialize(new{speech=number==1?"Hello. I am curious. What do you enjoy? Tell me more.":"I enjoy learning. What interests you?",leave=false,to="all"})))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(512),http);var reply=await provider.DecideAsync(Context(true) with{SpeechCharacterLimit=1440},default);
            check(provider.Retries==0&&reply.Message=="Hello. I am curious. What do you enjoy? Tell me more."&&transport.Bodies.All(b=>JsonDocument.Parse(b).RootElement.GetProperty("max_tokens").GetInt32()<=180),"the three-sentence goal never rejects or cuts a complete four-sentence reply within the token budget");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope(JsonSerializer.Serialize(new{speech="I enjoy learning. What interests you?",leave=false,to="all"})))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(512).Select(p=>p with{ContextLength=8192,EnableThinking=true,ReasoningTokenBudget=4096}).ToArray(),http);await provider.DecideAsync(Context(true) with{SpeechCharacterLimit=1440},default);
            var budget=provider.LastRequestBudget;check(budget?.VisibleTokenAllowance==180&&budget.ReasoningTokenAllowance==4096,"the speech cap preserves the separate selected 4096-token reasoning allowance");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope(JsonSerializer.Serialize(new{speech="I enjoy fishing. What do you enjoy?",leave=false,to="all"})))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);var c=Context(true) with{ConversationMessage="Neighbor: What do you enjoy?"};await provider.DecideAsync(c,default);
            using var body=JsonDocument.Parse(transport.Bodies.Single());string task=body.RootElement.GetProperty("messages").EnumerateArray().Last().GetProperty("content").GetString()!;
            check(task.Contains("First answer their question about yourself")&&task.Contains("Do not return their question"),"the latest question carries a direct answer-first instruction instead of encouraging a repeated question");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest){Content=new StringContent("{\"error\":{\"message\":\"Context size has been exceeded.\"}}",Encoding.UTF8,"application/json")})))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);string? category=await Failure(()=>provider.DecideAsync(Context(),default));
            check(category=="ContextExceeded"&&provider.LastFailure!.Message.Contains("HTTP 400")&&provider.LastFailure.Message.Contains("Context size")&&provider.LastFailure.Stage=="action","context rejection retains model, HTTP status, server explanation and request stage");
        }
        using(var transport=new Stub(async(request,number,token)=>{await Task.Delay(650,token);return Envelope("{\"action\":\"wait\"}");}))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(timeout:1),http);await Task.WhenAll(provider.DecideAsync(Context(),default),provider.DecideAsync(Context(),default));
            check(provider.Completed==2&&provider.Failed==0&&provider.HttpRequests==2,"waiting for a model slot does not consume the following request's network deadline");
        }
        using(var transport=new Stub(async(request,number,token)=>{await Task.Delay(650,token);return Envelope(number==1?"{\"action\":\"speak\"}":"{\"speech\":\"Hello\",\"leave\":false,\"to\":\"all\"}");}))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(timeout:1),http);await provider.DecideAsync(Context() with{Nearby=new(Guid.NewGuid(),"Neighbor","sun"),SocialOpportunity=true},default);
            check(provider.Completed==1&&provider.HttpRequests==2&&provider.Failed==0,"action and speech each receive their configured request deadline instead of sharing an exhausted timer");
        }
        using(var transport=new Stub((request,number,token)=>throw new HttpRequestException("Connection refused by the local API.")))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);await using var scheduler=new CognitionScheduler(provider,1,2,4);scheduler.TryEnqueue(Context());DecisionResult? result=null;
            for(int i=0;i<100&&result==null;i++){scheduler.TryTake(out result);if(result==null)await Task.Delay(5);}
            check(result?.Error=="ConnectionFailed"&&result.ErrorDetail!.Contains("Connection refused")&&result.ErrorDetail.Contains("ground-model"),"scheduler keeps actionable transport details instead of exposing a generic exception name");
        }

        using(var transport=new Stub(async(request,number,token)=>{await Task.Yield();return Envelope(number==1?"{\"action\":\"speak\"}":"{\"speech\":\"Hello friend\",\"leave\":false,\"to\":\"all\"}");}))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);var context=Context() with{Nearby=new(Guid.NewGuid(),"Neighbor","sun"),SocialOpportunity=true};var decision=await provider.DecideAsync(context,default);
            check(decision.Action=="speak"&&decision.Message=="Hello friend"&&provider.Completed==1&&provider.HttpRequests==2&&transport.Calls==2,"provider distinguishes one completed decision from its two actual action/speech HTTP calls");
            check(provider.InputTokens==40&&provider.TotalOutputTokens==14&&provider.OutputTokens==14&&provider.ReasoningTokens==0,"provider counts every reported action and speech token exactly once");
            using var speechRequest=JsonDocument.Parse(transport.Bodies[1]);var schema=speechRequest.RootElement.GetProperty("response_format").GetProperty("json_schema").GetProperty("schema").GetProperty("properties");
            check(schema.GetProperty("leave").GetProperty("enum").GetArrayLength()==1&&!schema.GetProperty("leave").GetProperty("enum")[0].GetBoolean(),"opening speech schema forbids leaving before a conversation has begun");
            check(schema.GetProperty("speech").GetProperty("minLength").GetInt32()==1,"opening speech requires visible text in the schema as well as the response validator");
            check(transport.Bodies.Select(body=>JsonDocument.Parse(body).RootElement.GetProperty("max_tokens").GetInt32()).All(budget=>budget<=120),"all action and speech requests respect the configured output token cap");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope(number==1?"not JSON":"{\"action\":\"wait\"}"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);var result=await provider.DecideAsync(Context(),default);
            check(result.Action=="wait"&&provider.HttpRequests==2&&provider.Retries==1&&provider.Failed==0&&provider.ResponseFailures.GetValueOrDefault("InvalidJson")==1,"malformed visible JSON receives one explicit counted retry and records the recovered cause");
            check(provider.InputTokens==40&&provider.TotalOutputTokens==14,"usage from malformed responses and recovery attempts remains included");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope(number==1?"{\"speech\":":"{\"speech\":\"Hello\",\"leave\":false,\"to\":\"all\"}",number==1?"length":"stop"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);var result=await provider.DecideAsync(Context(true) with{SpeechCharacterLimit=100},default);
            using var first=JsonDocument.Parse(transport.Bodies[0]);using var retry=JsonDocument.Parse(transport.Bodies[1]);
            check(result.Action=="speak"&&provider.Retries==1&&provider.ResponseFailures.GetValueOrDefault("TruncatedModelResponse")==1&&first.RootElement.GetProperty("max_tokens").GetInt32()<retry.RootElement.GetProperty("max_tokens").GetInt32()&&retry.RootElement.GetProperty("max_tokens").GetInt32()==120,"truncated speech can use remaining configured budget once without raising the user limit");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope("{",finish:"length"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(16),http);string? failure=await Failure(()=>provider.DecideAsync(Context(true),default));
            check(failure=="TruncatedModelResponse"&&provider.Retries==0&&provider.HttpRequests==1&&provider.FailureReasons.GetValueOrDefault("TruncatedModelResponse")==1&&provider.LastFailure?.Stage=="speech","an exhausted configured budget fails visibly instead of silently increasing tokens or substituting an action");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope("{\"action\":\"sleep\"}"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);string? failure=await Failure(()=>provider.DecideAsync(Context(),default));
            check(failure=="UnavailableAction"&&provider.Retries==0&&provider.Completed==0&&provider.Failed==1,"unavailable actions are rejected without autocorrection or retry");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope("{\"action\":\"wait\"}",model:"substituted-model"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);string? failure=await Failure(()=>provider.DecideAsync(Context(),default));
            check(failure=="ModelMismatch"&&provider.HttpRequests==1&&provider.Retries==0&&provider.FailureReasons.GetValueOrDefault("ModelMismatch")==1,"model substitution has a distinct failure category and is never retried as another model");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope("{\"action\":\"wait\"}",usage:false))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);await provider.DecideAsync(Context(),default);
            check(provider.InputTokens==null&&provider.TotalOutputTokens==null&&provider.ReasoningTokens==null&&provider.OutputTokens==0,"missing usage remains unknown instead of invented zero totals");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope(number==1?"{\"action\":\"speak\"}":"{\"speech\":\"Hello\",\"leave\":false,\"to\":\"all\"}",usage:number==1))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);await provider.DecideAsync(Context() with{Nearby=new(Guid.NewGuid(),"Neighbor","sun"),SocialOpportunity=true},default);
            check(provider.InputTokens==null&&provider.TotalOutputTokens==null&&provider.ReportedInputTokens==20&&provider.OutputTokens==7,"partial usage exposes known subtotals while keeping complete totals unknown");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);string? category=await Failure(()=>provider.DecideAsync(Context(),default));
            check(category=="Http503"&&provider.FailureReasons.GetValueOrDefault("Http503")==1&&provider.HttpRequests==1&&provider.Retries==0&&provider.InputTokens==null,"HTTP failures retain their status with unknown usage and no hidden retry");
        }
        using(var transport=new Stub(async(request,number,token)=>{await Task.Delay(Timeout.Infinite,token);return Envelope("{}");}))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(timeout:1),http);await Failure(()=>provider.DecideAsync(Context(),default));
            check(provider.FailureReasons.GetValueOrDefault("Timeout")==1&&provider.HttpRequests==1&&provider.LastFailure?.Category=="Timeout","provider deadlines are distinguished from owner or scheduler cancellation");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope("{}"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);using var cancelled=new CancellationTokenSource();cancelled.Cancel();await Failure(()=>provider.DecideAsync(Context(),cancelled.Token));
            check(provider.FailureReasons.GetValueOrDefault("Cancelled")==1&&provider.HttpRequests==0&&transport.Calls==0,"cancellation before semaphore admission sends no HTTP request and remains explicitly classified");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope("{\"speech\":\"Still talking\",\"leave\":true,\"to\":\"all\"}"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);var decision=await provider.DecideAsync(Context(true),default);
            check(decision.Action=="leave"&&decision.Message=="Still talking"&&provider.Retries==0&&provider.Completed==1,"valid leaving intent may retain its farewell without rewriting the action or speech");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(Envelope("{\"speech\":\"Hello\",\"leave\":false,\"to\":\"p99\"}"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);string? failure=await Failure(()=>provider.DecideAsync(Context(true),default));
            check(failure=="UnavailableAction"&&provider.Retries==0,"speech cannot address an invented or unavailable group recipient");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(number<=2?Envelope("bad JSON"):Envelope("{\"action\":\"wait\"}"))))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);string? failure=await Failure(()=>provider.DecideAsync(Context(),default));var next=await provider.DecideAsync(Context(),default);
            check(failure=="InvalidJson"&&provider.Retries==1&&provider.Failed==1&&provider.Completed==1&&next.Action=="wait"&&provider.HttpRequests==3,"per-profile admission releases after a failed retry so later decisions can proceed");
        }
        using(var transport=new Stub((request,number,token)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model="ground-model",choices=new[]{new{finish_reason="stop",message=new{content="not JSON",reasoning_content="{\"action\":\"wait\"}"}}}}),Encoding.UTF8,"application/json")})))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(Profiles(),http);string? failure=await Failure(()=>provider.DecideAsync(Context(),default));
            check(failure=="InvalidJson"&&provider.Completed==0&&provider.HttpRequests==2,"hidden reasoning is never parsed as a substitute for visible invalid output");
        }
        await V004ProviderChecks.RunAsync(check);
    }
    private sealed class Stub(Func<HttpRequestMessage,int,CancellationToken,Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        public int Calls {get;private set;}
        public List<string> Bodies {get;}=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {Calls++;Bodies.Add(request.Content==null?"":await request.Content.ReadAsStringAsync(cancellationToken));return await reply(request,Calls,cancellationToken);}
    }
}
