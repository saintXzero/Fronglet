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

from audit import audit, require, InvalidRun

ROOT=Path(__file__).resolve().parents[2]
SOAK=Path("tools/gameplay-soak/bin/Release/net11.0/Fronglet.Tests.dll")
CORE=Path("tests/bin/Release/net11.0/Fronglet.Tests.dll")
BACK=Path("tools/llama-backend/bin/Release/net11.0/BackendChecks.dll")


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
        try:
            revision=subprocess.run(["git","rev-parse","HEAD"],cwd=ROOT,capture_output=True,check=True,text=True).stdout.strip()
        except (OSError,subprocess.CalledProcessError): revision=None
        self.manifest={"schema":1,"gitHead":revision,"backgroundLoad":background,"stages":[],"complete":False,
                       "pcPreset":None,"includePrivateDirectoryInReturn":False}
        self.background=background

    def step(self,name,command):
        start=time.monotonic()
        entry={"stage":name,"utc":datetime.datetime.now(datetime.timezone.utc).isoformat(),"exit":None}
        self.manifest["stages"].append(entry)
        with (self.private/(name+".log")).open("xb") as log:
            try:
                result=subprocess.run([str(x) for x in command],cwd=ROOT,stdout=log,stderr=subprocess.STDOUT,check=False)
                entry["exit"]=result.returncode
            finally:
                entry["wallSeconds"]=round(time.monotonic()-start,3)
        require(entry["exit"]==0,"stage failed: "+name+"; preserve private logs and review cleanup before retry")

    def summarize(self,name,path,native,expected):
        result=audit(path,native=native,expected=expected,background=self.background)
        result["rawSha256"]=file_hash(path)
        write(self.out/(name+".summary.json"),result)
        return result


def direct_receipts(log,cycles):
    """Match the integrated adapter's own READY and RELEASE receipts in every native world lifetime. No ports in returned evidence."""
    counts=[]; opened=None;done=set(); released=[]
    with log.open(encoding="utf-8",errors="replace") as f:
        for line in f:
            line=line.strip()
            if line.startswith("FRONGLET_NEXT_CYCLE_BEGIN "):
                require(opened is None and int(line.split()[-1])==len(counts)+1,"overlapping native cycle")
                opened=set();done=set();released=[]
            elif line.startswith("FRONGLET_DIRECT_LLAMA_READY "):
                q=re.search(r"port=(\d+) mode=(owned|borrowed) ",line)
                require(opened is not None and q and q.groups() not in opened,"invalid or duplicate direct readiness")
                opened.add(q.groups())
            elif line.startswith("FRONGLET_DIRECT_LLAMA_RELEASE "):
                q=re.fullmatch(r"FRONGLET_DIRECT_LLAMA_RELEASE port=(\d+) mode=(owned|borrowed) outcome=(\S+) remote_quiescence_proven=(True|False)",line)
                require(opened is not None and q and q.groups()[:2] in opened and q.groups()[:2] not in done,"unpaired direct release")
                _,mode,outcome,quiescent=q.groups()
                require((mode,outcome,quiescent) in {("owned","owned-exited","True"),("borrowed","borrowed-untouched","False")},"unverified owned/borrowed outcome")
                done.add(q.groups()[:2]);released.append(outcome)
            elif line.startswith("FRONGLET_NEXT_CYCLE_END "):
                require(opened and opened==done and int(line.split()[-1])==len(counts)+1,"missing direct inventory or release")
                counts.append({"cycle":len(counts)+1,"ownedExited":released.count("owned-exited"),"borrowedUntouched":released.count("borrowed-untouched")})
                opened=None
    require(len(counts)==cycles and opened is None,"direct run incomplete")
    return counts


