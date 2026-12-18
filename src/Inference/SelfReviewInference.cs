using System.Text.Json;
using Fronglet.Simulation;
namespace Fronglet.Inference;
public sealed partial class LocalInferenceProvider
{
    private async Task<Decision> ReviewAsync(DecisionContext c,ModelProfile profile,CancellationToken token)
    {
        int limit=c.SummaryMode?480:160;
        string instruction=c.SummaryMode?"Summarize this delivered conversation from your own perspective. Preserve what each companion actually said, your unanswered questions and your promises. Statements are claims, not witnessed facts. Do not invent actions, agreement or resources. Maximum 480 characters. Choose remember unless another offered goal fulfills your own explicit promise. Return only JSON goal and summary using one offered goal.":"Review your supplied state and remembered events. Choose one offered next goal. Summarize your intention in one short sentence (maximum 160 characters). Do not invent events or treat reports as proof. Return only JSON goal and summary fields, with no explanation or reasoning text.";
        string[] goals=(c.ReviewGoals??new[]{"explore","wait"}).ToArray();
        var result=await RequestStructuredAsync(profile,c.SummaryMode?"conversation_summary":"meditation",Math.Min(c.SummaryMode?256:128,profile.MaxOutputTokens),(budget,retry)=>new
        {
            model=profile.ApiModelId,messages=new[]{new{role="system",content=ModelRequestPolicy.SystemInstruction(profile,FrongKnowledge.Prompt+" "+instruction)},new{role="user",content="You are "+c.Name+". Write from your own perspective using I. Transcript lines labelled Me are yours; all other names belong to other individuals. Keep who said what correct.\n"+c.ReviewContext+"\nAvailable goals: "+string.Join(", ",goals)}},temperature=profile.Temperature,top_p=profile.TopP,max_tokens=budget,stream=false,enable_thinking=profile.EnableThinking,reasoning_effort=profile.EnableThinking?"low":"none",chat_template_kwargs=new{enable_thinking=profile.EnableThinking},
            response_format=new{type="json_schema",json_schema=new{name="self_review",strict=true,schema=new{type="object",properties=new{goal=new{type="string",@enum=goals},summary=new{type="string",maxLength=limit}},required=new[]{"goal","summary"},additionalProperties=false}}}
        },json=>
        {
            if(json.ValueKind!=JsonValueKind.Object||json.EnumerateObject().Count()!=2||!json.TryGetProperty("goal",out var goal)||goal.ValueKind!=JsonValueKind.String||!goals.Contains(goal.GetString())||!json.TryGetProperty("summary",out var summary)||summary.ValueKind!=JsonValueKind.String||(summary.GetString() is not{Length:>0}||summary.GetString()!.Length>limit))throw new ModelResponseException("InvalidSelfReview","meditation","Expected one offered goal and a short visible summary.");
            return new Decision("reflect",c.Position,"Reviewing my memories.",ReflectionSummary:summary.GetString(),ReflectionGoal:goal.GetString());
        },token,c.RequestId);return result;
    }
}
