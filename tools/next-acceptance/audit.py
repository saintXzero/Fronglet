"""Private raw JSONL in, aggregate-only observations out. A passed gate is not a PC preset."""
from collections import defaultdict
import hashlib
import json
import math
import re


class InvalidRun(ValueError):
    pass


def require(condition, reason):
    if not condition:
        raise InvalidRun(reason)


def number(value):
    return type(value) in (float, int) and math.isfinite(value)


def opaque(value):
    require(type(value) is str and re.fullmatch(r"[a-fA-F0-9]{64}", value), "missing opaque fingerprint")
    return value.lower()


def strict_object(items):
    result={}
    for k,v in items:
        require(k not in result,"duplicate JSON key")
        result[k]=v
    return result

def decoded(line):
    return json.loads(line,object_pairs_hook=strict_object,parse_constant=lambda _:(_ for _ in ()).throw(InvalidRun("nonfinite JSON value")))

def nonnegative(v):return type(v) is int and v>=0

def bounded_profiles(values):
    require(isinstance(values,list) and len(values)==2,"exactly two distinct profile observations required")
    result={opaque(v) for v in values}
    require(len(result)==2,"duplicate selected profile")
    return result

def request_rows(values,profiles):
    require(isinstance(values,list) and len(values)==2,"incomplete request boundaries")
    seen={}
    for value in values:
        key=opaque(value.get("profile"))
        counts=tuple(value.get(k) for k in ("started","finished","retryStarted","hardFailures"))
        require(key in profiles and key not in seen and all(nonnegative(n) for n in counts),"unknown, duplicate or invalid profile counter")
        require(counts[0]>=counts[1] and counts[0]>=counts[2] and counts[3]==0,"hard context/KV failure or impossible request accounting")
        seen[key]=counts
    return seen

def boundaries(begin,end,retired,profiles):
    b,e,r=[request_rows(x,profiles) for x in (begin,end,retired)]
    out=[]
    for pid in sorted(profiles):
        x,y,z=b[pid],e[pid],r[pid]
        require(all(a<=b<=c for a,b,c in zip(x,y,z)),"cumulative request counters reversed")
        require(z[0]==z[1],"incomplete HTTP drain")
        starts=y[0]-x[0];finished=y[1]-x[1];retries=y[2]-x[2]
        require(starts>0 and finished>0 and retries<=starts,"no actual mixed-profile dispatch or completion")
        out.append({"profile":pid,"inFlightAtStart":x[0]-x[1],"started":starts,"finished":finished,"retryStarted":retries,
                    "inFlightAtEnd":y[0]-y[1],"startedDuringDrain":z[0]-y[0],"finishedDuringDrain":z[1]-y[1],"inFlightAfterDrain":z[0]-z[1]})
    return out

def validate_negative(path,source,*,require_provider_detach=False):
    allowed=("header","window","sample","failure","negative_cleanup","footer")
    kinds=[];data={}
    with path.open(encoding="utf-8-sig") as src:
        for i,line in enumerate(src,1):
            require(i<=256 and len(line)<100000,"unexpected negative run size")
            rec=decoded(line);k=rec.get("kind")
            require(rec.get("version")==1 and rec.get("seq")==i and k in allowed,"invalid negative receipt")
            if k!="sample":require(k not in data,"duplicate negative receipt")
            data[k]=rec.get("data",{});kinds.append(k)
    require([k for k in kinds if k!="sample"]==["header","window","failure","negative_cleanup","footer"],"negative lifecycle out of order")
    require(all(k=="sample" for k in kinds[2:-3]),"sample outside negative window")
    h=data["header"];f=data["footer"];fail=data["failure"];ret=data["negative_cleanup"]
    rev=h.get("evidenceRevision")
    require(type(rev) is int and rev in (2,3) and (not require_provider_detach or rev==3),"missing required cancellation evidence revision")
    require(h.get("sourceFingerprint")==source and h.get("backend")=="mock" and h.get("mode")=="mock" and h.get("synthetic") is True and h.get("rendered") is False,"wrong negative fixture")
    cleanup_keys={"expected","observed","scope","borrowedTermination"}
    if rev==3:cleanup_keys.add("hubProviderDetached")
    require(fail.get("error")=="OperationCanceledException" and fail.get("worldMayNeedCleanup") is True and fail.get("complete") is False,
            "original mock cancellation not observed")
    if rev==3:require(ret.get("hubProviderDetached") is True,"retired provider still held or not observed after cancellation")
    require(set(ret)==cleanup_keys and ret.get("expected")=="cancel-in-measurement" and ret.get("observed") is True
            and ret.get("scope")=="mock-client-hub" and ret.get("borrowedTermination") is False,"final mock cleanup not observed")
    require(f.get("canceled") is True and f.get("complete") is False and f.get("success") is False,"negative control incorrectly marked normal success")
    return {"kind":"expected-cancel","originalRunSucceeded":False,"cleanupObserved":True,"hubProviderDetached":True if rev==3 else None,"liveModelsLoaded":False}

