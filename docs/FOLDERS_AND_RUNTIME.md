# Project folders and shared Godot

For the **developer source launch**, work in the chosen Fronglet checkout and register the matching editor once. For a **Windows export**, use the packaged launch instructions and dependency manifest, not this developer resolver. For direct cognition, [review model bindings](RELEASE_V004.md) on this computer; keep machine configuration separate from portable saves.

| Location | Purpose |
| --- | --- |
| `Documents\Fronglet` | Current v0.04 development and source-play folder; Git history and working branches |
| `Documents\Fronglet-Releases\v0.04-Windows-x64` | Tested self-contained v0.04 export; start `Fronglet.exe` |
| `Documents\Fronglet-Releases\v0.03.1` | Preserved v0.03.1 source release with a shared-runtime launcher |
| `Documents\Fronglet-Archive\v0.02-owner-copy` | Older owner checkout, retaining its configuration and Git history |
| `Documents\Fronglet\work\archive\v0.03-integration` | Preserved Coda integration worktree; not the current game |
| `Documents\Fronglet\work` | Ignored test outputs, disposable worlds, reports and baseline worktrees |
| `Tools\Godot\4.7.2-mono` | Shared Godot .NET installation for all current launchers |
| `%APPDATA%\Godot\app_userdata\Fronglet\worlds` | Personal worlds and rollback backups; independent of source version |

The former download folders contain forwarding launchers and a `FOLDER MOVED.txt` pointer. Older copies of the engine inside preserved archives are retained; launchers use the registered shared engine. Moving source folders does not move personal saves. All versions still use the same save-library location, so use checkpoints and copied worlds when testing an older version.

## Set up another PC or engine location

Keep the complete **Godot 4.7.2 .NET** distribution together, including `GodotSharp`. Extract it once outside game versions, then run:

```powershell
./tools/Setup-Godot.ps1 -GodotPath 'C:\Users\you\Tools\Godot\4.7.2-mono\Godot_v4.7.2-stable_mono_win64_console.exe'
```

This writes only `%LOCALAPPDATA%\Fronglet\runtime.json`. No machine-specific absolute engine path is committed. Updated launchers resolve an explicit `-GodotPath`, then `FRONGLET_GODOT_PATH`, then that registration, then `%USERPROFILE%\Tools\Godot\4.7.2-mono`, then the original adjacent-engine layout. An invalid explicit selection fails clearly. They do not recursively search archived projects.

`tools/Test-GodotResolver.ps1` exercises discovery precedence, paths with spaces, archived-engine exclusion and rejection of missing/non-.NET engines. The regular regression script uses the same resolver.
