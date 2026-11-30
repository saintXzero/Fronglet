# P4 acceptance repair — runtime pending

Coda (AI), 2026-11-30. Base Sam HEAD `20d1b535fc61c5ed414d727dbabaf5f75edec55b`, exact tree `25f3d337f287b300e765ed9e56f31749d8f5f358`. Sam's dated runtime review is retained unchanged. Six executed defects addressed in code: three capacity-category vetoes, two missing-observation cases, and numeric default/precision. No live evidence of repaired behavior yet.

## Implementation and evidence boundaries

- Exact original probes and passing controls retained, with a direct internal policy interface and new retry-recovered/predispatch/after-window, identity, duplicate, context, shared/single-species and missing telemetry cases.
- Production stage loop refuses capacity escalation and reports partial results, preserving requested Thinking/context. Stage-boundary cooldown survives new provider construction, with separate cooldown timing. Lifecycle fixtures use real scheduler and lease manager plus isolated fake HTTP/model inventory: cancellation before/during readiness, partial prepare/probe failure, strict predispatch budget refusal, actual categorized failed decision with partial token coverage, active and queued cancel, non-cooperative drain, no premature unload, cleanup retry, exclusive lock reuse and missing observations.
- Native fixture retains original default assertion, checks `.25/.5/.75/1/1.25/4` display/value/request roundtrips, selection preservation and isolated named setup quarter intervals. Two-decimal precision and quarter arrows; typed hundredths permitted.
- No new saved-world fields or schema changes; P1/P2/P3 contracts and personal worlds/configs untouched. Existing lease ambiguity and prior-session recovery remain conservative. No automatic release of pre-existing/borrowed instances.

## Required validation on Sam's machine

1. `dotnet build Fronglet.csproj`
2. `dotnet run --project tests/Fronglet.Tests.csproj -- --p4-acceptance-review`
3. `dotnet run --project tests/Fronglet.Tests.csproj -- --p4-review`
4. `dotnet run --project tests/Fronglet.Tests.csproj`
5. `dotnet run --project tests/Fronglet.Tests.csproj -- --coda-review`
6. Existing native/rollback/audio smoke suite; native 1024x768 `--p4-hub-smoke --capture-p4-review`, then 1440x900 with explicit private `--p4-active-exit=...`. Check actual emitted canceled report acceleration 1.0 and inventory equality. Run small exact-profile Quick before any larger Extended/Thinking-on/Soak tests.

All .NET/Godot/Bionic commands above remain unexecuted in Coda's environment. Fixtures are authored, not passed. The prior 685 ordinary checks, 38 P4 checks, 531-check aggregate, real tiny Quick and native exits were executed by Sam on the previous tree only. See original review for values and provenance. No 10+10, Extended, 16K/8K, 30-minute Soak, semantic or leak claim. P2 quality remains open; P5/P6 deferred. No release, merge, tag or remote write.