def group_rows(path, native):
    groups = defaultdict(list)
    seqkey = "seq" if native else "sequence"
    verkey = "version" if native else "schemaVersion"
    with path.open(encoding="utf-8-sig") as src:
        last = None
        for line_no, line in enumerate(src, 1):
            require(len(line) <= 16_000_000, "oversize record")
            row = decoded(line)
            require(row.get(verkey) == 1 and row.get(seqkey) == line_no, "sequence or schema mismatch")
            kind, data = row.get("kind"), row.get("data")
            require(isinstance(kind, str) and isinstance(data, dict), "invalid envelope")
            require(last != "footer" and (line_no != 1 or kind == "header"), "bad envelope order")
            last = kind
            if native:
                require(kind in ("header","window","sample","measured","retired","footer","failure","negative_cleanup"),"unexpected native row")
                groups["order"].append((kind,data.get("cycle")))
            # Only retain the bounded rows used by the summary, never historical prompts/actor records.
            if kind in {"header", "input", "preflight", "cleanup", "cycle_summary", "window_end",
                        "window", "measured", "retired", "footer", "failure", "gpu", "sample"}:
                if kind == "gpu":
                    groups[kind].append({k: data.get("sample", {}).get(k) for k in ("index","usedMemoryMiB")})
                elif kind=="input":
                    groups[kind].append({k:data.get(k) for k in ("fingerprint","snapshotSha256")})
                elif kind=="preflight":
                    groups[kind].append({k:data.get(k) for k in ("cycle","passed")})
                elif kind=="cleanup":
                    groups[kind].append({k:data.get(k) for k in ("cycle","pending","managedInventoryParity","externalOwnershipUnverified","failure")})
                elif kind == "sample":
                    sched = data if native else data["scheduler"]
                    m = data if native else data.get("memory", {})
                    groups["observations"].append((data["cycle"], sched.get("activePermits"), sched.get("peakPermits"),
                        sched.get("permitLimit"), m.get("managedHeapBytes" if native else "managedBytes"),
                        m.get("graphicsBytes" if native else "privateBytes"), m.get("gen2Collections" if native else "gen2"),
                        data.get("socialPlanCacheEntries") if native else data.get("provider",{}).get("socialPlanCacheEntries") if isinstance(data.get("provider"),dict) else None,
                        data.get("graphicsObserved"),data.get("processPrivateBytes"),data.get("externalModelAllocationBytes")))
                else:
                    groups[kind].append(data)
        require(last == "footer", "partial run; missing terminal footer")
    return groups


def one(rows, reason):
    require(len(rows) == 1, reason)
    return rows[0]


def index_by_cycle(rows, expected):
    require(len(rows) == expected and [r.get("cycle") for r in rows] == list(range(1, expected+1)), "incomplete, duplicate or reordered cycle receipts")
    return {r["cycle"]: r for r in rows}


def trend(series):
    known = [v for v in series if number(v)]
    return dict(observed=len(known), missing=len(series)-len(known), first=known[0] if known else None,
                last=known[-1] if known else None, maximum=max(known) if known else None)


