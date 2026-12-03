using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace Fronglet.Inference;

public sealed record ModelRequestBudget(string ModelId,string Stage,int VisibleTokenAllowance,int ReasoningTokenAllowance,int TotalTokenLimit,int ContextLength,int EstimatedPromptTokens,bool ContextLimited,bool ThinkingRequested,bool ContextObserved=false);
public static class ModelRequestPolicy
{
    public static string ResponseModeFor(ModelProfile profile)=>profile.ResponseMode=="auto"?
        LocalModelSetup.UsesManagedEndpoint(profile.Endpoint)&&(profile.ApiModelId.Contains("qwen3.5-4b",StringComparison.OrdinalIgnoreCase)||profile.ApiModelId.Contains("qwen3.5-9b",StringComparison.OrdinalIgnoreCase))?profile.EnableThinking?"prompt_json":"qwen_direct":"schema":profile.ResponseMode;
    public static string RequestPath(ModelProfile profile)=>ResponseModeFor(profile)=="qwen_direct"?"/completions":"/chat/completions";
    public static JsonObject PrepareRequest(ModelProfile profile,object source)
    {
        var request=JsonSerializer.SerializeToNode(source)!.AsObject();
        string mode=ResponseModeFor(profile);
        if(mode is "prompt_json" or "qwen_direct"&&request["response_format"] is JsonObject format)
        {
            var schema=format["json_schema"]?["schema"]??throw new InvalidDataException("Visible JSON contract is missing.");
            string contract=schema.ToJsonString();
            bool speech=format["json_schema"]?["name"]?.GetValue<string>()=="frong_speech";
            if(speech)
            {
                // Some direct Qwen responses reproduce a supplied schema instead
                // of instantiating it. State the same speech contract as typed
                // fields; parsing still enforces the complete schema in C#.
                contract="Exactly three fields: speech = a string containing your spoken reply ("+schema["properties"]?["speech"]?["minLength"]+" to "+schema["properties"]?["speech"]?["maxLength"]+" characters); leave = a boolean, allowed "+schema["properties"]?["leave"]?["enum"]?.ToJsonString()+"; to = a string, allowed "+schema["properties"]?["to"]?["enum"]?.ToJsonString()+". No additional fields.";
            }
            request.Remove("response_format");
            if(request["messages"] is not JsonArray messages||messages.FirstOrDefault() is not JsonObject system)throw new InvalidDataException("Visible JSON prompt has no system instruction.");
            system["content"]=(system["content"]?.GetValue<string>()??"")+"\nReturn one visible final JSON object. "+(speech?"Write actual field values, never a schema. ":"Conform exactly to this schema: ")+contract+"\nNo markdown, commentary, extra fields or unoffered values. Reasoning is never the final answer.";
        }
        if(mode=="qwen_direct")
        {
            if(profile.EnableThinking)throw new InvalidDataException("The direct Qwen template requires Thinking off. Use Automatic for thinking requests.");
            var prompt=new StringBuilder();
            foreach(var item in request["messages"]!.AsArray().OfType<JsonObject>())
            {
                string role=item["role"]!.GetValue<string>();if(role is not("system" or "user" or "assistant"))throw new InvalidDataException("Direct Qwen requests accept system/user/assistant context only.");
                string content=(item["content"]?.GetValue<string>()??"").Replace("<|","< |",StringComparison.Ordinal).Replace("</think>","< /think>",StringComparison.Ordinal).Replace("<think>","< think>",StringComparison.Ordinal);
                prompt.Append("<|im_start|>").Append(role).Append('\n').Append(content).Append("<|im_end|>\n");
            }
            // Matches the official Qwen3.5 enable_thinking=false generation prefix.
            prompt.Append("<|im_start|>assistant\n<think>\n\n</think>\n\n");
            var direct=new JsonObject{["prompt"]=prompt.ToString(),["stop"]=new JsonArray("<|im_end|>","<|im_start|>","<|endoftext|>")};
            foreach(string field in new[]{"model","temperature","top_p","max_tokens","stream","presence_penalty","seed"})direct[field]=request[field]?.DeepClone();
            return direct;
        }
        return request;
    }
    public static string PromptText(JsonObject request)=>request["prompt"] is JsonValue prompt?prompt.GetValue<string>():request["messages"] is JsonArray messages?string.Join("\n",messages.OfType<JsonObject>().Select(m=>m["content"]?.GetValue<string>()??"")):"";
    public static string SystemInstruction(ModelProfile profile,string outputContract)=>profile.SystemPrompt.Trim()+"\n"+outputContract+(profile.EnableThinking?"":" /no_think");
    public static int EstimatePromptTokens(string prompt)=>Math.Max(64,Encoding.UTF8.GetByteCount(prompt)/2+64);
    /// <summary>Reasoning is an additional combined generation allowance. OpenAI-compatible hosts do not guarantee a separate hard reasoning cap.</summary>
    public static ModelRequestBudget Budget(ModelProfile profile,string stage,string prompt,int visibleAllowance,int? loadedContext=null)
    {
        int context=loadedContext??profile.ContextLength;
        int estimate=EstimatePromptTokens(prompt);
        int available=context-estimate;
        if(available<16)throw new ModelResponseException("ContextBudget",stage,"The prompt leaves fewer than 16 generation tokens in the available context. Increase context or shorten the editable prompts.");
        int visible=Math.Min(Math.Clamp(visibleAllowance,16,profile.MaxOutputTokens),available);
        int requestedReasoning=profile.EnableThinking?profile.ReasoningTokenBudget:0;
        int reasoning=Math.Min(requestedReasoning,Math.Max(0,available-visible));
        return new(profile.ApiModelId,stage,visible,reasoning,visible+reasoning,context,estimate,reasoning<requestedReasoning||visible<visibleAllowance,profile.EnableThinking,loadedContext.HasValue);
    }
}
