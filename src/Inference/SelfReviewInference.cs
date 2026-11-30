using System.Text.Json;
namespace Fronglet.Inference;
public sealed partial class LocalInferenceProvider
{
    private async Task<Decision> ReviewAsync(DecisionContext c,ModelProfile profile,CancellationToken token)
    {
        string[] goals=(c.ReviewGoals??new[]{"explore","wait"}).ToArray();
        var result=await RequestStructuredAsync(profile,"meditation",Math.Min(128,profile.MaxOutputTokens),(budget,retry)=>new
        {
            model=profile.ApiModelId,messages=new[]{new{role="system",content=ModelRequestPolicy.SystemInstruction(profile,"Review your supplied state and remembered events. Choose one offered next goal. Summarize your intention in one short sentence (maximum 160 characters). Do not invent events or treat reports as proof. Return only JSON goal and summary fields, with no explanation or reasoning text.")},new{role="user",content="You are "+c.Name+".\n"+c.ReviewContext+"\nAvailable goals: "+string.Join(", ",goals)}},temperature=profile.Temperature,top_p=profile.TopP,max_tokens=budget,stream=false,enable_thinking=profile.EnableThinking,reasoning_effort=profile.EnableThinking?"low":"none",chat_template_kwargs=new{enable_thinking=profile.EnableThinking},
            response_format=new{type="json_schema",json_schema=new{name="self_review",strict=true,schema=new{type="object",properties=new{goal=new{type="string",@enum=goals},summary=new{type="string",maxLength=160}},required=new[]{"goal","summary"},additionalProperties=false}}}
        },json=>
        {
            if(json.ValueKind!=JsonValueKind.Object||json.EnumerateObject().Count()!=2||!json.TryGetProperty("goal",out var goal)||goal.ValueKind!=JsonValueKind.String||!goals.Contains(goal.GetString())||!json.TryGetProperty("summary",out var summary)||summary.ValueKind!=JsonValueKind.String||summary.GetString() is not{Length:>0 and <=160})throw new ModelResponseException("InvalidSelfReview","meditation","Expected one offered goal and a short visible summary.");
            return new Decision("reflect",c.Position,"Reviewing my memories.",ReflectionSummary:summary.GetString(),ReflectionGoal:goal.GetString());
        },token,c.RequestId);return result;
    }
}
