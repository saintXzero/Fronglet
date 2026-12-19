"""Independently verify and index-replay the final repair ZIP onto a fresh Sam seed."""
from pathlib import Path, PurePosixPath
import argparse
import fnmatch
import hashlib
import json
import os
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import unicodedata
import zipfile

BASE, TREE = "d529180e8cfff95509385c3b0a2c2685637fcfdf", "19bba4867a219b0bbd5583f46fd462e3836977ae"
OLD_TAG = "790cbace4b1d0825168be8cf4e540c91f7d5b5d9"
OLD_OUTER = "79d91b00c134bdf8bfc3386e5089c0e3d8d0ce8a1e7cf77fc1273d822e19993d"
OLD_EXPORT = "bc2343f112f5b70dc2795936b46b48e93e2e236687d5b8619da0033a60dc1164"


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def no_duplicates(pairs):
    values = {}
    for key, value in pairs:
        check(key not in values, "duplicate serialized key")
        values[key] = value
    return values


def object_bytes(data):
    return json.loads(data.decode("utf-8-sig"), object_pairs_hook=no_duplicates,
                      parse_constant=lambda value: check(False, "nonfinite JSON value"))


def sha(stream):
    h = hashlib.sha256()
    for chunk in iter(lambda:stream.read(1 << 20),b""):
        h.update(chunk)
    return h.hexdigest()


def file_sha(path):
    with path.open("rb") as f:
        return sha(f)


def member(path):
    q = PurePosixPath(path)
    check(bool(q.parts) and path == q.as_posix() and not q.is_absolute()
          and not any(i in path for i in ("\\",":","\0"))
          and all(p not in ("..",".") and p.rstrip(". ") == p and len(p) > 0
                  and re.fullmatch(r"(?i)(con|prn|aux|nul|com[0-9]|lpt[0-9])(?:\..*)?",p) is None for p in q.parts),
          "unexpected/non-portable ZIP path")
    return q


def inventory(z):
    entry = {}
    identities = set()
    for i in z.infolist():
        name = i.filename[:-1] if i.is_dir() else i.filename
        member(name)
        k = unicodedata.normalize("NFC",name).casefold()
        check(k not in identities,"duplicate, Unicode or case-aliased ZIP path")
        identities.add(k)
        mode = stat.S_IFMT(i.external_attr >> 16)
        check(not i.flag_bits & 1 and mode in (0, stat.S_IFREG, stat.S_IFDIR)
              and (mode != stat.S_IFDIR or i.is_dir()), "encrypted/special-file ZIP entry")
        if not i.is_dir():
            entry[i.filename] = i
    check(z.testzip() is None, "invalid ZIP CRC")
    return entry


def hashed(z):
    entries = inventory(z)
    check("SHA256SUMS.txt" in entries, "missing archive checksum ledger")
    hits = set()
    for line in z.read("SHA256SUMS.txt").decode("utf-8-sig").splitlines():
        # Both Generators use a hash, whitespace, and the literal relative filename.
        h,n = line.split(maxsplit=1)
        n=n.removeprefix("*").removeprefix("./")
        check(re.fullmatch(r"[a-f0-9]{64}",h) and n in entries and n not in hits and n!="SHA256SUMS.txt",
              "invalid, missing or duplicated archive checksum path")
        with z.open(n) as f:
            check(sha(f)==h,"wrong member SHA-256: "+n)
        hits.add(n)
    check(hits==set(entries)-{"SHA256SUMS.txt"}, "archive contains missing or unledgered members")
    return entries


