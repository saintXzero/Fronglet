using System.Text.Json;

namespace Fronglet.Inference;

// Explicit opt-in local evaluation only. Never part of game saves, normal logs,
// reports or developer telemetry. Prompt text can contain private owner guidance.
internal sealed record PromptAttempt(Guid RequestId,string Profile,string Stage,int Attempt,string? Prompt,string? Schema,ModelRequestBudget? Budget,string? FinishReason,long? InputTokens,long? OutputTokens,long? ReasoningTokens,long? CachedInputTokens,double? HttpMilliseconds,string? VisibleJson,string Outcome,bool WasDispatched=false,double? AttemptMilliseconds=null,string? RejectedVisibleJson=null);
public sealed partial class LocalInferenceProvider
{
    internal Action<PromptAttempt>? EvaluationTrace {get;init;}
    internal bool CaptureRejectedSpeechForEvaluation {get;init;}
    private static (long? Input,long? Output,long? Reasoning,long? Cached) ReadEvaluationUsage(JsonElement root)
    {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("usage",out var usage)||usage.ValueKind!=JsonValueKind.Object)return (null,null,null,null);
        long? reasoning=usage.TryGetProperty("completion_tokens_details",out var output)&&output.ValueKind==JsonValueKind.Object?ReportedCount(output,"reasoning_tokens"):null;
        long? cached=usage.TryGetProperty("prompt_tokens_details",out var input)&&input.ValueKind==JsonValueKind.Object?ReportedCount(input,"cached_tokens"):null;
        return (ReportedCount(usage,"prompt_tokens"),ReportedCount(usage,"completion_tokens"),reasoning,cached);
    }
}
