using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;

public static class BenchmarkProtocolChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        await using (var server = new BenchmarkStubServer())
        {
            var report = await CommunicationBenchmark.RunAsync(server.Profiles, 4);
            check(report.SuccessfulRequests == 8 && report.ParticipantsCommunicatingBothRounds == 4 && report.SuccessfulPairedConversations == 2,
                "benchmark completes two message waves through a loopback API");
            check(report.Requests.Select(r => r.ParticipantId).Distinct().Count() == 4 && report.PeakClientHttpRequests is >= 2 and <= 4,
                "benchmark maintains independent participant IDs and bounded client concurrency");
            bool receivedPartnerMessage = report.Requests.Where(r => r.Round == 2).All(reply =>
            {
                var greeting = report.Requests.Single(r => r.Round == 1 && r.ParticipantId == reply.PartnerId);
                return reply.ReceivedMessage == greeting.Speech;
            });
            check(receivedPartnerMessage && server.ReplyPrompts.All(p => p.Contains("Hello from Bii-", StringComparison.Ordinal)),
                "benchmark sends each partner's actual first utterance in the reply prompt");
            check(report.Tokens.TotalPromptTokens == 80 && report.Tokens.TotalOutputTokens == 40 && report.Tokens.TotalReasoningTokens == 0,
                "benchmark sums exact reported prompt, output and reasoning token usage");
        }

        await using (var server = new BenchmarkStubServer())
        {
            var actors = Enumerable.Range(0,6).Select(i => new BenchmarkParticipant(Guid.NewGuid(), $"Limited-{i}",server.Profiles[i%2].RegistryId)).ToArray();
            var report = await CommunicationBenchmark.RunForSetupAsync(server.Profiles, actors, inferencePermits: 1);
            check(report.SuccessfulRequests == 12 && report.PeakClientHttpRequests == 1 && report.InferencePermitLimit == 1,
                "current-setup benchmark shares the world's inference permit budget across both model profiles");
        }

        await using (var server = new BenchmarkStubServer(missingUsage: true))
        {
            var report = await CommunicationBenchmark.RunAsync(server.Profiles, 4);
            check(report.SuccessfulRequests == 8 && report.Tokens.TotalPromptTokens == null && report.Tokens.TotalOutputTokens == null
                && report.Tokens.TotalReasoningTokens == null && report.OutputTokensPerSecond == null,
                "benchmark preserves missing token usage as unknown instead of inventing zero totals");
            check(report.Tokens.RequestsWithPromptUsage == 0 && report.Tokens.RequestsWithOutputUsage == 0
                && report.ToSummary().Contains("unknown total", StringComparison.Ordinal),
                "benchmark summary distinguishes unknown totals from known usage coverage");
        }

        await using (var server = new BenchmarkStubServer(holdResponses: true))
        {
            using var cancel = new CancellationTokenSource();
            Task<BenchmarkReport> run = CommunicationBenchmark.RunAsync(server.Profiles, 50, token: cancel.Token);
            try
            {
                // Wait for real HTTP admission, rather than relying on a timing-sensitive sleep.
                await server.FiftyRequestsEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
                cancel.Cancel();
                var report = await run.WaitAsync(TimeSpan.FromSeconds(10));
                check(report.WasCanceled && report.RequestsDispatched == 50 && report.SuccessfulRequests == 0 && report.SkippedRequests == 50,
                    "benchmark cancellation stops 50 active requests and skips the reply wave");
                check(report.PeakClientHttpRequests == 50 && server.PostCount == 50,
                    "canceled benchmark sends no second-wave HTTP requests");
            }
            finally
            {
                cancel.Cancel();
                // Complete cancellation before disposing the stub, even when a check throws.
                try { await run.WaitAsync(TimeSpan.FromSeconds(10)); } catch (OperationCanceledException) { }
            }
        }

        await using (var server = new BenchmarkStubServer(wrongModel: true))
        {
            var report = await CommunicationBenchmark.RunAsync(server.Profiles, 4);
            check(report.SuccessfulRequests == 0 && report.FailedRequests == 4 && report.SkippedRequests == 4
                && report.ParticipantsCommunicatingBothRounds == 0 && report.SuccessfulPairedConversations == 0,
                "benchmark rejects a substituted model without claiming successful communication");
            check(report.Requests.Where(r => r.WasDispatched).All(r => r.Error?.Contains("different model", StringComparison.Ordinal) == true),
                "benchmark reports exact model-identity failures");
        }
    }

    private sealed class BenchmarkStubServer : IAsyncDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _stop = new();
        private readonly ConcurrentBag<Task> _handlers = [];
        private readonly Task _listen;
        private readonly bool _missingUsage, _wrongModel, _holdResponses;
        private int _postCount;

        public ModelProfile[] Profiles { get; }
        public int PostCount => Volatile.Read(ref _postCount);
        public ConcurrentBag<string> ReplyPrompts { get; } = [];
        public TaskCompletionSource FiftyRequestsEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public BenchmarkStubServer(bool missingUsage = false, bool wrongModel = false, bool holdResponses = false)
        {
            _missingUsage = missingUsage; _wrongModel = wrongModel; _holdResponses = holdResponses;
            var reservation = new TcpListener(IPAddress.Loopback, 0);
            reservation.Start();
            int port = ((IPEndPoint)reservation.LocalEndpoint).Port;
            reservation.Stop();
            string endpoint = $"http://127.0.0.1:{port}";
            _listener.Prefixes.Add(endpoint + "/"); _listener.Start();
            Profiles = [
                new ModelProfile { RegistryId = "ground-default", ApiModelId = "test-ground", Endpoint = endpoint + "/v1" },
                new ModelProfile { RegistryId = "sun-default", ApiModelId = "test-sun", Endpoint = endpoint + "/v1" }
            ];
            _listen = ListenAsync();
        }

        private async Task ListenAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                HttpListenerContext context;
                try { context = await _listener.GetContextAsync(); }
                catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { break; }
                _handlers.Add(HandleAsync(context));
            }
        }

        private async Task HandleAsync(HttpListenerContext context)
        {
            try
            {
                string body;
                if (context.Request.HttpMethod == "GET") body = "{\"models\":[]}";
                else
                {
                    using var reader = new StreamReader(context.Request.InputStream);
                    using var request = JsonDocument.Parse(await reader.ReadToEndAsync(_stop.Token));
                    string model = request.RootElement.GetProperty("model").GetString()!;
                    string system = request.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
                    string prompt = request.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!;
                    if (prompt.Contains("Reply directly", StringComparison.Ordinal)) ReplyPrompts.Add(prompt);
                    if (Interlocked.Increment(ref _postCount) == 50) FiftyRequestsEntered.TrySetResult();
                    if (_holdResponses) await Task.Delay(Timeout.Infinite, _stop.Token);
                    else await Task.Delay(30, _stop.Token);
                    string name = system.Split(' ', StringSplitOptions.RemoveEmptyEntries)[2].TrimEnd(',');
                    string speech = JsonSerializer.Serialize(new { speech = "Hello from " + name + "." });
                    body = JsonSerializer.Serialize(new
                    {
                        model = _wrongModel ? "unexpected-model" : model,
                        choices = new[] { new { finish_reason = "stop", message = new { content = speech } } },
                        usage = _missingUsage ? null : new { prompt_tokens = 10, completion_tokens = 5, completion_tokens_details = new { reasoning_tokens = 0 } }
                    });
                }
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                context.Response.ContentType = "application/json";
                context.Response.ContentLength64 = bytes.Length;
                await context.Response.OutputStream.WriteAsync(bytes, _stop.Token);
                context.Response.Close();
            }
            catch (Exception e) when (e is OperationCanceledException or HttpListenerException or IOException or ObjectDisposedException)
            {
                try { context.Response.Abort(); } catch (ObjectDisposedException) { }
            }
        }

        public async ValueTask DisposeAsync()
        {
            _stop.Cancel(); _listener.Stop();
            await _listen;
            await Task.WhenAll(_handlers);
            _listener.Close(); _stop.Dispose();
        }
    }
}
