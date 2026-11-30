using System.Collections.Concurrent;
using System.Text.Json;
namespace Fronglet.Inference;

public sealed partial class LocalInferenceProvider
{
    private DecisionContext CompactSocialContext(DecisionContext c,ModelProfile profile)
    {
        if(c.SocialMemory.Length==0)return c;
        // Keep factual relationship context and highest ranked complete records.
        // This does no inference, and never truncates the owner's system guidance.
        int context=_loadedContexts.GetValueOrDefault(profile.RegistryId,profile.ContextLength);
        string own=c.RecentOwnSpeech.Length>240?c.RecentOwnSpeech[^240..]:c.RecentOwnSpeech;
        string novelty=c.SocialNovelty.Length>260?c.SocialNovelty[..260]:c.SocialNovelty;
        var stripped=c with{RecentMemory=null,RecentOwnSpeech=own,SocialNovelty=novelty};
        string fixedText=profile.SystemPrompt+profile.SocialPrompt+c.ConversationMessage+c.Awareness+c.Personality+own+novelty+c.Name+c.Nearby?.Name+string.Join("",c.GroupMembers?.Select(p=>p.Name)??[]);
        int available=(context-Math.Min(profile.MaxOutputTokens,192)-(profile.EnableThinking?Math.Min(profile.ReasoningTokenBudget,512):0)-64)*2-System.Text.Encoding.UTF8.GetByteCount(fixedText)-1400;
        var lines=c.SocialMemory.Split('\n');var kept=new List<string>();if(lines.Length>0)kept.Add(lines[0]);int bytes=System.Text.Encoding.UTF8.GetByteCount(string.Join("\n",kept));
        foreach(var line in lines.Skip(1))if(line.StartsWith('m')&&line.Contains(": ")&&bytes+System.Text.Encoding.UTF8.GetByteCount(line)+1<=available){kept.Add(line);bytes+=System.Text.Encoding.UTF8.GetByteCount(line)+1;}
        var keys=kept.Skip(1).Select(l=>l[..l.IndexOf(':')]).ToHashSet();
        return stripped with{SocialMemory=string.Join("\n",kept)+"\nRemembered claims are attributed, not verified facts.",Evidence=c.Evidence?.Where(e=>keys.Contains(e.Key)).ToArray()};
    }
    private readonly ConcurrentDictionary<string,string> _socialPlans=[];
    private readonly object _socialPlanCacheGate=new();
    private long _socialPlanRequests;
    public long SocialPlanRequests=>Interlocked.Read(ref _socialPlanRequests);
    private async Task<string> SocialPlanAsync(DecisionContext c,ModelProfile profile,CancellationToken token)
    {
        if(!c.PlanSocialTurn||c.Nearby==null)return "";
        string key=c.PlanningKey.Length==0?$"{c.CreatureId}:{c.ConversationSessionId}:{c.Nearby.Id}":c.PlanningKey;
        if(_socialPlans.TryGetValue(key,out var saved))return saved;
        string[] goals=["answer","ask","share","clarify","help"];
        string[] memories=new[]{"none"}.Concat(c.Evidence?.Select(e=>e.Key)??[]).ToArray();
        _requestStages[c.RequestId]="planning";
        Interlocked.Increment(ref _socialPlanRequests);
        string plan;
        try
        {
            plan=await RequestStructuredAsync(profile,"social focus",profile.EnableThinking?Math.Min(128,profile.MaxOutputTokens):Math.Min(64,profile.MaxOutputTokens),(budget,retry)=>new
            {
                model=profile.ApiModelId,messages=new[]{new{role="system",content=ModelRequestPolicy.SystemInstruction(profile,"Select one social intention and one supplied memory key. Return only JSON goal and memory fields; no explanation or reasoning text.")},new{role="user",content=$"You are {c.Name}, talking to {c.Nearby.Name}.\n{c.SocialMemory}\nLatest audible turns: {c.ConversationMessage}\n{c.SocialNovelty}\nGoals: {string.Join(",",goals)}. Memory keys: {string.Join(",",memories)}. Answer an outstanding question first."}},temperature=profile.Temperature,top_p=profile.TopP,max_tokens=budget,stream=false,enable_thinking=profile.EnableThinking,chat_template_kwargs=new{enable_thinking=profile.EnableThinking},reasoning_effort=profile.EnableThinking?"low":"none",
                response_format=new{type="json_schema",json_schema=new{name="social_focus",strict=true,schema=new{type="object",properties=new{goal=new{type="string",@enum=goals},memory=new{type="string",@enum=memories}},required=new[]{"goal","memory"},additionalProperties=false}}}
            },json=>
            {
                if(json.ValueKind!=JsonValueKind.Object||json.EnumerateObject().Count()!=2||!json.TryGetProperty("goal",out var goal)||goal.ValueKind!=JsonValueKind.String||!goals.Contains(goal.GetString())||!json.TryGetProperty("memory",out var memory)||memory.ValueKind!=JsonValueKind.String||!memories.Contains(memory.GetString()))throw new ModelResponseException("InvalidSocialFocus","social focus","The model did not select an offered goal/memory key.");
                return "Intention for this exchange: "+goal.GetString()+"; relevant memory: "+memory.GetString()+". Respond to the latest speaker first; do not invent evidence.";
            },token,c.RequestId);
        }
        catch(ModelResponseException error)when(error.Category is "InvalidJson" or "InvalidSocialFocus" or "TruncatedModelResponse")
        {
            _warningReasons.AddOrUpdate("SocialFocusFallback",1,(_,n)=>n+1);plan="Use the retrieved evidence to answer first, then ask one specific new follow-up.";
        }
        lock(_socialPlanCacheGate){if(_socialPlans.Count>=512)_socialPlans.Clear();_socialPlans[key]=plan;}return plan;
    }
}
