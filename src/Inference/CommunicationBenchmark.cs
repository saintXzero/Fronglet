using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Fronglet.Inference;

public sealed record BenchmarkProgress(string Phase, int Completed, int Total, int ActiveRequests, long KnownPromptTokens, long KnownOutputTokens);
public sealed record BenchmarkParticipant(Guid Id,string Name,string RegistryId);
public sealed record BenchmarkAssignment(Guid Id,string Name,string RegistryId,string ApiModelId,bool EnableThinking,int ReasoningTokenBudget,int MaxOutputTokens,string ResponseMode="auto");
public sealed record BenchmarkRequestResult(
    Guid ParticipantId, string Name, Guid PartnerId, int Round, string RegistryId, string ApiModelId,
    bool WasDispatched, bool Success, string? Speech, string? ReceivedMessage, string? Error,
    double LatencyMs, int? PromptTokens, int? OutputTokens, int? ReasoningTokens, string? FinishReason,ModelRequestBudget? Budget=null);
public sealed record BackendModelObservation(string RegistryId, string ApiModelId, string Endpoint,
    int? ParallelPredictions, int? ContextLength, bool? KvCacheOnGpu, string Status);
public sealed record GpuSample(double ElapsedSeconds, int Index, string Name, double? UtilizationPercent, double? UsedMemoryMiB, double? TotalMemoryMiB);
public sealed record BenchmarkTokenUsage(long KnownPromptTokens, long KnownOutputTokens, long KnownReasoningTokens,
    int RequestsWithPromptUsage, int RequestsWithOutputUsage, int RequestsWithReasoningUsage, int DispatchedRequests)
{
    public long? TotalPromptTokens => RequestsWithPromptUsage == DispatchedRequests ? KnownPromptTokens : null;
    public long? TotalOutputTokens => RequestsWithOutputUsage == DispatchedRequests ? KnownOutputTokens : null;
    public long? TotalReasoningTokens => RequestsWithReasoningUsage == DispatchedRequests ? KnownReasoningTokens : null;
    public long? TotalVisibleTokens=>TotalOutputTokens is {} completion&&TotalReasoningTokens is {} reasoning&&completion>=reasoning?completion-reasoning:null;
}
public sealed record BenchmarkReport(
    DateTimeOffset StartedUtc, int Participants, int PlannedRequests, int RequestsDispatched, int SuccessfulRequests,
    int FailedRequests, int SkippedRequests, int ParticipantsCommunicatingBothRounds, int SuccessfulPairedConversations,
    int PeakClientHttpRequests, double ElapsedSeconds, double? MedianLatencyMs, double? P95LatencyMs,
    double? OutputTokensPerSecond, BenchmarkTokenUsage Tokens, bool WasCanceled, string StopReason,
    BackendModelObservation[] BackendModels, GpuSample[] GpuSamples, string GpuTelemetryStatus,
    string Interpretation, BenchmarkRequestResult[] Requests,string Topology="pairs",BenchmarkAssignment[]? Assignments=null,int? InferencePermitLimit=null)
{
    public string ToSummary()
    {
        static string Total(long? total, long known, int covered, int requests) => total?.ToString(CultureInfo.InvariantCulture)
            ?? $"unknown total ({known} reported across {covered}/{requests} requests)";
        var text = new StringBuilder();
        text.AppendLine(Participants==1?"Current setup · one-participant generation probe":$"{Participants}-Frong communication test · {Participants} independent participants");
        if(Topology=="ring")text.AppendLine($"Ring exchange: {ParticipantsCommunicatingBothRounds}/{Participants} Frongs completed both waves");
        else if(Participants>1)text.AppendLine($"Two-way communication: {ParticipantsCommunicatingBothRounds}/{Participants} Frongs; {SuccessfulPairedConversations}/{Participants / 2} pairs");
        else text.AppendLine("This probes generation only; it cannot establish communication between creatures.");
        text.AppendLine($"HTTP requests: {SuccessfulRequests} successful, {FailedRequests} failed, {SkippedRequests} skipped / {PlannedRequests} planned");
        if(InferencePermitLimit.HasValue)text.AppendLine($"Inference permits: {InferencePermitLimit} · one per request in this communication probe. Two-permit meditation is tested by play calibration.");
        text.AppendLine($"Elapsed: {ElapsedSeconds:F2}s · peak client HTTP requests: {PeakClientHttpRequests}");
        text.AppendLine(MedianLatencyMs.HasValue ? $"Successful request latency: median {MedianLatencyMs:F0}ms · p95 {P95LatencyMs:F0}ms" : "Successful request latency: unavailable");
        text.AppendLine("Prompt tokens: " + Total(Tokens.TotalPromptTokens, Tokens.KnownPromptTokens, Tokens.RequestsWithPromptUsage, RequestsDispatched));
        text.AppendLine("Completion tokens: " + Total(Tokens.TotalOutputTokens, Tokens.KnownOutputTokens, Tokens.RequestsWithOutputUsage, RequestsDispatched));
        text.AppendLine("Reasoning tokens: " + Total(Tokens.TotalReasoningTokens, Tokens.KnownReasoningTokens, Tokens.RequestsWithReasoningUsage, RequestsDispatched));
        if(Requests.Any(r=>r.Budget?.ThinkingRequested==false&&r.ReasoningTokens>0))text.AppendLine("Backend warning: reasoning was reported despite thinking being disabled in the request. Check the effective settings on the selected backend.");
        text.AppendLine("Visible output tokens: "+(Tokens.TotalVisibleTokens?.ToString(CultureInfo.InvariantCulture)??"unknown because completion/reasoning usage is incomplete"));
        text.AppendLine(OutputTokensPerSecond.HasValue ? $"Aggregate output throughput: {OutputTokensPerSecond:F1} tokens/s" : "Aggregate output throughput: unknown because some usage is missing");
        foreach (var backend in BackendModels)
            text.AppendLine($"{backend.ApiModelId}: backend parallel={backend.ParallelPredictions?.ToString() ?? "unknown"}, context={backend.ContextLength?.ToString() ?? "unknown"}, KV on GPU={backend.KvCacheOnGpu?.ToString() ?? "unknown"}");
        foreach(var assignment in (Assignments??[]).GroupBy(a=>(a.RegistryId,a.ApiModelId,a.EnableThinking,a.ReasoningTokenBudget,a.MaxOutputTokens,a.ResponseMode)))text.AppendLine($"{assignment.Key.ApiModelId}: {assignment.Count()} participants · thinking {(assignment.Key.EnableThinking?"on":"off")} · reasoning allowance {assignment.Key.ReasoningTokenBudget} · visible allowance {assignment.Key.MaxOutputTokens} · transport {assignment.Key.ResponseMode}");
        foreach (var gpu in GpuSamples.GroupBy(s => (s.Index, s.Name)))
        {
            var utilization = gpu.Where(s => s.UtilizationPercent.HasValue).Select(s => s.UtilizationPercent!.Value).ToArray();
            var memory = gpu.Where(s => s.UsedMemoryMiB.HasValue).Select(s => s.UsedMemoryMiB!.Value).ToArray();
            text.AppendLine($"GPU {gpu.Key.Index} {gpu.Key.Name}: peak utilization {(utilization.Length > 0 ? utilization.Max().ToString("F0") + "%" : "unknown")}, peak VRAM {(memory.Length > 0 ? memory.Max().ToString("F0") + " MiB" : "unknown")}");
        }
        text.AppendLine(GpuTelemetryStatus);
        if (StopReason.Length > 0) text.AppendLine(StopReason);
        text.AppendLine(Interpretation);
        var errors = Requests.Where(r => !r.Success).Select(r => r.Error).Distinct().Take(3).ToArray();
        foreach (var error in errors) text.AppendLine("Failure: " + error);
        return text.ToString().TrimEnd();
    }
}

