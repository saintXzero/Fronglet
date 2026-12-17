# Unit 03 | Executed and pending gates

Repository base: `51623817c9994d2ea04f2469ff6fb6e2a892e7b6`, initial tree `c96115360e8cbea1d7deae436ad22076f9d869b9`. Author: Dot Agent 03 (AI), Astra 6.2 Max.

Executed against isolated packaged source (Linux, .NET SDK 11.0.101, runtime 11.0.1; Windows SQLite binding fulfilled by a Linux system SQLite compatibility alias). Temporary HOME and XDG_RUNTIME_DIR, offline NuGet configuration. No model server/owner profile/owner world was read, loaded or contacted. Loopback/mock checks do not require model weights.

| Command from the repository root | Result |
| --- | --- |
| `dotnet build tools/hall-acceptance/HallAcceptance.csproj -c Release` | 0 warnings, 0 errors |
| `dotnet tools/hall-acceptance/bin/Release/net11.0/Fronglet.Tests.dll self-test` | 205/205; baseline 176 plus 29 candidate gates |
| `dotnet build tests/Fronglet.Tests.csproj -c Release` | 0 warnings, 0 errors |
| `dotnet tests/bin/Release/net11.0/Fronglet.Tests.dll` | 1,100/1,100 existing core checks |
| `git diff --check` | clean |

Build flags used here: `--configfile <offline local config> --nologo --disable-build-servers -p:UseSharedCompilation=false`. A reproducible Linux setup supplies writable CLI home/runtime dirs, `DOTNET_ROOT`, and the SQLite compatibility library on `LD_LIBRARY_PATH`. Sam's ordinary supported Windows stack needs no compatibility alias. The initial local setup attempts using the OS read-only .NET first-use directory were unsuccessful; assigning these writable directories resolved them without a code change. The full standalone test transcript is included in `self-test.txt`, the core's final result in `core-result.txt`.

Scope of evidence: All 29 additions are controlled mechanical checks; selection of a goal during these fixtures is scripted and independent of real inference. The live-matrix *preparation* check creates paired frozen input files and restores them in a temporary directory, does not contact the configured test URL, and performs no live trial. Discovery in the daily matrix starts with no seeded hall memory. A real controlled noncontributor meal in the fixture is not a measured spontaneous adoption rate. No new long/native/GPU trial was run. Stale, failed, interrupted and missing outcomes stay in the denominator of subsequent behavioral measurements. Cold prepared worlds still start from the completed-hall development prelude, not a naturally founded uncontrolled town.
