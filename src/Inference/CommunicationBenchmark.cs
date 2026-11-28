using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Fronglet.Inference;

public sealed record BenchmarkProgress(string Phase, int Completed, int Total, int ActiveRequests, long KnownPromptTokens, long KnownOutputTokens);
public sealed record BenchmarkRequestResult(
    Guid ParticipantId, string Name, Guid PartnerId, int Round, string RegistryId, string ApiModelId,
    bool WasDispatched, bool Success, string? Speech, string? ReceivedMessage, string? Error,
    double LatencyMs, int? PromptTokens, int? OutputTokens, int? ReasoningTokens, string? FinishReason);
public sealed record BackendModelObservation(string RegistryId, string ApiModelId, string Endpoint,
    int? ParallelPredictions, int? ContextLength, bool? KvCacheOnGpu, string Status);
public sealed record GpuSample(double ElapsedSeconds, int Index, string Name, double? UtilizationPercent, double? UsedMemoryMiB, double? TotalMemoryMiB);
public sealed record BenchmarkTokenUsage(long KnownPromptTokens, long KnownOutputTokens, long KnownReasoningTokens,
    int RequestsWithPromptUsage, int RequestsWithOutputUsage, int RequestsWithReasoningUsage, int DispatchedRequests)
{
    public long? TotalPromptTokens => RequestsWithPromptUsage == DispatchedRequests ? KnownPromptTokens : null;
    public long? TotalOutputTokens => RequestsWithOutputUsage == DispatchedRequests ? KnownOutputTokens : null;
    public long? TotalReasoningTokens => RequestsWithReasoningUsage == DispatchedRequests ? KnownReasoningTokens : null;
}
public sealed record BenchmarkReport(
    DateTimeOffset StartedUtc, int Participants, int PlannedRequests, int RequestsDispatched, int SuccessfulRequests,
    int FailedRequests, int SkippedRequests, int ParticipantsCommunicatingBothRounds, int SuccessfulPairedConversations,
    int PeakClientHttpRequests, double ElapsedSeconds, double? MedianLatencyMs, double? P95LatencyMs,
    double? OutputTokensPerSecond, BenchmarkTokenUsage Tokens, bool WasCanceled, string StopReason,
    BackendModelObservation[] BackendModels, GpuSample[] GpuSamples, string GpuTelemetryStatus,
    string Interpretation, BenchmarkRequestResult[] Requests)
{
    public string ToSummary()
    {
        static string Total(long? total, long known, int covered, int requests) => total?.ToString(CultureInfo.InvariantCulture)
            ?? $"unknown total ({known} reported across {covered}/{requests} requests)";
        var text = new StringBuilder();
        text.AppendLine($"{Participants}-Frong communication test · {Participants} independent participants");
        text.AppendLine($"Two-way communication: {ParticipantsCommunicatingBothRounds}/{Participants} Frongs; {SuccessfulPairedConversations}/{Participants / 2} pairs");
        text.AppendLine($"HTTP requests: {SuccessfulRequests} successful, {FailedRequests} failed, {SkippedRequests} skipped / {PlannedRequests} planned");
        text.AppendLine($"Elapsed: {ElapsedSeconds:F2}s · peak client HTTP requests: {PeakClientHttpRequests}");
        text.AppendLine(MedianLatencyMs.HasValue ? $"Successful request latency: median {MedianLatencyMs:F0}ms · p95 {P95LatencyMs:F0}ms" : "Successful request latency: unavailable");
        text.AppendLine("Prompt tokens: " + Total(Tokens.TotalPromptTokens, Tokens.KnownPromptTokens, Tokens.RequestsWithPromptUsage, RequestsDispatched));
        text.AppendLine("Output tokens: " + Total(Tokens.TotalOutputTokens, Tokens.KnownOutputTokens, Tokens.RequestsWithOutputUsage, RequestsDispatched));
        text.AppendLine("Reasoning tokens: " + Total(Tokens.TotalReasoningTokens, Tokens.KnownReasoningTokens, Tokens.RequestsWithReasoningUsage, RequestsDispatched));
        text.AppendLine(OutputTokensPerSecond.HasValue ? $"Aggregate output throughput: {OutputTokensPerSecond:F1} tokens/s" : "Aggregate output throughput: unknown because some usage is missing");
        foreach (var backend in BackendModels)
            text.AppendLine($"{backend.ApiModelId}: backend parallel={backend.ParallelPredictions?.ToString() ?? "unknown"}, context={backend.ContextLength?.ToString() ?? "unknown"}, KV on GPU={backend.KvCacheOnGpu?.ToString() ?? "unknown"}");
        foreach (var gpu in GpuSamples.GroupBy(s => (s.Index, s.Name)))
        {
            var utilization = gpu.Where(s => s.UtilizationPercent.HasValue).Select(s => s.UtilizationPercent!.Value).ToArray();
            var memory = gpu.Where(s => s.UsedMemoryMiB.HasValue).Select(s => s.UsedMemoryMiB!.Value).ToArray();
            text.AppendLine($"GPU {gpu.Key.Index} {gpu.Key.Name}: peak utilization {(utilization.Length > 0 ? utilization.Max().ToString("F0") + "%" : "unknown")}, peak VRAM {(memory.Length > 0 ? memory.Max().ToString("F0") + " MiB" : "unknown")}");
        }
        text.AppendLine(GpuTelemetryStatus);
        if (StopReason.Length > 0) text.AppendLine(StopReason);
        text.AppendLine(Interpretation);
        var errors = Requests.Where(r => r.WasDispatched && !r.Success).Select(r => r.Error).Distinct().Take(3).ToArray();
        foreach (var error in errors) text.AppendLine("Failure: " + error);
        return text.ToString().TrimEnd();
    }
}

