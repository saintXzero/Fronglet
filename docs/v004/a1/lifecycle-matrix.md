# Direct lifecycle acceptance matrix

Scope: the application adapter and its exact owned/borrowed process boundary, not a graphics run or model-quality test. The shared-weight pair uses one **synthetic** native listener with two logical profile registrations; the owned fixture is an actual child test apphost, not llama.cpp. No weights or user state are required.

Run from repository root with .NET 11:

```sh
dotnet build tools/llama-backend/BackendChecks.csproj -c Release
dotnet tools/llama-backend/bin/Release/net11.0/BackendChecks.dll self-test
```

**Pass gates:** retain every original direct contract/setup check. Complete twenty iterations of each of five paths: verified owned open + exit; verified borrowed open + detach; cancel at the final verified callback in owned and borrowed mode separately; fail the second model file after the first real owned child verifies. No completed fleet may escape a canceled open. The first path must verify exit using the exact retained process handle. The synthetic fixture must still answer the independent health observer after these 100 attempts; that checks survival, **not** inference.

Separate deliberate failures must prove:

- A competing fleet cannot claim a live port or release another owner's reservation.
- Release of non-cooperative local input reports incomplete cleanup. A second opener remains refused; resuming the input permits retry on the *original* binding. No extra generation dispatch occurs.
- A replaced model file at the same path fails its stored digest. An explicitly restored exact file can start again.
- An owned fixture can terminate itself. A separate listener subsequently bound to its old port survives release of the original handle and accepts a new connection.
- After cancellation of a POST that reached a borrowed test server, the local client drains but cannot claim remote quiescence. It detaches without stopping the server. A new borrowed fleet at that port in the same Fronglet session must fail closed.
- Typed context, KV, and unsupported Thinking errors remain distinguishable without echoing upstream content. Unrecognized errors stay generic.
- None of this counts as a local-model reply, Windows exit, memory bound, running game save/load round trip, frame-pacing result, or externally owned daemon drain. For real model, UI, and export gates use the release runbook.

No percentage thresholds or average latency substitute for a failed ownership check.
