# Working on Fronglet

Read AGENTS.md, docs/ARCHITECTURE.md, docs/KNOWN_ISSUES.md and reports/LATEST.md before changing code. Godot 4 .NET and the matching .NET SDK are required; weights, personal saves and the Godot installation are not included in Git.

Use a branch for each change, such as codex/queued-minds or claude/world-art, and open a pull request. Keep commits small and explain validation. Run tools/Test-Fronglet.ps1 and relevant actual Godot captures. Do not merge another contributor's unfinished work or overwrite local owner configuration.

Agent labels are Git authors, not independent GitHub accounts. Codex-authored commits use `Codex (AI) <codex-ai@fronglet.invalid>`; Claude can use `Claude (AI) <claude-ai@fronglet.invalid>`. The .invalid addresses deliberately do not impersonate a real account. The authenticated owner's account pushes the commits. Preserve authorship when integrating changes.

Completed prototype updates use display versions v0.01, v0.02, v0.03 and matching Git tags. project.godot application/config/version is the source of the displayed version. Run tools/Bump-Version.ps1 once for a completed update, validate it, then commit and tag that release. Maintenance builds may add a patch suffix, such as v0.03.1, to keep a reserved next feature version intact; use tools/Bump-Version.ps1 -Maintenance. Internal work-in-progress commits do not each receive a release number. Save schema versions are independent.

For rollback, prefer a new commit reverting a selected change, or check out a release tag in a separate folder. Do not force-push shared branches or delete history. In-game checkpoint rollback is separate from code rollback; back up personal saves before changing builds.

Public repository access permits reading. Pushing requires authorized repository access; outside contributors can submit pull requests from their forks. Never commit credentials, local API secrets, model weights, personal saves, engine binaries or machine caches.
