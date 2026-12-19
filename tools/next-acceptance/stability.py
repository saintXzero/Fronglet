"""Post-warmup v0.04 release-candidate accounting. Called *after* the native lifecycle audit.
No transcripts, paths, role names, host inventories, electricity tariffs or inferred GPU costs.
"""
from collections import defaultdict
import math
from audit import decoded, InvalidRun, require, nonnegative, opaque, number

LIMITS={"minimumWindowSeconds":1800,"minimumComparableSamples":12,"minimumCoverage":.90,
        "maxPrivateGrowthMiBPerMin":16,"maxPendingGrowthPerMin":.25,"maxApplicationErrorRate":.05,
        "maxLoopP95Ms":50,"minFreeRamMiB":1024,"minimumWarmupSeconds":30}
APP_COUNTS=("received","accepted","acceptedSpeech","rejected","cancelled","queuedReads","providerReads")
APP_LATENCY=(("queuedReads","admissionMeanMs"),("providerReads","activeProviderMeanMs"))
TOKEN_KEYS=("input","output","reasoning")


def native_count(n):
    return nonnegative(n) and n<=2**63-1


def slope(rows, key, divisor=1):
    """OLS using actual timestamps and units. Do not fit only the first/last sample."""
    pairs=[(r["elapsed"]/60,r[key]/divisor) for r in rows if number(r.get(key))]
    if len(pairs)<2 or len(pairs)/len(rows)<LIMITS["minimumCoverage"]: return None
    mx=sum(p[0] for p in pairs)/len(pairs);my=sum(p[1] for p in pairs)/len(pairs)
    dx=sum((x-mx)**2 for x,_ in pairs)
    return sum((x-mx)*(y-my) for x,y in pairs)/dx if dx else None


