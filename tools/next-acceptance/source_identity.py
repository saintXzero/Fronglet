"""Fingerprint actual materialized runtime sources and benchmark code, not just HEAD.
No history traversal, git filters, patch publication, profiling or private config reads."""
import hashlib
import json
from pathlib import Path
import subprocess

from audit import require

ROOTS=("src","assets","tools/next-acceptance","tools/gameplay-soak","tools/llama-backend",
       "tests","project.godot","Main.tscn","Fronglet.csproj","Directory.Build.props","Directory.Build.targets",
       "Directory.Packages.props","global.json","NuGet.Config")
EXT={".cs",".csproj",".sln",".props",".targets",".gd",".gdshader",".tscn",".tres",".png",".json",".svg",".py",".ps1",".cmd",".godot",".config"}
def sha_file(path):
    h=hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda:f.read(1024*1024),b""):h.update(chunk)
    return h.hexdigest()
def effective(root):
    root=Path(root)
    def git(*args):return subprocess.check_output(["git","-C",str(root),*args],stderr=subprocess.DEVNULL)
    rev=git("rev-parse","HEAD").decode().strip()
    tracked=set(git("ls-files","-z","--",*ROOTS).decode().split("\0"))-{""}
    untracked=set(git("ls-files","--others","--exclude-standard","-z","--",*ROOTS).decode().split("\0"))-{""}
    effective_files=[]; extra=0
    for name in sorted(tracked|untracked):
        p=root/name
        if p.suffix.lower() not in EXT or any(s in ("bin","obj","__pycache__") for s in Path(name).parts):continue
        require(not p.is_symlink(),"cannot attest linked runtime input")
        if not p.exists():continue # deleted tracked source is genuinely absent, not a hash of the old blob
        require(p.is_file(),"unexpected source input type")
        effective_files.append((name,sha_file(p)))
        if name in untracked:extra+=1
    require(bool(effective_files),"empty runtime source view")
    digest=hashlib.sha256(json.dumps(effective_files,ensure_ascii=True,separators=(",",":")).encode()).hexdigest()
    changes=git("diff","--name-only","--no-renames","--no-ext-diff","-z","HEAD","--",*ROOTS).decode().split("\0")
    dirty=extra>0 or any(n and Path(n).suffix.lower() in EXT for n in changes)
    return {"gitHead":rev,"effectiveSha256":digest,"runtimeInputCount":len(effective_files),"dirtyRuntimeInputs":dirty,
            "untrackedRuntimeInputCount":extra,"method":"sorted-path+sha256-bytes:v1; source/assets/test/acceptance; owner config and reports excluded"}
