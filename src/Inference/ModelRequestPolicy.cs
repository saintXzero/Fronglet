using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace Fronglet.Inference;

public sealed record ModelRequestBudget(string ModelId,string Stage,int VisibleTokenAllowance,int ReasoningTokenAllowance,int TotalTokenLimit,int ContextLength,int EstimatedPromptTokens,bool ContextLimited,bool ThinkingRequested);
public static class ModelRequestPolicy
{
    public static string ResponseModeFor(ModelProfile profile)=>profile.ResponseMode=="auto"?
        LocalModelSetup.UsesManagedEndpoint(profile.Endpoint)&&(profile.ApiModelId.Contains("qwen3.5-4b",StringComparison.OrdinalIgnoreCase)||profile.ApiModelId.Contains("qwen3.5-9b",StringComparison.OrdinalIgnoreCase))?"prompt_json":"schema":profile.ResponseMode;
    public static JsonObject PrepareRequest(ModelProfile profile,object source)
    {
        var request=JsonSerializer.SerializeToNode(source)!.AsObject();
        if(ResponseModeFor(profile)=="prompt_json"&&request["response_format"] is JsonObject format)
        {
            string contract=format["json_schema"]?["schema"]?.ToJsonString()??throw new InvalidDataException("Visible JSON contract is missing.");request.Remove("response_format");
            if(request["messages"] is not JsonArray messages||messages.FirstOrDefault() is not JsonObject system)throw new InvalidDataException("Visible JSON prompt has no system instruction.");
            system["content"]=(system["content"]?.GetValue<string>()??"")+"\nReturn one visible final JSON object conforming exactly to this schema: "+contract+"\nNo markdown, commentary, extra fields or unoffered values. Reasoning is never the final answer.";
        }
        return request;
    }
    public static string PromptText(JsonObject request)=>request["messages"] is JsonArray messages?string.Join("\n",messages.OfType<JsonObject>().Select(m=>m["content"]?.GetValue<string>()??"")):"";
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