def clean_metrics(metrics):
    out = []
    for r in metrics:
        # RegistryIds are user-controlled. Only known default roles may appear in clear text.
        role = r["profile"]
        role = role if role in ("ground-default","sun-default") else "profile-"+hashlib.sha256(role.encode()).hexdigest()[:16]
        dest = {"profile":role}
        for k in ("httpAttempts","retryHttpAttempts","preDispatchFailures","decisionsReceived","accepted","cancelled","drainedAfterWindow"):
            require(r.get(k) is None or nonnegative(r[k]),"negative or non-integral request count")
            dest[k] = r.get(k) if type(r.get(k)) is int else None
        for k in ("queue","modelWait","permitWait","http","logical","reaction"):
            src = r.get(k) or {}
            dest[k] = {p:src.get(p) if number(src.get(p)) else None for p in ("samples","p50","p95","p99")}
        for k in ("input","cached","output","reasoning","visible"):
            src = r.get(k) or {}
            for p in ("knownTokens","coveredAttempts","dispatchedAttempts"):
                require(type(src.get(p)) is int and src[p]>=0, "missing or invalid attempt coverage")
            covered, dispatched = src["coveredAttempts"], src["dispatchedAttempts"]
            require(covered<=dispatched and (covered>0 or src["knownTokens"]==0), "coverage exceeds requests or missing tokens treated as observed")
            dest[k] = {p:src[p] for p in ("knownTokens","coveredAttempts","dispatchedAttempts")}
            dest[k]["total"] = src["knownTokens"] if covered==dispatched and dispatched>0 else None
        dest["activeGenerationMs"] = None
        out.append(dest)
    return out


