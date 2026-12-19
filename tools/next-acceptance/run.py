"""Fronglet cross-tool acceptance orchestrator. Run with Python 3.10+; help lists fresh-output lanes."""
import argparse
import datetime
import hashlib
import json
import os
import re
from pathlib import Path
import subprocess
import sys
import time

from audit import audit, require, InvalidRun, validate_negative, decoded
from source_identity import effective

ROOT=Path(__file__).resolve().parents[2]
SOAK=Path("tools/gameplay-soak/bin/Release/net11.0/Fronglet.Tests.dll")
CORE=Path("tests/bin/Release/net11.0/Fronglet.Tests.dll")
BACK=Path("tools/llama-backend/bin/Release/net11.0/BackendChecks.dll")
DIRECT_RELEASE=re.compile(
    r"FRONGLET_DIRECT_LLAMA_RELEASE port=([0-9]{1,5}) mode=(owned|borrowed) outcome=(owned-exited|borrowed-untouched) remote_quiescence_proven=(True|False)"
    r"(?: local_requests_drained=(True|False) owned_exit_confirmed=(True|False) had_uncertain_dispatch=(True|False) borrowed_reuse_blocked=(True|False))?"
)


def write(path, data):
    with path.open("x", encoding="utf-8") as f:
        json.dump(data,f,ensure_ascii=True,allow_nan=False,indent=2)
        f.write("\n")


def file_hash(path):
    h=hashlib.sha256()
    with Path(path).open("rb") as f:
        for chunk in iter(lambda:f.read(1024*1024),b""): h.update(chunk)
    return h.hexdigest()


class Session:
    def __init__(self,out,background):
        self.out=out.resolve()
        self.out.mkdir(parents=True,exist_ok=False,mode=0o700)
        self.private=self.out/"private"
        self.private.mkdir(mode=0o700)
        source=effective(ROOT)
        self.manifest={"schema":2,"gitHead":source["gitHead"],"workingSource":source,"backgroundLoad":background,"stages":[],"complete":False,
                       "pcPreset":None,"includePrivateDirectoryInReturn":False}
        self.background=background

    def step(self,name,command,expected_exit=0):
        start=time.monotonic()
        entry={"stage":name,"utc":datetime.datetime.now(datetime.timezone.utc).isoformat(),"exit":None}
        self.manifest["stages"].append(entry)
        with (self.private/(name+".log")).open("xb") as log:
            try:
                result=subprocess.run([str(x) for x in command],cwd=ROOT,stdout=log,stderr=subprocess.STDOUT,check=False)
                entry["exit"]=result.returncode
            finally:
                entry["wallSeconds"]=round(time.monotonic()-start,3)
        entry["expectedExit"]=expected_exit
        require(entry["exit"]==expected_exit,"stage failed: "+name+"; preserve private logs and review cleanup before retry")

    def summarize(self,name,path,native,expected):
        result=audit(path,native=native,expected=expected,background=self.background)
        result["rawSha256"]=file_hash(path)
        write(self.out/(name+".summary.json"),result)
        return result


def process_inventory(path):
    # Read only exact explicit local sidecar. Paths and IDs never enter public receipts.
    spec=decoded(Path(path).read_text(encoding="utf-8-sig"))
    require(isinstance(spec,list) and len(spec)==2,"expected two bound profile specs")
    ids=set(); ports={}
    for raw in spec:
        require(isinstance(raw,dict),"bad profile spec")
        s={k.lower():v for k,v in raw.items()}
        require(len(s)==len(raw),"duplicate case-insensitive sidecar field")
        rid=s.get("registryid");port=s.get("port");mode=s.get("mode")
        require(isinstance(rid,str) and rid and rid not in ids and type(port) is int and 1024<=port<=65535 and mode in ("owned","borrowed"),"invalid expected private binding")
        require(ports.get(port,mode)==mode,"same port has conflicting ownership")
        ids.add(rid);ports[port]=mode
    return ports


def verified_release(line):
    """Accept only the complete original record or the exact four-field extension."""
    m=DIRECT_RELEASE.fullmatch(line)
    if not m:return None
    port,mode,outcome,quiescent,drained,exited,uncertain,blocked=m.groups()
    if (mode,outcome,quiescent) not in {("owned","owned-exited","True"),("borrowed","borrowed-untouched","False")}:
        return None
    if drained is not None:
        # A connected borrowed server is never proven quiescent by a local drain.
        # Ambiguous borrowed dispatch must retain its per-binding reuse quarantine.
        if drained!="True" or exited!=quiescent or (blocked=="True")!=(mode=="borrowed" and uncertain=="True"):
            return None
    return int(port),mode,outcome,uncertain,blocked


