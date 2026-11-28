using System.Text;
namespace Fronglet.Inference;

public sealed record ModelRequestBudget(string ModelId,string Stage,int VisibleTokenAllowance,int ReasoningTokenAllowance,int TotalTokenLimit,int ContextLength,int EstimatedPromptTokens,bool ContextLimited,bool ThinkingRequested);
public static class ModelRequestPolicy
{
    public static string SystemInstruction(ModelProfile profile,string outputContract)=>profile.SystemPrompt.Trim()+"\n"+outputContract+(profile.EnableThinking?"":" /no_think");
    /// <summary>Reasoning is an additional combined generation allowance. OpenAI-compatible hosts do not guarantee a separate hard reasoning cap.</summary>
    public static ModelRequestBudget Budget(ModelProfile profile,string stage,string prompt,int visibleAllowance,int? loadedContext=null)
    {
        int context=loadedContext??profile.ContextLength;
        int estimate=Math.Max(64,Encoding.UTF8.GetByteCount(prompt)/2+64);
        int available=context-estimate;
        if(available<16)throw new ModelResponseException("ContextBudget",stage,"The prompt leaves fewer than 16 generation tokens in the available context. Increase context or shorten the editable prompts.");
        int visible=Math.Min(Math.Clamp(visibleAllowance,16,profile.MaxOutputTokens),available);
        int requestedReasoning=profile.EnableThinking?profile.ReasoningTokenBudget:0;
        int reasoning=Math.Min(requestedReasoning,Math.Max(0,available-visible));
        return new(profile.ApiModelId,stage,visible,reasoning,visible+reasoning,context,estimate,reasoning<requestedReasoning||visible<visibleAllowance,profile.EnableThinking);
    }
}