def inspect_artifact(path, expected_commit, expected_tree, kind):
    with zipfile.ZipFile(path) as z:
        entries=inventory(z)
        meta=object_bytes(z.read("PACKAGE.json"))
        check(meta["source"]=={"commit":expected_commit,"tree":expected_tree}, "embedded artifact source stamp differs")
        check(meta["version"]=="0.04" and meta["sdk"]=="11.0.101" and "11.0.1 win-x64" in meta["runtime"],
              "unexpected packaged runtime/version")
        m=meta["files"]
        check(set(m)==set(entries)-{"PACKAGE.json"},"unexpected/missing embedded manifest paths")
        protected={"config/world.json","config/Models/ground.json","config/Models/sun.json",
                   "config/Presets/genesis.json","config/Species/ground.json","config/Species/sun.json"}
        check({p for p in m if p.startswith("config/")}==protected,
              "embedded six sidecars do not preserve absent seventh config state")
        required={"Fronglet.exe","Fronglet.pck","licenses/Godot-LICENSE.txt","licenses/THIRD_PARTY_NOTICES.md",
                  "data_Fronglet_windows_x86_64/Fronglet.dll","data_Fronglet_windows_x86_64/Fronglet.Core.dll"}
        check(required <= set(m), "required game/runtime/license bits missing")
        for p,h in m.items():
            check(not p.casefold().endswith((".gguf",".sqlite",".sqlite-wal",".sqlite-shm",".pdb"))
                  and "override.cfg" != p.casefold(), "private or unsupported embedded release payload")
            with z.open(p) as f:
                check(sha(f)==h,"embedded manifest hash mismatch: "+p)
        return {"sourceCommit":expected_commit,"sourceTree":expected_tree,
                "sha256":file_sha(path),"dllSha256":m["data_Fronglet_windows_x86_64/Fronglet.dll"],
                "coreDllSha256":m["data_Fronglet_windows_x86_64/Fronglet.Core.dll"],
                "nativeRuntime":meta["runtime"],"provenance":kind,"members":len(entries),
                "windowsExecution":"NOT RUN by B5"}


