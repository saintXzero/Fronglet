# Visual checkpoint proof
Run the standalone, non-networked C# runner from the repository root. It uses disposable procedural worlds and real SQLite current/backups. Test labels print individually, along with packed/plain descriptor size. No test assets or saves are retained. The renderer is not needed.
- First-pass of old v2 through Core migration, stable ID+recipe selection with reordered inputs, no changes to gameplay/RNG. Disabled candidate must read zero project assets.
- Authoritative placement move, deletion, normal chunk expansion adding fresh objects; exact prior recipe restored.
- Real save/load, exactly three older saves, rollback, restore preserved unsaved changes; allowlisted cosmetic only.
- Bad outer/inner versions, forged stamp, wrong world, stale inputs, invalid lengths/digests, wrong registry revision, invalid recipe and missing codec.
- Discrete building stages and same-identity transition, using synthetic presentation-only variants of an actual completed town hall fixture. No autonomous building or performance claims.
- Require central orchestration after integration: `dotnet run -c Release --project tools/visual-save-proof -- --require-wiring`. This additionally exercises failures before rotating backups or replacing the current save.

Offline equivalent for SDK 11.0.101 hosts without normal MSBuild restore: `python3 tools/visual-save-proof/run-offline.py --dotnet-root <existing-sdk-root> --sqlite-dir <existing-linux-sqlite-alias-directory> [--require-wiring]`. Compiles the actual project sources with the local compiler + reference pack; no internet/owner models.
