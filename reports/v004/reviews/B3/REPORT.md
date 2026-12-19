# B3: backend selection and portable compatibility

**Source:** integrated pre-version-bump candidate `881c091ff951aa44bda8bef500df2a883b5a8952`, tree `b21f3a96b6affd018a98395683467acedec4f29c`. Actual DLL identities and raw aggregate observations are in [RECEIPT.json](RECEIPT.json). No real owners' profiles, credentials, models or worlds were used. No production files were edited.

## Independent observations

- **PASS: 41 assertions, including 15 deliberate refusals**, in the new B3 entry-point probe. A given portable Ground/Sun pair was carried between two artificial machines. A direct selection on one did not follow its named setup to the other. Direct CLI wins over persisted Bionic, explicit Bionic wins over persisted direct, neither override rewrites the store, and corrupt/null/duplicate/missing fields do not silently select a backend. Explicit direct and Bionic recovery preserve the original unreadable bytes. A reviewed machine changes only operational limits; altered Thinking requires an explicit rebind. An exact owned session ID cannot enter the named import, whereas a similar legitimate logical ID can.
- **PASS: actual ordinary hub recovery**, not the dedicated in-game development fixture. A guarded Godot script opened the ordinary Settings → Models & performance → Direct backend setup, observed that a malformed machine file could not activate the backend, pressed the real archive button, then verified the original bytes survived exactly once and the app did not create an implicit Bionic choice.
- **PASS: reproduced A6**: 39 assertions, including 15 deliberate negatives, on the separate copied-SQLite/portable-profiles suite (not added to B3 counts); the native headless copy advanced to an automatic checkpoint at 8.00 simulated seconds and saved newer progress on WM-close at 11.35 simulated seconds, preserving the automatic checkpoint. Actual source version was **0.03.7 (pre-bump)**. The direct-setup native fixture separately passed lazy first run/no provider/no lease and deliberate compatibility with unchanged profiles. The native P6 menu checked keyboard navigation, rollback, failed save and save-on-close.
- **Fixture issue raised:** on an otherwise pristine checkout the existing main-menu mock conversation check failed at its diagnostic-file write in `CreationUiChecks.cs:19`, before printing a success marker. Precreating the ignored `work/creation-ui` directory, with no production changes, yielded `FRONGLET_MAIN_MENU_CHAT_OK real_models=False no_world=True no_save=True sound=True exact_draft=True cleanup=True`. This is a fixture prerequisite, not a passed cold invocation. The coordination owner was notified.
- **Reciprocal B6:** independently ran B6's 13 archive/scope auditor self-tests; all passed. Its scoped audit on this exact review tree found seven protected paths and all 2,745 sparse historical blobs unchanged (96 changed paths). B6 separately reproduced B3's 41 assertions, including all 15 refusal controls. These are not an audit of the still-unsealed final archive.

## Reproduce from a disposable checkout

Use a fresh user-data/config root, imported matching Godot 4.7.2 .NET project, .NET SDK 11.0.101 and the Linux test-only SQLite ABI mapping when applicable. Do not copy a replacement Windows system DLL. Use `--godot` with the actual matching executable.

```text
dotnet build Fronglet.csproj
<Godot> --headless --path . --editor --import
dotnet run -c Release --project tools/v004/review-b3/SelectionProbe.csproj
python -B tools/v004/review-b3/recovery.py --godot <Godot>
dotnet run -c Release --project tools/v004/a6/Compatibility.csproj -- --check
python -B tools/v004/a6/native-save.py --godot <Godot>
<Godot> --headless --path . -- --direct-setup-ui-smoke
<Godot> --headless --path . -- --p6-menu-smoke --p6-keyboard-review
python -c "from pathlib import Path; Path('work/creation-ui').mkdir(parents=True,exist_ok=True)"
<Godot> --headless --path . -- --creation-hub-preview-check
python -B tests/next/v004/review-b6/test_audit.py
```

**Limit:** GPU, real Ground/Sun generation, physical speakers, Windows source/clean export and the final post-bump executable were not tested by B3. A6/B3 native checks fail closed if Godot's actual user directory is not the generated test directory. Linux success does not imply Windows Known Folder redirection.