def replay(input_zip, return_zip, outer_sha=None):
    if outer_sha is not None:
        check(file_sha(return_zip)==outer_sha,"wrong sealed outer SHA-256")
    with tempfile.TemporaryDirectory(prefix="fronglet-b5-replay-") as directory, \
         zipfile.ZipFile(input_zip) as incoming, zipfile.ZipFile(return_zip) as sealed:
        tmp=Path(directory)
        hashed(incoming)
        ini=tmp/"seed"
        # Safe after complete path/special-file/CRC/hash checks; seed dirs from trusted original.
        incoming.extractall(ini)
        meta=object_bytes(incoming.read("BASELINE.json"))
        check(meta["commit"]==BASE and meta["tree"]==TREE, "wrong task baseline")
        ownership=object_bytes(incoming.read("OWNERSHIP.json"))
        rules={role["id"]:role["paths"] for role in ownership["agents"]}
        src=ini/"source"
        subprocess.run([sys.executable,str(ini/"bootstrap_source.py")],cwd=ini,check=True,capture_output=True)
        env=dict(os.environ)
        for k in tuple(env):
            if k.startswith("GIT_"):
                del env[k]
        env.update(GIT_CONFIG_NOSYSTEM="1",GIT_CONFIG_GLOBAL=os.devnull,GIT_TERMINAL_PROMPT="0")
        def g(*args,data=None,temporary_index=False):
            return subprocess.run(["git","-C",str(src),*args],input=data,stdout=subprocess.PIPE,stderr=subprocess.PIPE,check=True,
                                  env=dict(env,GIT_INDEX_FILE=str(tmp/"index")) if temporary_index else env).stdout
        def name_paths(raw):
            return [x.decode("utf-8") for x in raw.split(b"\0") if x]
        def git_tree_entry(revision,path):
            result=g("ls-tree","-z",revision,"--",path)
            if not result:
                return None,None
            header,name=result.rstrip(b"\0").split(b"\t",1)
            mode,kind,blob=header.decode().split()
            check(name.decode("utf-8")==path and kind=="blob" and mode in ("100644","100755"),"path mode not regular")
            data=g("cat-file","blob",blob)
            return {"mode":mode,"gitBlob":blob,"sha256":hashlib.sha256(data).hexdigest()},data
        check(g("rev-parse","HEAD","HEAD^{tree}").decode().split()==[BASE,TREE],"fresh bootstrap identity mismatch")
        check(not g("status","--porcelain","--untracked-files=all") and not g("remote"),"bootstrap not offline and clean")
        check(g("rev-parse","v0.03.7^{}").decode().strip()==OLD_TAG,"existing baseline tag changed")
        shutil.copyfile(src/".git"/"index",tmp/"index")
        checked=hashed(sealed)
        chain=object_bytes(sealed.read("integration/CHAIN.json"))
        check(chain["baselineCommit"]==BASE and chain["baselineTree"]==TREE,"wrong return baseline")
        prev=BASE
        patched=set()
        authored=set()
        for row in chain["steps"]:
            patch, raw_commit = row["patch"], row["rawCommit"]
            check(patch in checked and raw_commit in checked and patch not in patched and raw_commit not in authored
                  and row["parent"]==prev,"chain graph not exact linear replay")
            data=sealed.read(patch)
            # Apply email-harbored diff to an independent alternate INDEX ONLY.
            # Git checks old object IDs and patch text/modes; omitted old reports are never fetched.
            check(g("apply","--cached","--check","--whitespace=nowarn",data=data,temporary_index=True)==b"","patch check failed")
            g("apply","--cached","--whitespace=nowarn",data=data,temporary_index=True)
            tree=g("write-tree","--missing-ok",temporary_index=True).decode().strip()
            check(tree==row["tree"],"replayed index tree differs")
            raw=sealed.read(raw_commit)
            check(raw.startswith(f"tree {tree}\nparent {prev}\n".encode()),"raw commit has different parent/tree")
            oid=g("hash-object","-w","-t","commit","--stdin",data=raw).decode().strip()
            check(oid==row["commit"],"authored commit hash mismatch")
            lane=row["lane"]
            if lane in rules:
                author=g("show","-s","--format=%ae",oid).decode().strip()
                check(author.lower()==lane.lower()+"@fronglet.invalid","role author changed")
                for path in name_paths(g("diff","--name-only","--no-renames","-z",prev,oid)):
                    check(any(fnmatch.fnmatchcase(path,p) for p in rules[lane]),"unexpected lane scope: "+lane+" "+path)
            else:
                check(lane in ("COORD","Dot","ROOT"),"unrecorded author role")
            prev=oid
            patched.add(patch)
            authored.add(raw_commit)
        check(prev==chain["finalCommit"] and tree==chain["finalTree"],"final replay source identity mismatch")
        changed=name_paths(g("diff","--name-only","--no-renames","-z",BASE,prev))
        for path in changed:
            check(path not in ownership["protectedConfig"] and not any(fnmatch.fnmatchcase(path,p) for p in ownership["prohibited"]),
                  "repair changed frozen production/config/assets/project scope")
        records=object_bytes(sealed.read("integration/changed-files.json"))
        check([r["path"] for r in records]==changed,"fallback ledger paths differ from exact replay")
        needed=set()
        for r in records:
            path=r["path"]; member(path)
            b,_=git_tree_entry(BASE,path)
            after,body=git_tree_entry(prev,path)
            check(b==r["baseline"] and after==r["final"] and (after is None)==r["deletion"],
                  "fallback blob identity.Mode or deletion mismatch")
            n="integration/changed-files/"+path
            if after is not None:
                check(sealed.read(n)==body,"fallback bytes differ")
                needed.add(n)
        check({p for p in checked if p.startswith("integration/changed-files/")}==needed,"unexpected fallback copies")
        check(g("rev-parse","HEAD").decode().strip()==BASE and not g("status","--porcelain","--untracked-files=all")
              and not g("remote") and g("rev-parse","v0.03.7^{}").decode().strip()==OLD_TAG,
              "independent replay mutated original checkout or its release tag")
        embedded = [n for n in checked if n.startswith("artifacts/") and n.endswith(".zip")]
        check(len(embedded)<=1,"more than one Windows candidate ZIP")
        artifact = None
        if embedded:
            dst=tmp/"export.zip"
            with sealed.open(embedded[0]) as source, dst.open("wb") as target:
                shutil.copyfileobj(source,target)
            got=file_sha(dst)
            if got==OLD_EXPORT:
                artifact=inspect_artifact(dst,BASE,TREE,"original compiled artifact retained, not rebuilt or restamped")
            else:
                artifact=inspect_artifact(dst,prev,tree,"newly built for final source")
        return {"status":"PASS","independentReplay":"fresh input bootstrap; cached index patch application, not packaged replay.py",
                "outerSha256":file_sha(return_zip),"bytes":return_zip.stat().st_size,"members":len(checked),
                "payloadHashes":len(checked)-1,"base":BASE,"finalCommit":prev,"finalTree":tree,"patches":len(patched),
                "fallbackPaths":len(records),"frozenScope":"UNCHANGED","existingTag":"UNCHANGED","artifact":artifact}


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input",type=Path,help="Exact Sam acceptance-repair seed ZIP")
    parser.add_argument("sealed",type=Path,help="Exact final return ZIP")
    parser.add_argument("--expected-sha256")
    args=parser.parse_args()
    print(json.dumps(replay(args.input,args.sealed,args.expected_sha256),indent=2))


if __name__=="__main__":
    try:
        main()
    except (ValueError,KeyError,TypeError,OSError,zipfile.BadZipFile,subprocess.CalledProcessError) as e:
        if isinstance(e,subprocess.CalledProcessError):
            print(e.stderr.decode(errors="replace").strip(),file=sys.stderr)
        sys.exit("independent archive review failed: "+str(e))