def analyze(raw, verified, *, allow_legacy=False):
    require(verified["lane"]=="native" and verified["mode"]=="live" and verified["rendered"],"v0.04 requires real rendered native evidence")
    rows=defaultdict(list);measures={};header=None
    with raw.open(encoding="utf-8-sig") as src:
        for i,line in enumerate(src):
            require(i<20000 and len(line)<100000,"stability evidence exceeded bounds")
            rec=decoded(line);k=rec["kind"];d=rec["data"]
            if k=="header":header=d
            if k=="sample":rows[d["cycle"]].append(d)
            if k=="measured":measures[d["cycle"]]=d
    require(header is not None,"missing header")
    revision=header.get("v004WindowAccounting")
    require(revision is None or type(revision) is int and revision==1,"unsupported window accounting schema")
    if allow_legacy and revision is None and not any({"applicationDecisions","nativeGenerationPosts","measuredInconsistentReasoningUsages"}&m.keys() for m in measures.values()):
        return None  # Older lifecycle protocol never established the v0.04 thresholds.
    profiles={opaque(p) for p in header["selectedProfiles"]};out=[]
    for base in verified["cycles"]:
        ci=base["cycle"];samples=rows[ci];m=measures[ci];seconds=m["seconds"]
        require(number(seconds) and seconds>0 and samples and all(number(s.get("elapsed")) and 0<=s["elapsed"]<=seconds for s in samples)
                and all(a["elapsed"]<b["elapsed"] for a,b in zip(samples,samples[1:])),"sampler clock outside or reversed in the measured window")
        for s in samples:
            require(nonnegative(s["pending"]) and all(s.get(k) is None or nonnegative(s[k]) for k in ("availablePhysicalMiB","processPrivateBytes")),"invalid resource evidence")
        require(isinstance(m.get("applicationDecisions"),list) and len(m["applicationDecisions"])==2,"two application outcomes required")
        app=[]
        for r in m["applicationDecisions"]:
            require(isinstance(r,dict) and all(native_count(r.get(k)) for k in APP_COUNTS),"invalid application counts")
            require(r["accepted"]+r["rejected"]==r["received"] and r["acceptedSpeech"]<=r["accepted"] and r["cancelled"]<=r["rejected"],"application ledger does not reconcile")
            public={"profile":opaque(r.get("profile")),**{k:r[k] for k in APP_COUNTS}}
            for n,k in APP_LATENCY:
                value=r.get(k)
                require(k in r and r[n]<=r["received"] and ((value is None and r[n]==0) or (r[n]>0 and number(value) and value>=0)),"invalid latency coverage")
                public[k]=value
            app.append(public)  # Deliberate allowlist. Untyped input fields stay private.
        require({r["profile"] for r in app}==profiles and len(profiles)==2,"wrong measured profiles")
        accepted=sum(r["accepted"] for r in app);received=sum(r["received"] for r in app);speech=sum(r["acceptedSpeech"] for r in app)
        require(native_count(m.get("acceptedSpeech")) and m["acceptedSpeech"]==speech,"wrong speech denominator")
        tokens=[m.get(k) for k in ("measuredInputTokens","measuredOutputTokens","measuredReasoningTokens")]
        require(all(v is None or native_count(v) for v in tokens),"invalid usage coverage")
        issues=m.get("measuredInconsistentReasoningUsages")
        require((revision is None and issues is None) or native_count(issues),"invalid or missing contradictory usage counter")
        inconsistent=(issues is not None and issues>0) or (tokens[1] is not None and tokens[2] is not None and tokens[2]>tokens[1])
        unit=(tokens[0]+tokens[1])/speech if speech and None not in tokens[:2] else None
        reported=m.get("workloadTokensPerAcceptedSpeech")
        require((reported is None and (unit is None or inconsistent)) or (number(reported) and unit is not None and math.isclose(reported,unit,rel_tol=1e-10)),"invalid workload cost or missing coverage")
        usage_status="inconsistent" if inconsistent else "unknown" if all(v is None for v in tokens) else "partial" if None in tokens else "complete"
        if inconsistent:
            # The output total and its subset disagree. Don't publish either completion
            # number or a combined cost as known; input remains independently reported.
            tokens[1:]=[None,None];unit=None
        private=slope(samples,"processPrivateBytes",1048576);pending=slope(samples,"pending")
        ram=[s["availablePhysicalMiB"] for s in samples if s.get("availablePhysicalMiB") is not None]
        err=(received-accepted)/received if received else None
        p95=m.get("p95LoopMs"); require(p95 is None or number(p95) and p95>=0,"invalid frame quantile")
        observed=all(r["accepted"]>=1 for r in app)
        durationSlots=max(1,math.ceil(seconds/5))
        # Prefer actual temporal coverage over a count: clustered/backfilled samples are not a window.
        bins=len({min(int(s["elapsed"]/5),durationSlots-1) for s in samples if 0<=s["elapsed"]<=seconds})
        temporal=samples[0]["elapsed"]<=6 and 0<=seconds-samples[-1]["elapsed"]<=7 and bins/durationSlots>=.90
        native=m.get("nativeGenerationPosts")
        backend=base.get("actualBackend");require(backend in ("direct","bionic"),"unverified live backend")
        direct=backend=="direct"
        require((direct and native_count(native)) or (not direct and native is None),"invalid native generation dispatch evidence")
        gates={"bothProfilesApplied":observed,"warmup":header["warmup"]>=LIMITS["minimumWarmupSeconds"],
          "duration":m["seconds"]>=LIMITS["minimumWindowSeconds"],"samples":temporal and len(samples)>=LIMITS["minimumComparableSamples"],
          "privateGrowth":private is not None and private<=LIMITS["maxPrivateGrowthMiBPerMin"],"queueGrowth":pending is not None and pending<=LIMITS["maxPendingGrowthPerMin"],
          "errorRate":err is not None and err<=LIMITS["maxApplicationErrorRate"],"framePacing":p95 is not None and p95<=LIMITS["maxLoopP95Ms"],
          "availableRam":len(ram)/len(samples)>=LIMITS["minimumCoverage"] and min(ram,default=0)>=LIMITS["minFreeRamMiB"],
          "noContradictoryTokenUsage":not inconsistent}
        if direct:gates["positiveNativeGenerationDispatch"]=native>0
        out.append({"cycle":ci,"thresholdChecks":gates,"sampledFiveSecondBins":bins,"generationPostsDispatched":native,"eachProfileAcceptedSpeech":all(r["acceptedSpeech"]>0 for r in app),"acceptedByProfile":app,"applied":accepted,"acceptedSpeech":speech,
                    "measuredTokenTotals":dict(zip(TOKEN_KEYS,tokens)),"tokenUsageStatus":usage_status,"contradictoryUsageResponses":issues,"allWorkloadTokensPerAppliedSpeech":unit,"moneyPerAppliedSpeech":None,
                    "privateMiBPerMin":private,"pendingActorsPerMin":pending,"errorRate":err,"loopP95Ms":p95,"minFreeRamMiB":min(ram,default=None),
                    "externalModelMemoryBytes":None,"costScope":"All model work completing in this window; not per-request attribution."})
    require(out,"no cycles")
    return {"thresholds":LIMITS,"cycles":out,"allObservedProfilesApplied":all(x["thresholdChecks"]["bothProfilesApplied"] for x in out),
            "sustainedWindowThresholdsPassed":all(all(x["thresholdChecks"].values()) for x in out),"preset":None,
            "note":"This report accompanies the independently verified native lifecycle and backend receipts. Short runs are not capacity evidence."}