def audit(path, *, native=False, expected=None, background="unknown"):
    require(background in ("idle","shared","unknown"), "unrecognized background")
    g = group_rows(path,native)
    h, f = one(g["header"],"header mismatch"), one(g["footer"],"footer mismatch")
    mode = h.get("mode")
    require(mode in (("live","mock") if native else ("live","mock","loopback")) and h["synthetic"] is (mode!="live"), "mode or attribution mismatch")
    require(not g["failure"] and f.get("complete") is True and f.get("success") is True and not f.get("canceled"), "failed or canceled")
    if expected:
        for k,v in expected.items():
            require(h.get(k) == v, "requested and measured workload differ: "+k)
    cycles, secs = h["cycles"], h["seconds"]
    require(type(cycles) is int and 1<=cycles<=(5 if native else 3) and type(secs) is int and (5<=secs<=180 or 1800<=secs<=7200),"out of protocol")
    require(f.get("cycles" if native else "completedCycles")==cycles,"footer cycle count mismatch")
    inp = h if native else one(g["input"],"missing starting world")
    sf=opaque(inp["setupFingerprint" if native else "fingerprint"]); wf=opaque(inp["inputFingerprint" if native else "snapshotSha256"])
    require(not native or h.get("backgroundLoad")==background,"declared background mismatch")
    rendered = h.get("rendered") is True if native else False
    require(not (native and mode=="live" and not rendered), "live combined gate requires actual frames")
    rev=h.get("evidenceRevision")
    v2=native and rev in (2,3)  # v3 extends v2 source, workload and request-boundary checks.
    if native:
        require(rev is None or (type(rev) is int and rev in (1,2,3)),"unsupported native evidence revision")
        # Legacy summaries without working-source/binary identity or request boundaries cannot be re-certified as live.
        require(mode!="live" or v2,"historical native receipt lacks independent source, profiles, and drain evidence")
        require(isinstance(h.get("expectPreview"),bool),"unknown requested presentation")
        expected_order=[("header",None)]
        for c in range(1,cycles+1):
            expected_order+=[("window",c)]+[("sample",c)]*sum(1 for k,ci in g["order"] if (k,ci)==("sample",c))+[("measured",c),("retired",c)]
        expected_order.append(("footer",None))
        require(g["order"]==expected_order,"native stages not chronologically nested")
        if v2:
            source=opaque(h.get("sourceFingerprint")); executable=opaque(h.get("assemblySha256"));core_binary=opaque(h.get("coreAssemblySha256"));profiles=bounded_profiles(h.get("selectedProfiles"))
        backend=h.get("backend")
        require(backend in (("bionic","direct") if mode=="live" else ("mock",)), "unverified backend selection")
        if backend=="direct":opaque(h.get("directSpecSha256"))
        if rendered:require(h.get("renderer")=="forward_plus","unexpected actual renderer")
        windows=index_by_cycle(g["window"],cycles); measurements=index_by_cycle(g["measured"],cycles); retired=index_by_cycle(g["retired"],cycles)
    else:
        windows=index_by_cycle([r for r in g["window_end"] if r.get("phase")=="measurement"],cycles)
        measurements=index_by_cycle(g["cycle_summary"],cycles)
        if mode=="live":
            retired=index_by_cycle(g["cleanup"],cycles)
            require(all(r.get("passed") is True for r in index_by_cycle(g["preflight"],cycles).values()),"live preflight failed")
    out=[]
    for c in range(1,cycles+1):
        m,w=measurements[c],windows[c]
        obs=[a for a in g["observations"] if a[0]==c]
        require(obs and all(all(type(x) is int for x in a[1:4]) and 0<=a[1]<=a[2]<=a[3] for a in obs),"missing or inconsistent weighted permits")
        sim=m.get("simulatedSeconds") if native else w.get("simulatedSeconds")
        elapsed=m.get("seconds") if native else w.get("wallSeconds")
        require(number(elapsed) and elapsed>=secs and number(sim) and sim>0,"not a full moving-world window")
        row={"cycle":c,"wallSeconds":elapsed,"simulatedSeconds":sim,"weightedPeak":max(a[2] for a in obs),
             "managedHeapBytes":trend([a[4] for a in obs]), ("engineGraphicsBytes" if native else "processPrivateBytes"):trend([a[5] for a in obs]),
             "gen2Collections":trend([a[6] for a in obs]),"socialPlanCacheEntries":trend([a[7] for a in obs])}
        if v2:
            view="hd2d" if h["expectPreview"] else "original-2d"
            require(w.get("observedBackend")==backend and w.get("actualPresentation")==view and m.get("actualPresentation")==view,"fallback, unknown backend or changed actual presentation")
            require(not (view=="hd2d" and not rendered),"HD2D cannot be certified without an actual framebuffer")
            require(all(type(a[8]) is bool and (nonnegative(a[5]) if a[8] else a[5] is None) and (a[9] is None or nonnegative(a[9])) and a[10] is None for a in obs),"unknown graphics/process scope misreported as a measured value")
            require(m.get("validGraphicsSamples")==sum(1 for a in obs if a[8]),"graphics sample coverage mismatch")
            row["actualPresentation"]=view;row["actualBackend"]=backend;row["processPrivateBytes"]=trend([a[9] for a in obs]);row["externalModelAllocationBytes"]=trend([a[10] for a in obs])
            if mode=="live":
                observed=m.get("observedProfileDigests")
                require(isinstance(observed,list) and len(observed)<=2 and len({opaque(v) for v in observed})==len(observed) and set(observed)<=profiles and len(observed)==m.get("profilesObservedInFlight"),"invalid instantaneous profile sample")
                row["httpByProfile"]=boundaries(w.get("requestBoundary"),m.get("requestBoundary"),retired[c].get("requestBoundary"),profiles)
                require(sum(p["started"] for p in row["httpByProfile"])==m.get("measuredHttpAttempts"),"total HTTP attempts differ from exact boundaries")
            else:
                require(all(ev.get("requestBoundary") is None for ev in (w,m,retired[c])),"mock lane fabricated real request counters")
        if native:
            require(all(retired[c].get(k) is True for k in ("worldReturnedToHub","schedulerGone","clientLockReleased","saveReload")), "unverified save/reload or cleanup")
            if rev==3:require(retired[c].get("hubProviderDetached") is True,"retired provider still held or not observed at hub")
            row["hubProviderDetached"]=True if rev==3 else None
            require(m.get("rendered") is rendered and m.get("frames",0)>0 and w.get("preview") is h.get("expectPreview"),"missing frame/mode")
            if mode=="live":
                require(m.get("measuredHttpAttempts",0)>0 and m.get("measuredCompleted",0)>0,"no verified mixed inference window")
            if rendered:
                require((w.get("imageW"),w.get("imageH"))==(h.get("width"),h.get("height")),"capture dimension mismatch")
            row.update(outputPixels=[w.get("imageW"),w.get("imageH")],canvasSize=[w.get("canvasWidth"),w.get("canvasHeight")],
                       internalPixels=[w.get("internalWidth"),w.get("internalHeight")],frameCount=m["frames"],
                       engineLoopMilliseconds={p:m.get(p) for p in ("p50LoopMs","p95LoopMs","p99LoopMs")},
                       deliveredLowerBound=m.get("deliveredLowerBound"),measuredHttpAttempts=m.get("measuredHttpAttempts"),
                       measuredCompleted=m.get("measuredCompleted"),profilesObservedInFlight=m.get("profilesObservedInFlight"),externalServerStillWorking=None)
        else:
            require(m["measurementCompleted"] is True and m["accounting"] is True and m["roundTripSelectedFields"] is True and not m["hardFailure"]
                    and m["queued"]==m["taken"],"unverified drain/checkpoint")
            for key in ("queued","taken","steps","observedDeliveredLowerBound","observedPairDeliveredLowerBound","observedGroupDeliveredLowerBound","checkpointMs","maxTickMs"):
                row[key]=m[key] if number(m.get(key)) else None
            for phase in m["metricsAtCompletionPhase"].values():
                for metric in phase:
                    for tags in ("attemptOutcomes","decisionOutcomes"):
                        for k,v in (metric.get(tags) or {}).items():
                            require(not (k.removeprefix("after-window:") in ("ContextExceeded","ContextBudget","KvCapacity","ContextMismatch") and v!=0),"hard capacity failure present in attempt/decision evidence")
            row["byCompletionPhase"]={ph:clean_metrics(m["metricsAtCompletionPhase"][ph]) for ph in ("warmup","measurement","drain")}
            if mode=="live":
                clean=retired[c]
                require(clean.get("pending") is False and not clean.get("failure") and clean.get("managedInventoryParity") is not False,"unresolved cleanup")
                require(clean.get("managedInventoryParity") is True or clean.get("externalOwnershipUnverified") is True,"unknown cleanup scope")
                row["managedInventoryParity"]=clean.get("managedInventoryParity")
                row["externalOwnershipUnverified"]=clean.get("externalOwnershipUnverified")
        out.append(row)
    return {"schema":1,"lane":"native" if native else "moving-headless","mode":mode,"synthetic":mode!="live","rendered":rendered,"secondsPerCycle":secs,"nativeEvidenceRevision":rev if native else None,
            "ground":h["ground"],"sun":h["sun"],"warmup":h["warmup"],"cycles":out,"backgroundLoad":background,
            "setupFingerprint":sf,"inputFingerprint":wf,"observedRenderer":h.get("renderer") if native else None,
            "effectiveSourceSha256":source if v2 else None,"runtimeAssemblySha256":executable if v2 else None,"coreAssemblySha256":core_binary if v2 else None,
            "backendRequest":h.get("backend") if native else "selected-Bionic" if mode=="live" else mode,"directSpecSha256":h.get("directSpecSha256") if native else None,"observedDeviceWideGpuMemoryMiB":trend([a.get("usedMemoryMiB") for a in g["gpu"]]),
            "deviceMemoryAttribution":None,"activeGenerationMs":None,"recommendedPcPreset":None,"leakFree":None,
            "evidenceClass":("headless-lifecycle" if native and not rendered else "rendered-mock" if native and mode=="mock"
                             else "synthetic-transport" if mode!="live" else "short-live" if secs<1800 else "exact-workload-live-observation")}