def native_window(session,a,live):
    raw=session.private/"native.jsonl"; plan=session.private/"native-plan.json"
    cfg=dict(Mode="live" if live else "mock",Output=str(raw),Seconds=a.seconds,Warmup=a.warmup,Cycles=a.cycles,
             Ground=a.ground,Sun=a.sun,Seed=a.seed,BackgroundLoad=a.background,Headless=a.headless,Width=a.width,
             Height=a.height,ExpectPreview=a.preview,Backend=("direct" if a.direct_spec else "bionic") if live else "mock")
    if live:cfg.update(Setup=str(a.setup.resolve()),Snapshot=str(a.snapshot.resolve()))
    if a.direct_spec:cfg["DirectSpecHash"]=file_hash(a.direct_spec)
    write(plan,cfg)
    flags=["--headless"] if a.headless else ["--rendering-method","forward_plus","--rendering-driver","vulkan","--resolution",f"{a.width}x{a.height}"]
    session.step("native",[a.godot,*flags,"--path",ROOT,"--",*(["--llama-cpp-spec="+str(a.direct_spec.resolve())] if a.direct_spec else []),*(["--hd2d-world-preview"] if a.preview else []),"--next-endurance="+str(plan)])
    if a.direct_spec:session.manifest["directProcessReceipts"]=direct_receipts(session.private/"native.log",a.cycles)
    return session.summarize("native",raw,True,dict(mode=cfg["Mode"],ground=a.ground,sun=a.sun,cycles=a.cycles,
                          seconds=a.seconds,warmup=a.warmup,rendered=not a.headless,expectPreview=a.preview,width=a.width,height=a.height,backend=cfg["Backend"]))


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
    session.step("readiness" if preflight else "selected-capacity",[a.dotnet,CORE,"--capacity-lab",a.setup.resolve(),mode,g,s,n,1,raw])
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
    p.add_argument("lane",choices=("smoke","native-mock","native-live","live","host-controls","audit-moving","audit-native"))
    p.add_argument("out",type=Path,help="new private run folder, must not exist")
    p.add_argument("--raw",type=Path,help="existing private JSONL to audit, only for audit-*")
    p.add_argument("--background",choices=("idle","shared","unknown"),required=True,help="observed conditions, not inferred")
    p.add_argument("--seconds",type=int,default=5);p.add_argument("--warmup",type=int,default=0)
    p.add_argument("--cycles",type=int,choices=(1,2,3),default=2);p.add_argument("--seed",type=int,default=4317)
    p.add_argument("--ground",type=int,default=1);p.add_argument("--sun",type=int,default=1)
    p.add_argument("--godot",help="trusted local Godot 4.7.2 .NET executable");p.add_argument("--dotnet",default="dotnet")
    p.add_argument("--powershell",default="pwsh");p.add_argument("--headless",action="store_true",help="native-mock only; no rendering")
    p.add_argument("--preview",action="store_true",help="require actual opt-in HD2D view; fail if it falls back")
    p.add_argument("--width",type=int,default=960);p.add_argument("--height",type=int,default=640)
    p.add_argument("--direct-spec",type=Path,help="native-live ONLY: explicitly selected trusted local llama.cpp sidecar; no Bionic fallback")
    p.add_argument("--setup",type=Path,help="trusted, disposable selected setup export");p.add_argument("--snapshot",type=Path,help="trusted matching private .sqlite copy")
    p.add_argument("--include-capacity-soak",action="store_true",help="live only; additional 30–120 min selected setup lab before moving/native")
    a=p.parse_args(argv)
    if not ((5<=a.seconds<=180 or 1800<=a.seconds<=7200) and 0<=a.warmup<=120 and min(a.ground,a.sun)>=1 and
            a.ground+a.sun<=40 and a.seed>=0 and 320<=a.width<=7680 and 240<=a.height<=4320):p.error("invalid window, mixed population, seed or dimensions")
    if a.lane in ("native-mock","native-live","live","host-controls") and not a.godot:p.error("--godot required")
    if a.lane in ("live","native-live"):
        if not (a.setup and a.snapshot and a.setup.is_file() and a.snapshot.is_file() and a.snapshot.suffix.lower()==".sqlite"):p.error("live requires frozen setup and world copy")
        if a.include_capacity_soak and (a.seconds<1800 or a.seconds%60 or a.seed!=4317):p.error("capacity lab CLI fixes seed 4317; choose exact whole minutes 30–120")
    elif a.setup or a.snapshot or a.include_capacity_soak:p.error("private inputs and capacity are live-only")
    if a.direct_spec and (a.lane!="native-live" or not a.direct_spec.is_file()):p.error("--direct-spec requires native-live and an existing private local config")
    if a.include_capacity_soak and a.lane!="live":p.error("capacity lab is available only in the Bionic live suite")
    if (a.headless and a.lane!="native-mock") or (a.preview and (a.headless or a.lane not in ("native-mock","native-live","live"))):p.error("invalid rendering combination")
    if a.lane.startswith("audit-") != bool(a.raw):p.error("--raw is required only for audit-*")
    return a


def main():
    a=parse()
    if os.name!="nt":os.umask(0o077)
    s=Session(a.out,a.background)
    try:
        if a.lane.startswith("audit-"):
            s.summarize("audit",a.raw,a.lane=="audit-native",None)
        elif a.lane=="smoke":
            s.step("gameplay-self-test",[a.dotnet,SOAK,"self-test"])
            headless_window(s,a,False)
        elif a.lane in ("native-mock","native-live"):
            before=[file_hash(p) for p in (a.setup,a.snapshot,a.direct_spec) if p]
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
        s.manifest["complete"]=True
    finally:
        write(s.out/"stages.json",s.manifest)
    print("FRONGLET_NEXT_ACCEPTANCE_OK; share summaries only, never private/.")

if __name__=="__main__":
    try: main()
    except (InvalidRun,KeyError,OSError,ValueError) as e:
        print("STOP: "+str(e),file=sys.stderr)
        sys.exit(1)