/// <summary>A controlled, isolated load test. It never changes world state or model load configuration.</summary>
public static class CommunicationBenchmark
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler { MaxConnectionsPerServer = 200 })
        { Timeout = Timeout.InfiniteTimeSpan };

    public static Task<BenchmarkReport> RunAsync(ModelProfile[] profiles, int participants = 50,
        IProgress<BenchmarkProgress>? progress = null, CancellationToken token = default)
    {
        if (participants is < 2 or > 200 || participants % 2 != 0) throw new ArgumentOutOfRangeException(nameof(participants), "Use an even population between 2 and 200.");
        if (profiles.Length == 0 || profiles.Any(p => string.IsNullOrWhiteSpace(p.ApiModelId) || !Uri.TryCreate(p.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")))
            throw new ArgumentException("Valid configured API profiles are required.", nameof(profiles));
        var orderedProfiles = profiles.OrderBy(p => p.RegistryId, StringComparer.Ordinal).ToArray();
        var actors = Enumerable.Range(0, participants).Select(i => new Actor(Guid.NewGuid(), $"Bii-{i + 1:00}", orderedProfiles[i % orderedProfiles.Length])).ToArray();
        return RunActorsAsync(orderedProfiles,actors,true,progress,token);
    }
    public static Task<BenchmarkReport> RunForSetupAsync(ModelProfile[] profiles,IReadOnlyList<BenchmarkParticipant> participants,IProgress<BenchmarkProgress>? progress=null,CancellationToken token=default,int? inferencePermits=null,Backends.LlamaCppFleet? boundFleet=null)
    {
        if(participants.Count is <1 or >1000||participants.Any(p=>p==null||p.Id==Guid.Empty||string.IsNullOrWhiteSpace(p.Name)||p.Name.Length>100)||participants.Select(p=>p.Id).Distinct().Count()!=participants.Count)throw new ArgumentException("Select one to 1000 distinct living participants.",nameof(participants));
        var configured=ModelConfigurationStore.NormalizeAndValidate(boundFleet?.RuntimeProfiles??profiles).ToDictionary(p=>p.RegistryId);
        if(participants.Any(p=>!configured.ContainsKey(p.RegistryId)))throw new ArgumentException("Every participant must reference a configured model profile.",nameof(participants));
        var actors=participants.Select(p=>new Actor(p.Id,p.Name,configured[p.RegistryId])).ToArray();
        if(inferencePermits is <1 or >12)throw new ArgumentOutOfRangeException(nameof(inferencePermits));
        return RunActorsAsync(actors.Select(a=>a.Profile).DistinctBy(p=>p.RegistryId).ToArray(),actors,false,progress,token,inferencePermits,boundFleet);
    }
    private static async Task<BenchmarkReport> RunActorsAsync(ModelProfile[] profiles,Actor[] actors,bool stress,IProgress<BenchmarkProgress>? progress,CancellationToken token,int? inferencePermits=null,Backends.LlamaCppFleet? boundFleet=null)
    {
        token.ThrowIfCancellationRequested();int participants=actors.Length,planned=participants==1?1:participants*2;
        int PartnerIndex(int index,int round)=>participants==1?-1:participants%2==0?index^1:round==1?(index+1)%participants:(index-1+participants)%participants;
        string topology=participants==1?"single":participants%2==0?"pairs":"ring";
        var http=boundFleet?.Client??Http;
        var bindings=profiles.ToDictionary(p=>p.RegistryId,p=>boundFleet==null?LocalModelSetup.BindingFor(p):new RuntimeModelBinding(p.Endpoint,p.ApiModelId,p.ApiModelId,false));
        var limits=new Dictionary<string,SemaphoreSlim>();
        if(!stress)foreach(var group in profiles.GroupBy(p=>bindings[p.RegistryId].ResourceKey))
        {
            var limiter=new SemaphoreSlim(group.Min(p=>p.ConcurrencyLimit));foreach(var p in group)limits[p.RegistryId]=limiter;
        }
        using var permits=inferencePermits.HasValue?new SemaphoreSlim(inferencePermits.Value):null;
        var backend = boundFleet==null?await ObserveBackendAsync(profiles, token).ConfigureAwait(false):new LocalInferenceProvider(boundFleet).EffectiveBackend.Where(b=>profiles.Any(p=>p.RegistryId==b.RegistryId)).ToArray();
        var started = DateTimeOffset.UtcNow;
        var timer = Stopwatch.StartNew();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        var runToken = deadline.Token;
        var gpuSamples = new ConcurrentBag<GpuSample>();
        var gpuErrors = new ConcurrentBag<string>();
        using var gpuStop = CancellationTokenSource.CreateLinkedTokenSource(runToken);
        var sampleTask = SampleGpuAsync(timer, gpuSamples, gpuErrors, gpuStop.Token);
        int active = 0, peak = 0, completed = 0;
        long promptTokens = 0, outputTokens = 0;

        void Notify(string phase) => progress?.Report(new(phase, Volatile.Read(ref completed), planned,
            Volatile.Read(ref active), Interlocked.Read(ref promptTokens), Interlocked.Read(ref outputTokens)));

        async Task<BenchmarkRequestResult> SendAsync(int index, int round, BenchmarkRequestResult? partnerGreeting, Task startGate)
        {
            await startGate.ConfigureAwait(false);
            var actor = actors[index];int partnerIndex=PartnerIndex(index,round);Actor? partner=partnerIndex<0?null:actors[partnerIndex];var profile = actor.Profile;
            if (runToken.IsCancellationRequested || (round == 2 && partnerGreeting is not { Success: true }))
            {
                Interlocked.Increment(ref completed); Notify("Finishing");
                return new(actor.Id, actor.Name, partner?.Id??Guid.Empty, round, profile.RegistryId, profile.ApiModelId, false, false, null,
                    partnerGreeting?.Speech, runToken.IsCancellationRequested ? "Canceled before dispatch." : "No valid partner greeting was available.", 0, null, null, null, null);
            }
            using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(runToken);
            string situation=partner==null?"You are observing your surroundings. Share one brief observation; no other participant is present.":round==1?$"You meet {partner.Name}. Greet them and ask about something that interests them.":$"{partner.Name} said: {partnerGreeting!.Speech}\nReply directly to their message.";
            string instruction=$"You are {actor.Name}, a small Frong.\n"+ModelRequestPolicy.SystemInstruction(profile,(partner==null?"Share one short sentence.":$"Speak one short sentence to {partner.Name}.")+" At most 12 words. Reply JSON with speech only.");
            situation+="\n"+profile.SocialPrompt;
            ModelRequestBudget allowance;
            try{allowance=ModelRequestPolicy.Budget(profile,"benchmark",instruction+"\n"+situation,profile.MaxOutputTokens,backend.FirstOrDefault(b=>b.RegistryId==profile.RegistryId)?.ContextLength);}
            catch(ModelResponseException error){Interlocked.Increment(ref completed);Notify("Configuration unavailable");return new(actor.Id,actor.Name,partner?.Id??Guid.Empty,round,profile.RegistryId,profile.ApiModelId,false,false,null,partnerGreeting?.Speech,error.Message,0,null,null,null,null);}
            var body = new
            {
                model = profile.ApiModelId,
                messages = new[] {
                    new { role = "system", content = instruction },
                    new { role = "user", content = situation }
                },
                temperature = profile.Temperature,top_p=profile.TopP,max_tokens=allowance.TotalTokenLimit,stream=false,
                reasoning_effort=profile.EnableThinking?"low":"none",enable_thinking=profile.EnableThinking,chat_template_kwargs=new{enable_thinking=profile.EnableThinking},
                response_format = new { type = "json_schema", json_schema = new { name = "frong_benchmark_speech", strict = true,
                    schema = new { type = "object", properties = new { speech = new { type = "string", maxLength = 100 } }, required = new[] { "speech" }, additionalProperties = false } } }
            };
            var prepared=ModelRequestPolicy.PrepareRequest(profile,body);
            try{allowance=ModelRequestPolicy.Budget(profile,"benchmark",ModelRequestPolicy.PromptText(prepared),profile.MaxOutputTokens,backend.FirstOrDefault(b=>b.RegistryId==profile.RegistryId)?.ContextLength);prepared["max_tokens"]=allowance.TotalTokenLimit;}
            catch(ModelResponseException error){Interlocked.Increment(ref completed);Notify("Configuration unavailable");return new(actor.Id,actor.Name,partner?.Id??Guid.Empty,round,profile.RegistryId,profile.ApiModelId,false,false,null,partnerGreeting?.Speech,error.Message,0,null,null,null,null);}
            int? usedPrompt = null, usedOutput = null, usedReasoning = null;
            string? finish = null;
            var latency = Stopwatch.StartNew();
            bool admitted=false,dispatched=false,permitAdmitted=false;SemaphoreSlim? limiter=limits.GetValueOrDefault(profile.RegistryId);
            try
            {
                if(limiter!=null){await limiter.WaitAsync(runToken);admitted=true;}
                if(permits!=null){await permits.WaitAsync(runToken);permitAdmitted=true;}
                var binding=bindings[profile.RegistryId];if(binding.Managed)await LocalModelSetup.VerifyBindingAsync(binding,Http,runToken);prepared["model"]=binding.InstanceId;
                requestTimeout.CancelAfter(TimeSpan.FromSeconds(stress?Math.Clamp(profile.RequestTimeoutSeconds*3,30,180):profile.RequestTimeoutSeconds));
                int current=Interlocked.Increment(ref active);dispatched=true;UpdatePeak(ref peak,current);Notify(participants==1?"Probing current model":$"Round {round}/2");
                using var response = await http.PostAsJsonAsync(profile.Endpoint.TrimEnd('/') + ModelRequestPolicy.RequestPath(profile), prepared, requestTimeout.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) throw new HttpRequestException($"HTTP {(int)response.StatusCode} from configured model.");
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(requestTimeout.Token).ConfigureAwait(false));
                var root = json.RootElement;
                if (root.TryGetProperty("usage", out var usage))
                {
                    usedPrompt = IntOrNull(usage, "prompt_tokens"); usedOutput = IntOrNull(usage, "completion_tokens");
                    if (usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("completion_tokens_details", out var details)) usedReasoning = IntOrNull(details, "reasoning_tokens");
                }
                if (usedPrompt.HasValue) Interlocked.Add(ref promptTokens, usedPrompt.Value);
                if (usedOutput.HasValue) Interlocked.Add(ref outputTokens, usedOutput.Value);
                if (root.GetProperty("model").GetString() != binding.InstanceId) throw new InvalidDataException("Server substituted a different model.");
                var choice = root.GetProperty("choices")[0]; finish = choice.GetProperty("finish_reason").GetString();
                if (finish == "length") throw new InvalidDataException($"Speech response exhausted {allowance.TotalTokenLimit} total tokens (visible {allowance.VisibleTokenAllowance}, reasoning allowance {allowance.ReasoningTokenAllowance}).");
                string visible=ModelRequestPolicy.ResponseModeFor(profile)=="qwen_direct"?choice.GetProperty("text").GetString()??"":choice.GetProperty("message").GetProperty("content").GetString()??"";
                using var content = JsonDocument.Parse(visible);
                if(content.RootElement.ValueKind!=JsonValueKind.Object||content.RootElement.EnumerateObject().Count()!=1||content.RootElement.GetProperty("speech").ValueKind!=JsonValueKind.String)throw new InvalidDataException("Invalid speech object.");
                string speech = content.RootElement.GetProperty("speech").GetString() ?? "";
                if (string.IsNullOrWhiteSpace(speech) || speech.Length > 100) throw new InvalidDataException("Invalid speech payload.");
                return new(actor.Id, actor.Name, partner?.Id??Guid.Empty, round, profile.RegistryId, profile.ApiModelId, true, true,
                    speech, partnerGreeting?.Speech, null, latency.Elapsed.TotalMilliseconds, usedPrompt, usedOutput, usedReasoning, finish,allowance);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException or ModelResponseException)
            {
                string reason = e is OperationCanceledException ? (runToken.IsCancellationRequested ? "Test canceled or overall deadline reached." : "Request timed out.") : e.Message;
                if (reason.Length > 240) reason = reason[..240];
                return new(actor.Id, actor.Name, partner?.Id??Guid.Empty, round, profile.RegistryId, profile.ApiModelId, dispatched, false,
                    null, partnerGreeting?.Speech, reason, latency.Elapsed.TotalMilliseconds, usedPrompt, usedOutput, usedReasoning, finish,allowance);
            }
            finally {if(dispatched)Interlocked.Decrement(ref active);if(permitAdmitted)permits!.Release();if(admitted)limiter!.Release();Interlocked.Increment(ref completed);Notify(participants==1?"Finished probe":$"Round {round}/2");}
        }

        // RunContinuationsAsynchronously releases all independent participants without a serial caller loop.
        var firstGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstTasks = Enumerable.Range(0, participants).Select(i => SendAsync(i, 1, null, firstGate.Task)).ToArray();
        Notify("Dispatching greetings"); firstGate.SetResult();
        var first = await Task.WhenAll(firstTasks).ConfigureAwait(false);
        var secondGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondTasks = Enumerable.Range(0,participants==1?0:participants).Select(i=>SendAsync(i,2,first[PartnerIndex(i,2)],secondGate.Task)).ToArray();
        Notify("Dispatching replies"); secondGate.SetResult();
        var second = await Task.WhenAll(secondTasks).ConfigureAwait(false);
        timer.Stop(); gpuStop.Cancel();
        try { await sampleTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        var requests = first.Concat(second).OrderBy(r => r.Round).ThenBy(r => r.Name, StringComparer.Ordinal).ToArray();
        var dispatched = requests.Where(r => r.WasDispatched).ToArray();
        var valid = requests.Where(r => r.Success).ToArray();
        var latencySamples = valid.Select(r => r.LatencyMs).Order().ToArray();
        var participantsDone=participants==1?0:Enumerable.Range(0,participants).Count(i=>first[i].Success&&second[i].Success&&first[PartnerIndex(i,2)].Success);
        var conversationsDone=topology=="pairs"?Enumerable.Range(0,participants/2).Count(i=>first[i*2].Success&&first[i*2+1].Success&&second[i*2].Success&&second[i*2+1].Success):0;
        var totals = new BenchmarkTokenUsage(dispatched.Sum(r => (long)(r.PromptTokens ?? 0)), dispatched.Sum(r => (long)(r.OutputTokens ?? 0)), dispatched.Sum(r => (long)(r.ReasoningTokens ?? 0)),
            dispatched.Count(r => r.PromptTokens.HasValue), dispatched.Count(r => r.OutputTokens.HasValue), dispatched.Count(r => r.ReasoningTokens.HasValue), dispatched.Length);
        var samples = gpuSamples.OrderBy(s => s.ElapsedSeconds).ThenBy(s => s.Index).ToArray();
        string gpuStatus = samples.Length > 0 ? "GPU readings are device-wide nvidia-smi samples; other applications may contribute."
            : "GPU telemetry unavailable: " + (gpuErrors.FirstOrDefault() ?? "No samples returned.");
        string interpretation=participants==1?"This is one isolated generation probe, not a two-creature conversation or ecosystem benchmark.":stress?$"This stress test submits up to {participants} concurrent client HTTP requests, bypassing gameplay client limits.":$"This isolated current-setup test routes {participants} participants through their actual assigned profiles and respects each configured client concurrency limit.";
        interpretation+=" Backend parallel values describe configured prediction slots. Device-wide GPU utilization and KV-cache offload do not establish weight placement or simultaneous GPU predictions. This is not a sustained ecosystem or semantic-quality benchmark.";
        string stopped = token.IsCancellationRequested ? "Stopped by cancellation." : deadline.IsCancellationRequested ? "Stopped at the three-minute overall deadline." : "";
        Notify("Finished");
        foreach(var limiter in limits.Values.Distinct())limiter.Dispose();
        return new(started, participants, planned, dispatched.Length, valid.Length, dispatched.Count(r => !r.Success), requests.Count(r => !r.WasDispatched),
            participantsDone, conversationsDone, peak, timer.Elapsed.TotalSeconds, Percentile(latencySamples, .5), Percentile(latencySamples, .95),
            totals.TotalOutputTokens.HasValue && timer.Elapsed.TotalSeconds > 0 ? totals.TotalOutputTokens.Value / timer.Elapsed.TotalSeconds : null,
            totals, deadline.IsCancellationRequested, stopped, backend, samples, gpuStatus, interpretation, requests,topology,actors.Select(a=>new BenchmarkAssignment(a.Id,a.Name,a.Profile.RegistryId,a.Profile.ApiModelId,a.Profile.EnableThinking,a.Profile.ReasoningTokenBudget,a.Profile.MaxOutputTokens,ModelRequestPolicy.ResponseModeFor(a.Profile))).ToArray(),inferencePermits);
    }

    internal static async Task<BackendModelObservation[]> ObserveBackendAsync(ModelProfile[] profiles, CancellationToken token)
    {
        var results = new List<BackendModelObservation>();
        foreach (var group in profiles.GroupBy(p => p.Endpoint))
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(4));
                var uri = new UriBuilder(group.Key) { Path = "/api/v1/models", Query = "", Fragment = "" }.Uri;
                using var response = await Http.GetAsync(uri, timeout.Token).ConfigureAwait(false); response.EnsureSuccessStatusCode();
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false));
                var models = document.RootElement.GetProperty("models");
                foreach (var profile in group)
                {
                    JsonElement? match = null;
                    foreach (var model in models.EnumerateArray())
                        if (model.TryGetProperty("loaded_instances", out var loaded))
                            foreach (var instance in loaded.EnumerateArray())
                                if (instance.GetProperty("id").GetString() == LocalModelSetup.BindingFor(profile).InstanceId) match = instance;
                    if (match is { } selected && selected.TryGetProperty("config", out var config))
                        results.Add(new(profile.RegistryId, profile.ApiModelId, profile.Endpoint, IntOrNull(config, "parallel"), IntOrNull(config, "context_length"),
                            config.TryGetProperty("offload_kv_cache_to_gpu", out var kv) && kv.ValueKind is JsonValueKind.True or JsonValueKind.False ? kv.GetBoolean() : null, "Loaded instance reported by native API."));
                    else results.Add(new(profile.RegistryId, profile.ApiModelId, profile.Endpoint, null, null, null, "No matching loaded instance reported by native API."));
                }
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                token.ThrowIfCancellationRequested();
                foreach (var profile in group) results.Add(new(profile.RegistryId, profile.ApiModelId, profile.Endpoint, null, null, null, "Native load configuration unavailable: " + e.GetType().Name));
            }
        }
        return results.ToArray();
    }

    internal static async Task SampleGpuAsync(Stopwatch timer, ConcurrentBag<GpuSample> samples, ConcurrentBag<string> errors, CancellationToken token,int sampleIntervalMs=250)
    {
        while (!token.IsCancellationRequested)
        {
            using var query = new Process { StartInfo = new ProcessStartInfo { FileName = "nvidia-smi", UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true } };
            query.StartInfo.ArgumentList.Add("--query-gpu=index,name,utilization.gpu,memory.used,memory.total");
            query.StartInfo.ArgumentList.Add("--format=csv,noheader,nounits");
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(2));
                query.Start();
                var stdout = query.StandardOutput.ReadToEndAsync(timeout.Token);
                var stderr = query.StandardError.ReadToEndAsync(timeout.Token);
                await query.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                string output = await stdout.ConfigureAwait(false); string error = await stderr.ConfigureAwait(false);
                if (query.ExitCode != 0) { errors.Add("nvidia-smi returned " + query.ExitCode + ". " + error.Trim()); return; }
                foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var fields = line.Split(',', StringSplitOptions.TrimEntries);
                    if (fields.Length >= 5 && int.TryParse(fields[0], out int index))
                        samples.Add(new(timer.Elapsed.TotalSeconds, index, fields[1], Number(fields[2]), Number(fields[3]), Number(fields[4])));
                }
            }
            catch (OperationCanceledException)
            {
                try { if (!query.HasExited) query.Kill(); } catch (InvalidOperationException) { }
                if (!token.IsCancellationRequested) errors.Add("nvidia-smi exceeded its two-second timeout.");
                return;
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            { errors.Add("nvidia-smi unavailable (" + e.GetType().Name + ")."); return; }
            try { await Task.Delay(sampleIntervalMs, token).ConfigureAwait(false); } catch (OperationCanceledException) { return; }
        }
    }

    private static double? Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) ? value : null;
    private static int? IntOrNull(JsonElement parent, string name) => parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number >= 0 ? number : null;
    private static double? Percentile(double[] sorted, double fraction) => sorted.Length == 0 ? null : sorted[Math.Clamp((int)Math.Ceiling(sorted.Length * fraction) - 1, 0, sorted.Length - 1)];
    private static void UpdatePeak(ref int peak, int value)
    {
        int observed;
        do { observed = Volatile.Read(ref peak); if (observed >= value) return; } while (Interlocked.CompareExchange(ref peak, value, observed) != observed);
    }
    private sealed record Actor(Guid Id, string Name, ModelProfile Profile);
}