def direct_receipts(log,cycles,expected=None):
    """Match observed lifetime to the explicit starting inventory. Never expose a port or release a process."""
    counts=[]; opened=None;done=set(); released=[]
    with log.open(encoding="utf-8",errors="replace") as f:
        for line in f:
            line=line.strip()
            if line.startswith("FRONGLET_NEXT_CYCLE_BEGIN"):
                require(line==f"FRONGLET_NEXT_CYCLE_BEGIN {len(counts)+1}" and opened is None and len(counts)<cycles,"invalid or overlapping native cycle")
                opened={};done=set();released=[]
            elif line.startswith("FRONGLET_DIRECT_LLAMA_READY"):
                q=re.fullmatch(r"FRONGLET_DIRECT_LLAMA_READY port=(\d+) mode=(owned|borrowed) slots=(\d+|unknown) context=(\d+|unknown)",line)
                require(opened is not None and not done and q,"invalid direct readiness receipt or readiness after release")
                port=int(q[1]); mode=q[2]
                require(1024<=port<=65535 and port not in opened,"invalid or duplicate direct port")
                require(all(s=="unknown" or int(s)>0 for s in (q[3],q[4])),"invalid ready context/slots observation")
                if expected is not None:require(expected.get(port)==mode,"ready process differs from selected inventory")
                opened[port]=mode
            elif line.startswith("FRONGLET_DIRECT_LLAMA_RELEASE"):
                q=verified_release(line)
                require(opened is not None and q,"invalid or unverified direct release")
                port,mode,*disposition=q
                require(opened.get(port)==mode and port not in done,"unpaired or duplicate direct release")
                done.add(port);released.append(disposition)
            elif line.startswith("FRONGLET_NEXT_CYCLE_END"):
                require(opened and set(opened)==done and line==f"FRONGLET_NEXT_CYCLE_END {len(counts)+1}","missing direct inventory or release")
                if expected is not None:require(opened==expected,"entire selected process missing")
                count={"cycle":len(counts)+1,"ownedExited":sum(r[0]=="owned-exited" for r in released),"borrowedUntouched":sum(r[0]=="borrowed-untouched" for r in released)}
                extended=[r for r in released if r[1] is not None]
                if extended:
                    # Do not silently turn an original record's unknown tail into False.
                    count.update(extendedReleaseMarkers=len(extended),hadUncertainDispatch=sum(r[1]=="True" for r in extended),borrowedReuseBlocked=sum(r[2]=="True" for r in extended))
                counts.append(count)
                opened=None
    require(len(counts)==cycles and opened is None,"direct run incomplete")
    return counts

def failed_process_evidence(log,expected):
    """Diagnostic, not recovery. An unreported partial startup is unknown, never counted as released."""
    rows=[]; active=None; malformed=0
    with log.open(encoding="utf-8",errors="replace") as f:
        for line in f:
            s=line.strip()
            if s.startswith("FRONGLET_NEXT_CYCLE_BEGIN"):
                if active is not None:malformed+=1
                active=({},set());rows.append(active)
            elif s.startswith("FRONGLET_DIRECT_LLAMA_READY"):
                m=re.fullmatch(r"FRONGLET_DIRECT_LLAMA_READY port=(\d+) mode=(owned|borrowed) slots=(?:\d+|unknown) context=(?:\d+|unknown)",s)
                if not m or active is None or expected.get(int(m[1]))!=m[2] or int(m[1]) in active[0]:malformed+=1
                else:active[0][int(m[1])]=m[2]
            elif s.startswith("FRONGLET_DIRECT_LLAMA_RELEASE"):
                m=verified_release(s)
                if not m or active is None or active[0].get(m[0])!=m[1] or m[0] in active[1]:malformed+=1
                else:active[1].add(m[0])
            elif s.startswith("FRONGLET_NEXT_CYCLE_END"):
                if active is None:malformed+=1
                active=None
    return {"accepted":False,"cleanupProven":None,"invalidMarkers":malformed,
            "cycles":[{"selectedBindings":len(expected),"readinessObserved":len(ready),"unobservedExpected":len(set(expected)-set(ready)),
                       "verifiedOwnedExitMarkers":sum(ready[p]=="owned" for p in closed),"verifiedBorrowedUntouchedMarkers":sum(ready[p]=="borrowed" for p in closed),
                       "observedReadyWithoutVerifiedDisposition":len(set(ready)-closed)} for ready,closed in rows],
            "note":"Partial evidence only. No observation cannot establish an absent process, a stopped server or successful cleanup."}