/// <summary>A controlled, isolated load test. It never changes world state or model load configuration.</summary>
public static class CommunicationBenchmark
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler { MaxConnectionsPerServer = 200 })
        { Timeout = Timeout.InfiniteTimeSpan };

    public static async Task<BenchmarkReport> RunAsync(ModelProfile[] profiles, int participants = 50,
        IProgress<BenchmarkProgress>? progress = null, CancellationToken token = default)
    {
        if (participants is < 2 or > 200 || participants % 2 != 0) throw new ArgumentOutOfRangeException(nameof(participants), "Use an even population between 2 and 200.");
        if (profiles.Length == 0 || profiles.Any(p => string.IsNullOrWhiteSpace(p.ApiModelId) || !Uri.TryCreate(p.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")))
            throw new ArgumentException("Valid configured API profiles are required.", nameof(profiles));
        token.ThrowIfCancellationRequested();
        var orderedProfiles = profiles.OrderBy(p => p.RegistryId, StringComparer.Ordinal).ToArray();
        var actors = Enumerable.Range(0, participants).Select(i => new Actor(Guid.NewGuid(), $"Bii-{i + 1:00}", orderedProfiles[i % orderedProfiles.Length])).ToArray();
        var backend = await ObserveBackendAsync(orderedProfiles, token).ConfigureAwait(false);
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

        void Notify(string phase) => progress?.Report(new(phase, Volatile.Read(ref completed), participants * 2,
            Volatile.Read(ref active), Interlocked.Read(ref promptTokens), Interlocked.Read(ref outputTokens)));

        async Task<BenchmarkRequestResult> SendAsync(int index, int round, BenchmarkRequestResult? partnerGreeting, Task startGate)
        {
            await startGate.ConfigureAwait(false);
            var actor = actors[index]; var partner = actors[index ^ 1]; var profile = actor.Profile;
            if (runToken.IsCancellationRequested || (round == 2 && partnerGreeting is not { Success: true }))
            {
                Interlocked.Increment(ref completed); Notify("Finishing");
                return new(actor.Id, actor.Name, partner.Id, round, profile.RegistryId, profile.ApiModelId, false, false, null,
                    partnerGreeting?.Speech, runToken.IsCancellationRequested ? "Canceled before dispatch." : "No valid partner greeting was available.", 0, null, null, null, null);
            }
            using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(runToken);
            requestTimeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(profile.RequestTimeoutSeconds * 3, 30, 180)));
            string situation = round == 1
                ? $"You are beside a small pond with {partner.Name}. Greet them and share one observation."
                : $"{partner.Name} said: {partnerGreeting!.Speech}\nReply directly to their message.";
            var body = new
            {
                model = profile.ApiModelId,
                messages = new[] {
                    new { role = "system", content = $"You are {actor.Name}, a small Frong. Speak one short sentence to {partner.Name}, at most 12 words. Reply JSON with speech only. /no_think" },
                    new { role = "user", content = situation }
                },
                temperature = profile.Temperature, max_tokens = Math.Clamp(profile.MaxOutputTokens, 16, 96), stream = false,
                reasoning_effort = "none", enable_thinking = false, chat_template_kwargs = new { enable_thinking = false },
                response_format = new { type = "json_schema", json_schema = new { name = "frong_benchmark_speech", strict = true,
                    schema = new { type = "object", properties = new { speech = new { type = "string", maxLength = 100 } }, required = new[] { "speech" }, additionalProperties = false } } }
            };
            int? usedPrompt = null, usedOutput = null, usedReasoning = null;
            string? finish = null;
            var latency = Stopwatch.StartNew();
            int current = Interlocked.Increment(ref active);
            UpdatePeak(ref peak, current); Notify($"Round {round}/2");
            try
            {
                using var response = await Http.PostAsJsonAsync(profile.Endpoint.TrimEnd('/') + "/chat/completions", body, requestTimeout.Token).ConfigureAwait(false);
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
                if (root.GetProperty("model").GetString() != profile.ApiModelId) throw new InvalidDataException("Server substituted a different model.");
                var choice = root.GetProperty("choices")[0]; finish = choice.GetProperty("finish_reason").GetString();
                if (finish == "length") throw new InvalidDataException("Speech response exhausted its output token budget.");
                using var content = JsonDocument.Parse(choice.GetProperty("message").GetProperty("content").GetString() ?? "");
                string speech = content.RootElement.GetProperty("speech").GetString() ?? "";
                if (string.IsNullOrWhiteSpace(speech) || speech.Length > 100) throw new InvalidDataException("Invalid speech payload.");
                return new(actor.Id, actor.Name, partner.Id, round, profile.RegistryId, profile.ApiModelId, true, true,
                    speech, partnerGreeting?.Speech, null, latency.Elapsed.TotalMilliseconds, usedPrompt, usedOutput, usedReasoning, finish);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
            {
                string reason = e is OperationCanceledException ? (runToken.IsCancellationRequested ? "Test canceled or overall deadline reached." : "Request timed out.") : e.Message;
                if (reason.Length > 240) reason = reason[..240];
                return new(actor.Id, actor.Name, partner.Id, round, profile.RegistryId, profile.ApiModelId, true, false,
                    null, partnerGreeting?.Speech, reason, latency.Elapsed.TotalMilliseconds, usedPrompt, usedOutput, usedReasoning, finish);
            }
            finally { Interlocked.Decrement(ref active); Interlocked.Increment(ref completed); Notify($"Round {round}/2"); }
        }

        // RunContinuationsAsynchronously releases all independent participants without a serial caller loop.
        var firstGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstTasks = Enumerable.Range(0, participants).Select(i => SendAsync(i, 1, null, firstGate.Task)).ToArray();
        Notify("Dispatching greetings"); firstGate.SetResult();
        var first = await Task.WhenAll(firstTasks).ConfigureAwait(false);
        var secondGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondTasks = Enumerable.Range(0, participants).Select(i => SendAsync(i, 2, first[i ^ 1], secondGate.Task)).ToArray();
        Notify("Dispatching replies"); secondGate.SetResult();
        var second = await Task.WhenAll(secondTasks).ConfigureAwait(false);
        timer.Stop(); gpuStop.Cancel();
        try { await sampleTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        var requests = first.Concat(second).OrderBy(r => r.Round).ThenBy(r => r.Name, StringComparer.Ordinal).ToArray();
        var dispatched = requests.Where(r => r.WasDispatched).ToArray();
        var valid = requests.Where(r => r.Success).ToArray();
        var latencySamples = valid.Select(r => r.LatencyMs).Order().ToArray();
        var participantsDone = Enumerable.Range(0, participants).Count(i => first[i].Success && second[i].Success && first[i ^ 1].Success);
        var conversationsDone = Enumerable.Range(0, participants / 2).Count(i => first[i * 2].Success && first[i * 2 + 1].Success && second[i * 2].Success && second[i * 2 + 1].Success);
        var totals = new BenchmarkTokenUsage(dispatched.Sum(r => (long)(r.PromptTokens ?? 0)), dispatched.Sum(r => (long)(r.OutputTokens ?? 0)), dispatched.Sum(r => (long)(r.ReasoningTokens ?? 0)),
            dispatched.Count(r => r.PromptTokens.HasValue), dispatched.Count(r => r.OutputTokens.HasValue), dispatched.Count(r => r.ReasoningTokens.HasValue), dispatched.Length);
        var samples = gpuSamples.OrderBy(s => s.ElapsedSeconds).ThenBy(s => s.Index).ToArray();
        string gpuStatus = samples.Length > 0 ? "GPU readings are device-wide nvidia-smi samples; other applications may contribute."
            : "GPU telemetry unavailable: " + (gpuErrors.FirstOrDefault() ?? "No samples returned.");
        string interpretation = $"This test submits up to {participants} concurrent client HTTP requests, bypassing gameplay client limits. Backend parallel values describe its actual configured prediction slots. GPU utilization and KV-cache offload do not establish model weight placement or prove {participants} simultaneous GPU predictions. The two waves exercise message delivery and replies, not semantic conversation quality or sustained ecosystem performance.";
        string stopped = token.IsCancellationRequested ? "Stopped by cancellation." : deadline.IsCancellationRequested ? "Stopped at the three-minute overall deadline." : "";
        Notify("Finished");
        return new(started, participants, participants * 2, dispatched.Length, valid.Length, dispatched.Count(r => !r.Success), requests.Count(r => !r.WasDispatched),
            participantsDone, conversationsDone, peak, timer.Elapsed.TotalSeconds, Percentile(latencySamples, .5), Percentile(latencySamples, .95),
            totals.TotalOutputTokens.HasValue && timer.Elapsed.TotalSeconds > 0 ? totals.TotalOutputTokens.Value / timer.Elapsed.TotalSeconds : null,
            totals, deadline.IsCancellationRequested, stopped, backend, samples, gpuStatus, interpretation, requests);
    }

    private static async Task<BackendModelObservation[]> ObserveBackendAsync(ModelProfile[] profiles, CancellationToken token)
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
                                if (instance.GetProperty("id").GetString() == profile.ApiModelId) match = instance;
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

    private static async Task SampleGpuAsync(Stopwatch timer, ConcurrentBag<GpuSample> samples, ConcurrentBag<string> errors, CancellationToken token)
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
            try { await Task.Delay(250, token).ConfigureAwait(false); } catch (OperationCanceledException) { return; }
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
