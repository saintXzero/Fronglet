using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Fronglet.Inference;

public sealed record ModelProfile
{
    public string RegistryId { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string ApiModelId { get; init; } = "";
    public string Endpoint { get; init; } = "http://127.0.0.1:1244/v1";
    public int MaxOutputTokens { get; init; } = 120;
    public float Temperature { get; init; } = .65f;
    public int ConcurrencyLimit { get; init; } = 4;
    public int RequestTimeoutSeconds { get; init; } = 30;
    public int ContextLength { get; init; } = 2048;
    public int MaxFrongs { get; init; } = 40;
    public float TopP { get; init; } = .9f;
    public bool EnableThinking { get; init; }
    public void Validate()
    {
        if (RegistryId is not ("ground-default" or "sun-default") || string.IsNullOrWhiteSpace(ApiModelId) || !Uri.TryCreate(Endpoint,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || ConcurrencyLimit is < 1 or > 50 || RequestTimeoutSeconds is < 1 or > 180 || ContextLength is < 512 or > 32768 || MaxFrongs is < 0 or > 1000 || MaxOutputTokens is < 16 or > 512 || !float.IsFinite(Temperature) || Temperature is < 0 or > 2 || !float.IsFinite(TopP) || TopP is <= 0 or > 1)
            throw new InvalidDataException("Invalid model profile: " + RegistryId);
    }
}
public sealed class LocalInferenceProvider : IInferenceProvider
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly Dictionary<string, ModelProfile> _profiles;
    private readonly Dictionary<string, SemaphoreSlim> _limits;
    private long _completed, _failed, _outputTokens;
    private double _lastLatency;
    public string Label => "LIVE · configured API · individual creature cognition";
    public long Completed => Interlocked.Read(ref _completed);
    public long Failed => Interlocked.Read(ref _failed);
    public long OutputTokens => Interlocked.Read(ref _outputTokens);
    public double LastLatencyMs => Volatile.Read(ref _lastLatency);
    public LocalInferenceProvider(IEnumerable<ModelProfile> profiles)
    {
        _profiles = profiles.ToDictionary(p => p.RegistryId);
        if (_profiles.Count != 2) throw new InvalidDataException("Two valid local model profiles are required.");
        foreach(var profile in _profiles.Values) profile.Validate();
        _limits = _profiles.ToDictionary(p => p.Key, p => new SemaphoreSlim(p.Value.ConcurrencyLimit));
    }
    public static ModelProfile[] LoadProfiles(string directory) => Directory.GetFiles(directory, "*.json").Select(path => JsonSerializer.Deserialize<ModelProfile>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException(path)).ToArray();
    public async Task ValidateAsync(CancellationToken token)
    {
        foreach (var group in _profiles.Values.GroupBy(p => p.Endpoint))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(5));
            using var response = await Http.GetAsync(group.Key.TrimEnd('/') + "/models", timeout.Token); response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var ids = json.RootElement.GetProperty("data").EnumerateArray().Select(m => m.GetProperty("id").GetString()).ToHashSet();
            foreach (var profile in group) if (!ids.Contains(profile.ApiModelId)) throw new InvalidOperationException($"Bionic does not list required model {profile.ApiModelId}. Load it before entering the world.");
        }
    }
    public async Task<Decision> DecideAsync(DecisionContext context, CancellationToken cancellationToken)
    {
        var profile = _profiles[context.ModelProfile];
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeout.CancelAfter(TimeSpan.FromSeconds(profile.RequestTimeoutSeconds));
        var limiter = _limits[profile.RegistryId];
        await limiter.WaitAsync(timeout.Token);
        var timer = Stopwatch.StartNew();
        try
        {
            var actions = new List<string> { "explore", "wait" };
            if (context.Energy < 95) actions.Insert(1,"sleep");
            if (context.NearestFood != null) actions.Insert(context.Hunger > 45 ? 0 : 1,"eat");
            if (context.Nearby != null && context.SocialOpportunity) actions.Insert(context.Hunger <= 45 ? 0 : 1,"speak");
            if (context.Energy < 25) { actions.Remove("sleep"); actions.Insert(0,"sleep"); }
            string prompt = $"You are {context.Name}, a {context.Species} Frong.\nHunger {(int)context.Hunger}/100 (100=starving). Energy {(int)context.Energy}/100 (0=exhausted).\n" +
                (context.NearestFood != null ? "Food is available: eat relieves hunger.\n" : "No food seen.\n") +
                (context.Nearby != null ? $"Nearby: {context.Nearby.Name}. Speak lets you talk to them.\n" : "Nobody nearby.\n") +
                (context.RecentMemory == null ? "" : "Recent memory: " + context.RecentMemory + "\n") +
                "Explore discovers your surroundings; sleep restores energy; wait stays still.\nAvailable actions: " + string.Join(", ",actions) + ".\nChoose your next action.";
            var body = new
            {
                model = profile.ApiModelId,
                messages = new[] { new { role = "system", content = "You are a small living creature making your own choices. Reply only JSON with action. /no_think" }, new { role = "user", content = prompt } },
                temperature = profile.Temperature, top_p = profile.TopP, max_tokens = profile.EnableThinking?profile.MaxOutputTokens:Math.Min(32,profile.MaxOutputTokens), stream = false,
                reasoning_effort = profile.EnableThinking ? "low" : "none", enable_thinking = profile.EnableThinking, chat_template_kwargs = new { enable_thinking = profile.EnableThinking },
                response_format = new { type = "json_schema", json_schema = new { name = "frong_action", strict = true, schema = new { type = "object", properties = new { action = new { type = "string", @enum = actions } }, required = new[] { "action" }, additionalProperties = false } } }
            };
            using var response = await Http.PostAsJsonAsync(profile.Endpoint.TrimEnd('/') + "/chat/completions", body, timeout.Token);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var root = json.RootElement;
            if (root.GetProperty("model").GetString() != profile.ApiModelId) throw new InvalidDataException("Server returned a different model; refusing substitution.");
            var choice = root.GetProperty("choices")[0];
            if (choice.GetProperty("finish_reason").GetString() == "length") throw new InvalidDataException("Truncated model response.");
            string content = choice.GetProperty("message").GetProperty("content").GetString() ?? "";
            using var parsed = JsonDocument.Parse(content);
            string action = parsed.RootElement.GetProperty("action").GetString() ?? "";
            if (!actions.Contains(action)) throw new InvalidDataException("Unavailable action.");
            string speech = "";
            if (action == "speak")
            {
                var speechBody = new { model = profile.ApiModelId, messages = new[] { new { role="system",content="You are " + context.Name + ", a small Frong. Say one short sentence to the other creature, in at most 12 words. Reply JSON with speech only. /no_think" }, new { role="user",content="Nearby creature: " + context.Nearby!.Name + ". Recent memory: " + (context.RecentMemory ?? "You just met.") } }, temperature=profile.Temperature, top_p=profile.TopP, max_tokens=profile.MaxOutputTokens, reasoning_effort=profile.EnableThinking?"low":"none",enable_thinking=profile.EnableThinking,chat_template_kwargs=new {enable_thinking=profile.EnableThinking},response_format=new {type="json_schema",json_schema=new { name="frong_speech",strict=true,schema=new {type="object",properties=new {speech=new {type="string",maxLength=100}},required=new[]{"speech"},additionalProperties=false} } } };
                using var speechResponse=await Http.PostAsJsonAsync(profile.Endpoint.TrimEnd('/')+"/chat/completions",speechBody,timeout.Token);speechResponse.EnsureSuccessStatusCode();
                using var speechJson=JsonDocument.Parse(await speechResponse.Content.ReadAsStringAsync(timeout.Token));
                if(speechJson.RootElement.GetProperty("model").GetString()!=profile.ApiModelId || speechJson.RootElement.GetProperty("choices")[0].GetProperty("finish_reason").GetString()=="length") throw new InvalidDataException("Invalid speech response.");
                using var speechContent=JsonDocument.Parse(speechJson.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()??"");
                speech=speechContent.RootElement.GetProperty("speech").GetString()??"";
                if(speechJson.RootElement.TryGetProperty("usage",out var speechUsage)) Interlocked.Add(ref _outputTokens,speechUsage.GetProperty("completion_tokens").GetInt32());
            }
            if (speech.Length > 100 || (action == "speak" && speech.Length == 0)) throw new InvalidDataException("Invalid speech.");
            if (root.TryGetProperty("usage", out var usage) && usage.TryGetProperty("completion_tokens", out var tokens)) Interlocked.Add(ref _outputTokens, tokens.GetInt32());
            Interlocked.Increment(ref _completed); Volatile.Write(ref _lastLatency, timer.Elapsed.TotalMilliseconds);
            return new(action, action == "eat" ? context.NearestFood!.Value : action == "explore" ? context.ExploreTarget : context.Position, "Chose to " + action + " through " + profile.ApiModelId + ".", action == "speak" ? context.Nearby?.Id : null, speech);
        }
        catch { Interlocked.Increment(ref _failed); throw; }
        finally { limiter.Release(); }
    }
}