def native_stability(session,raw,verified,*,allow_legacy=False):
    from stability import analyze,LIMITS
    result=analyze(raw,verified,allow_legacy=allow_legacy)
    if result is None:
        session.manifest["v004Stability"]={"status":"legacy-lifecycle-only","sustainedWindowThresholdsPassed":None,"preset":None}
        return
    full=verified["secondsPerCycle"]>=LIMITS["minimumWindowSeconds"]
    result["status"]=("passed" if result["sustainedWindowThresholdsPassed"] else "failed") if full else "short-diagnostic"
    session.manifest["v004Stability"]=result
    require(result["status"]!="failed","requested sustained window did not meet its measured thresholds; see stages.json")


def native_window(session,a,live):
    raw=session.private/"native.jsonl"; plan=session.private/"native-plan.json"
    cfg=dict(Mode="live" if live else "mock",Output=str(raw),Seconds=a.seconds,Warmup=a.warmup,Cycles=a.cycles,
             Ground=a.ground,Sun=a.sun,Seed=a.seed,BackgroundLoad=a.background,Headless=a.headless,Width=a.width,
             Height=a.height,ExpectPreview=a.preview,Backend=("direct" if a.direct_spec else "bionic") if live else "mock")
    if live:cfg.update(Setup=str(a.setup.resolve()),Snapshot=str(a.snapshot.resolve()))
    if a.direct_spec:cfg["DirectSpecHash"]=file_hash(a.direct_spec)
    cfg["SourceFingerprint"]=session.manifest["workingSource"]["effectiveSha256"]
    negative=a.lane=="native-cancel"
    if negative:cfg["CancelInMeasurement"]=True
    write(plan,cfg)
    flags=["--headless"] if a.headless else ["--rendering-method","forward_plus","--rendering-driver","vulkan","--resolution",f"{a.width}x{a.height}"]
    presentation_flags=["--hd2d-world-preview"] if a.preview else []
    if a.preview_next:presentation_flags.append("--hd2d-world-next")
    presentation={"requestedRoute":presentation_flags[-1][2:] if presentation_flags else "original-2d",
                  "presentationUserFlags":presentation_flags,"engineObservedPresentation":None,"engineObservedVariant":None}
    session.manifest["nativePresentation"]=presentation
    try:
        session.step("native",[a.godot,*flags,"--path",ROOT,"--",*(["--llama-cpp-spec="+str(a.direct_spec.resolve())] if a.direct_spec else ["--backend=bionic"] if live else []),*presentation_flags,"--next-endurance="+str(plan)],expected_exit=3 if negative else 0)
    except (InvalidRun,OSError):
        log=session.private/"native.log"
        if a.direct_spec and log.is_file():
            try:session.manifest["originalFailureProcessEvidence"]=failed_process_evidence(log,process_inventory(a.direct_spec))
            except (OSError,ValueError,TypeError):session.manifest["originalFailureProcessEvidence"]={"accepted":False,"cleanupProven":None}
        raise
    if negative:
        result=validate_negative(raw,cfg["SourceFingerprint"],require_provider_detach=True)
        session.manifest["negativeControl"]=result
        return result
    if a.direct_spec:session.manifest["directProcessReceipts"]=direct_receipts(session.private/"native.log",a.cycles,process_inventory(a.direct_spec))
    result=session.summarize("native",raw,True,dict(mode=cfg["Mode"],ground=a.ground,sun=a.sun,cycles=a.cycles,
                          seconds=a.seconds,warmup=a.warmup,rendered=not a.headless,expectPreview=a.preview,width=a.width,height=a.height,backend=cfg["Backend"],evidenceRevision=3,sourceFingerprint=cfg["SourceFingerprint"]))
    # Native evidence records actual HD2D engagement, not the actor presenter subtype.
    # Do not turn the explicit launch flag into a measured rig/mesh claim.
    presentation["engineObservedPresentation"]=result["cycles"][0]["actualPresentation"]
    if live:native_stability(session,raw,result)
    return result


def headless_window(session,a,live):
    raw=session.private/"moving.jsonl"
    mode="live" if live else "loopback"
    command=[a.dotnet,SOAK,mode,raw,a.ground,a.sun,a.seconds,a.warmup,a.cycles,a.seed]
    if live:command += [a.setup.resolve(),a.snapshot.resolve()]
    session.step("moving",command)
    return session.summarize("moving",raw,False,dict(mode=mode,ground=a.ground,sun=a.sun,seconds=a.seconds,warmup=a.warmup,cycles=a.cycles,seed=a.seed))


def capacity(session,a,preflight):
    raw=session.private/("preflight.json" if preflight else "capacity.json")
    mode,g,s,n=("quick",0,0,30) if preflight else ("soak",a.ground,a.sun,a.seconds//60)
    # Zero actors is ONLY readiness. Nonzero quick/extended would vary settings and are not used.
    session.step("readiness" if preflight else "selected-capacity",[a.dotnet,CORE,"--capacity-lab",a.setup.resolve(),mode,g,s,n,1,raw,"--llama-cpp-spec="+str(a.direct_spec.resolve()) if a.direct_spec else "--backend=bionic"])
    obj=json.loads(raw.read_text(encoding="utf-8-sig"))
    require(obj.get("preflight",{}).get("passed") is True and not obj.get("error") and not obj.get("canceled")
            and obj.get("cleanup","").startswith("Verified current-session owned release"),"capacity/preflight not verified")
    stages=obj["stages"]
    if preflight:require(not stages,"zero-actor preflight unexpectedly ran population stages")
    else:
        require(len(stages)==1 and stages[0]["completed"] is True and stages[0]["plannedGround"]==g and stages[0]["plannedSun"]==s
                and stages[0]["plannedSeconds"]==n*60 and not stages[0].get("error"),"selected-capacity result incomplete")
    return {"readiness":True,"selectedActors":g+s,"minutes":0 if preflight else n,"rawSha256":file_hash(raw),"pcPreset":None}


def parse(argv=None):
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("lane",choices=("smoke","native-mock","native-cancel","native-live","live","host-controls","audit-moving","audit-native"))
    p.add_argument("out",type=Path,help="new private run folder, must not exist")
    p.add_argument("--raw",type=Path,help="existing private JSONL to audit, only for audit-*")
    p.add_argument("--background",choices=("idle","shared","unknown"),required=True,help="observed conditions, not inferred")
    p.add_argument("--seconds",type=int,default=5);p.add_argument("--warmup",type=int,default=0)
    p.add_argument("--cycles",type=int,choices=(1,2,3,4,5),default=2);p.add_argument("--seed",type=int,default=4317)
    p.add_argument("--ground",type=int,default=1);p.add_argument("--sun",type=int,default=1)
    p.add_argument("--godot",help="trusted local Godot 4.7.2 .NET executable");p.add_argument("--dotnet",default="dotnet")
    p.add_argument("--powershell",default="pwsh");p.add_argument("--headless",action="store_true",help="native-mock only; no rendering")
    p.add_argument("--preview",action="store_true",help="require actual opt-in HD2D view; default HD2D presenter uses billboards")
    p.add_argument("--preview-next",action="store_true",help="with --preview, request the opt-in mesh presenter on a rendered launch; not a rig measurement")
    p.add_argument("--width",type=int,default=960);p.add_argument("--height",type=int,default=640)
    p.add_argument("--direct-spec",type=Path,help="native-live ONLY: explicitly selected trusted local llama.cpp sidecar; no Bionic fallback")
    p.add_argument("--setup",type=Path,help="trusted, disposable selected setup export");p.add_argument("--snapshot",type=Path,help="trusted matching private .sqlite copy")
    p.add_argument("--include-capacity-soak",action="store_true",help="live/native-live only; additional 30–120 min Benchmark run for the selected setup before moving/native")
    p.add_argument("--native-log",type=Path,help="private paired adapter log for a standalone direct-native re-audit")
    a=p.parse_args(argv)
    if a.cycles>3 and a.lane not in ("native-mock","native-live","audit-native"):p.error("Four/five cycles require the native runner")
    if a.lane=="native-cancel" and not(a.headless and a.cycles==1 and not a.preview):p.error("native-cancel requires --headless --cycles 1 and no preview")
    if a.native_log and (a.lane!="audit-native" or not a.native_log.is_file() or not a.direct_spec):p.error("paired direct re-audit requires --native-log plus --direct-spec")
    if not ((5<=a.seconds<=180 or 1800<=a.seconds<=7200) and 0<=a.warmup<=120 and min(a.ground,a.sun)>=1 and
            a.ground+a.sun<=40 and a.seed>=0 and 320<=a.width<=7680 and 240<=a.height<=4320):p.error("invalid window, mixed population, seed or dimensions")
    if a.lane in ("native-mock","native-cancel","native-live","live","host-controls") and not a.godot:p.error("--godot required")
    if a.lane in ("live","native-live"):
        if not (a.setup and a.snapshot and a.setup.is_file() and a.snapshot.is_file() and a.snapshot.suffix.lower()==".sqlite"):p.error("live requires frozen setup and world copy")
        if a.include_capacity_soak and (a.seconds<1800 or a.seconds%60 or a.seed!=4317):p.error("Benchmark CLI fixes seed 4317; choose exact whole minutes 30–120")
    elif a.setup or a.snapshot or a.include_capacity_soak:p.error("private inputs and capacity are live-only")
    if a.direct_spec and (a.lane not in ("native-live","audit-native") or not a.direct_spec.is_file()):p.error("--direct-spec requires native-live and an existing private local config")
    if a.include_capacity_soak and a.lane not in ("live","native-live"):p.error("Additional capacity workload requires a live lane")
    if a.preview_next and not a.preview:p.error("--preview-next requires --preview")
    if (a.headless and a.lane not in ("native-mock","native-cancel")) or (a.preview and (a.headless or a.lane not in ("native-mock","native-live","live"))):p.error("invalid rendering combination")
    if a.lane.startswith("audit-") != bool(a.raw):p.error("--raw is required only for audit-*")
    return a


def main():
    a=parse()
    if os.name!="nt":os.umask(0o077)
    s=Session(a.out,a.background)
    try:
        if a.lane.startswith("audit-"):
            result=s.summarize("audit",a.raw,a.lane=="audit-native",None)
            if result.get("backendRequest")=="direct":
                require(a.native_log and a.direct_spec,"direct re-audit needs its private log and exact spec, not JSONL alone")
                require(result["directSpecSha256"]==file_hash(a.direct_spec),"wrong direct spec")
                s.manifest["directProcessReceipts"]=direct_receipts(a.native_log,len(result["cycles"]),process_inventory(a.direct_spec))
            else:require(not a.native_log and not a.direct_spec,"unexpected direct proof inputs")
            if result["lane"]=="native" and result["mode"]=="live":native_stability(s,a.raw,result,allow_legacy=True)
        elif a.lane=="smoke":
            s.step("gameplay-self-test",[a.dotnet,SOAK,"self-test"])
            headless_window(s,a,False)
        elif a.lane in ("native-mock","native-cancel","native-live"):
            before=[file_hash(p) for p in (a.setup,a.snapshot,a.direct_spec) if p]
            if a.lane=="native-live" and a.include_capacity_soak:
                s.manifest["readiness"]=capacity(s,a,True)
                s.manifest["capacity"]=capacity(s,a,False)
            native_window(s,a,a.lane=="native-live")
            require(before==[file_hash(p) for p in (a.setup,a.snapshot,a.direct_spec) if p],"source inputs changed")
            if before:s.manifest["privateInputSha256"]=dict(zip(("setupExport","worldDb","directAdapter"),before))
        elif a.lane=="host-controls":
            s.step("owned-partial-and-borrowed-tests",[a.dotnet,BACK,"self-test"])
            s.step("save-reload-and-exit",[a.powershell,"-NoProfile","-File",ROOT/"tools/Test-Fronglet.ps1","-GodotPath",a.godot])
            # This established Windows six-arm script audits native PNGs. Refuses an occupied proof folder.
            s.step("six-arm-rendered-mock",[a.powershell,"-NoProfile","-File",ROOT/"tools/hd2d-world-proof/Run-Proof.ps1","-GodotPath",a.godot])
        else:
            before=(file_hash(a.setup),file_hash(a.snapshot))
            s.manifest["privateInputSha256"]={"setupExport":before[0],"worldDb":before[1]}
            s.manifest["readiness"]=capacity(s,a,True)
            if a.include_capacity_soak:s.manifest["capacity"]=capacity(s,a,False)
            h=headless_window(s,a,True)
            n=native_window(s,a,True)
            require((h["setupFingerprint"],h["inputFingerprint"])==(n["setupFingerprint"],n["inputFingerprint"]), "native and headless differ in the effective setup or initial state")
            require(before==(file_hash(a.setup),file_hash(a.snapshot)),"source inputs changed")
        final_source=effective(ROOT)
        require(final_source==s.manifest["workingSource"],"runtime source bytes or revision changed during execution")
        s.manifest["complete"]=True
    finally:
        write(s.out/"stages.json",s.manifest)
    if s.manifest.get("v004Stability",{}).get("status") in ("short-diagnostic","legacy-lifecycle-only"):
        print("FRONGLET_NEXT_LIFECYCLE_OK; diagnostic only, not sustained acceptance. Share summaries only, never private/.")
    else:print("FRONGLET_NEXT_ACCEPTANCE_OK; share summaries only, never private/.")

if __name__=="__main__":
    try: main()
    except (InvalidRun,KeyError,OSError,ValueError) as e:
        print("STOP: "+str(e),file=sys.stderr)
        sys.exit(1)
