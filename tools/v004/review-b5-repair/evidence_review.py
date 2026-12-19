"""Audit Sam's sanitized historical receipts, not an engine/Windows/model rerun."""
import argparse
import copy
import hashlib
import json
import math
from pathlib import Path
import re
import sys

BASE = "d529180e8cfff95509385c3b0a2c2685637fcfdf"
TREE = "19bba4867a219b0bbd5583f46fd462e3836977ae"
OUTER_SHA256 = "79d91b00c134bdf8bfc3386e5089c0e3d8d0ce8a1e7cf77fc1273d822e19993d"
WINDOWS_SHA256 = "bc2343f112f5b70dc2795936b46b48e93e2e236687d5b8619da0033a60dc1164"
LIMITS = {
    "minimumWindowSeconds": 1800, "minimumComparableSamples": 12,
    "minimumCoverage": 0.9, "maxPrivateGrowthMiBPerMin": 16,
    "maxPendingGrowthPerMin": 0.25, "maxApplicationErrorRate": 0.05,
    "maxLoopP95Ms": 50, "minFreeRamMiB": 1024, "minimumWarmupSeconds": 30,
}
LIVE = ["real-30-minute-soak-summary.json", "real-five-cycles-summary.json",
        "real-borrowed-summary.json", "real-new-mesh-summary.json"]
RECEIPTS = ["archive.json", "export-resources-override-result.json",
            "export-manual-routes.json", "windows-results.json", *LIVE]

def need(ok, description):
    if not ok:
        raise ValueError(description)

def digest(value):
    return isinstance(value, str) and re.fullmatch(r"[a-f0-9]{64}", value) is not None

def count(n):
    return type(n) is int and n >= 0

def finite(n):
    return type(n) in (float, int) and math.isfinite(n)

def unique_object(rows):
    out = {}
    for key, value in rows:
        need(key not in out, "duplicate JSON key")
        out[key] = value
    return out

def load(evidence):
    paths = {name:evidence/name for name in RECEIPTS}
    data = {}
    sha = {}
    for name, path in paths.items():
        raw = path.read_bytes()
        need(len(raw) < 100_000, "expected public receipts, not raw runtime trace")
        data[name] = json.loads(raw.decode("utf-8-sig"), object_pairs_hook=unique_object,
                                parse_constant=lambda value: need(False, "non-finite JSON value"))
        sha[name] = hashlib.sha256(raw).hexdigest()
    return data, sha


def audit(data):
    windows = data["windows-results.json"]
    export = windows["windows"]["export"]
    need(windows["sourceCommit"] == BASE and windows["sourceTree"] == TREE,
         "native/model receipts not matched to historical source")
    archive = data["archive.json"]
    need(windows["archive"] == archive and archive["sha256"] == OUTER_SHA256,
         "wrong old outer return digest")
    need(export["originalArtifactSha256"] == WINDOWS_SHA256 and WINDOWS_SHA256 != OUTER_SHA256,
         "wrong embedded export identity or confusion with outer hash")
    need(export["verify"] == "PASS" and export["unchangedSmokeDriver"].startswith("FAIL:")
         and "settings" in export["independentResources"],
         "historical original packaged smoke must remain failed")
    resource = data["export-resources-override-result.json"]
    route = data["export-manual-routes.json"]
    need(resource["sourceCommit"] == BASE and resource["exit"] == 0
         and resource["testCopySettingsOverride"] is True and resource["unmodifiedPackageDriverPassed"] is False
         and route == export["independentNormalMainRoutes"] and route["testCopyUserOverride"] is True,
         "supported copied-settings passes are not an unmodified driver pass")
    need([(r["route"], r["exit"], r["marker"]) for r in route["routes"]]
         == [("hub",0,True),("960x640",0,True),("1440x900",0,True)], "wrong export test-copy routes")
    for item,client,pixels in zip(route["routes"][1:],[[960,640],[1440,900]],[[960,600],[1440,900]]):
        frame = item["frameCheck"]
        need(frame["frames"] == 14 and frame["client"] == client and frame["pixels"] == pixels and frame["mesh"] is False,
             "test-copy GUI evidence was repurposed as different frame or mesh result")
    need((windows["windows"]["sourceSdk"], windows["windows"]["sourceRuntime"],
          windows["windows"]["exportBundledRuntime"]) == ("11.0.100","11.0.0","11.0.1")
         and export["cleanMachineOrPhysicalSpeakerClaim"] is False,
         "original source and exported executable use distinct runtime evidence")
    raw_hashes = set()
    identity = {}
    for name in LIVE:
        report = data[name]
        for marker in ("effectiveSourceSha256","runtimeAssemblySha256","coreAssemblySha256"):
            got = report[marker]
            need(digest(got) and (marker not in identity or identity[marker] == got),
                 "mismatched loaded DLL or source identity across historical model reports")
            identity[marker] = got
        need(digest(report["rawSha256"]) and report["rawSha256"] not in raw_hashes, "reused run identity")
        raw_hashes.add(report["rawSha256"])
        need((report["schema"],report["nativeEvidenceRevision"],report["lane"],report["mode"],
              report["synthetic"],report["rendered"],report["backendRequest"],report["observedRenderer"],
              report["ground"],report["sun"]) == (1,3,"native","live",False,True,"direct","forward_plus",1,1),
             "wrong native/source/renderer/model scope")
        need(report["deviceMemoryAttribution"] is report["activeGenerationMs"] is
             report["recommendedPcPreset"] is report["leakFree"] is None
             and report["observedDeviceWideGpuMemoryMiB"]["observed"] == 0,
             "unsupported timing/VRAM/recommendation/leak conclusion")
        for i, c in enumerate(report["cycles"],1):
            need(c["cycle"] == i and c["hubProviderDetached"] is True and c["actualBackend"] == "direct"
                 and c["externalModelAllocationBytes"]["observed"] == 0, "wrong or uncleared actual backend scope")
            need(c["wallSeconds"] >= report["secondsPerCycle"] and c["simulatedSeconds"] > 0,
                 "no elapsed native window")
            rows = c["httpByProfile"]
            need(len(rows) == 2 and len({r["profile"] for r in rows}) == 2 and all(digest(r["profile"]) for r in rows),
                 "two exact profile-bound observed counters required")
            for r in rows:
                need(all(count(r[k]) for k in ("inFlightAtStart","started","finished","retryStarted","inFlightAtEnd",
                                             "startedDuringDrain","finishedDuringDrain","inFlightAfterDrain"))
                     and r["started"] > 0 and r["finished"] > 0 and r["retryStarted"] <= r["started"]
                     and r["inFlightAtStart"]+r["started"]-r["finished"] == r["inFlightAtEnd"]
                     and r["inFlightAtEnd"]+r["startedDuringDrain"]-r["finishedDuringDrain"] == r["inFlightAfterDrain"] == 0,
                     "wrong per-profile request/drain accounting")
            need(sum(r["started"] for r in rows) == c["measuredHttpAttempts"],
                 "request boundary and app HTTP attempts differ")
    real = windows["realModels"]
    lifecycle = data[LIVE[1]]["cycles"]
    borrowed = data[LIVE[2]]["cycles"]
    need(real["ownedCycles"] == len(lifecycle) == 5 and len(borrowed) == 1
         and real["borrowedPreservation"]["bothFixtureServicesStillRunningAfterGameRelease"] is True
         and real["borrowedPreservation"]["fixtureServicesStartedAndStoppedOnlyByThisHarness"] is True,
         "short owned/borrowed process evidence substituted or missing")
    short = data[LIVE[3]]
    mesh = real["newMeshDiagnostic"]
    need(short["evidenceClass"] == "short-live" and short["secondsPerCycle"] == mesh["seconds"] == 30
         and len(short["cycles"]) == 1 and mesh["httpAttempts"] == mesh["httpCompleted"] == 9
         and mesh["explicitAdditionalFlag"] == "--hd2d-world-next"
         and mesh["allOrdinaryAssertionsRetained"] is True,
         "mesh requires the additional flag and is a short diagnostic only")
    m = short["cycles"][0]
    need(m["actualPresentation"] == mesh["actualPresentation"] == "hd2d"
         and m["actualBackend"] == mesh["actualBackend"] == "direct"
         and m["measuredCompleted"] == m["measuredHttpAttempts"] == 9,
         "mesh backend/HD2D observations do not support the stated diagnostic")
    h = data[LIVE[0]]
    soak = real["soak"]
    need(soak["thresholds"] == LIMITS and soak["preset"] is None and soak["status"] == "passed"
         and soak["sustainedWindowThresholdsPassed"] is soak["allObservedProfilesApplied"] is True
         and h["secondsPerCycle"] == 1800 and len(h["cycles"]) == len(soak["cycles"]) == 1,
         "fixed threshold window or historical pass changed")
    native = h["cycles"][0]
    c = soak["cycles"][0]
    need(native["actualPresentation"] == "original-2d" and h["evidenceClass"] == "exact-workload-live-observation",
         "historical soak was ordinary rendered source, not HD2D/export soak")
    apps = c["acceptedByProfile"]
    need(len(apps) == 2 and {p["profile"] for p in apps} == {p["profile"] for p in native["httpByProfile"]},
         "application and HTTP profile receipts not joined")
    for p in apps:
        need(all(count(p[k]) for k in ("received","accepted","acceptedSpeech","rejected","cancelled","queuedReads","providerReads"))
             and p["accepted"]+p["rejected"] == p["received"] and p["acceptedSpeech"] <= p["accepted"]
             and p["accepted"] > 0 and p["cancelled"] <= p["rejected"],
             "invalid decision/accepted speech ledger")
    applied = sum(p["accepted"] for p in apps)
    speech = sum(p["acceptedSpeech"] for p in apps)
    rejected = sum(p["rejected"] for p in apps)
    need(applied == c["applied"] == 1202 and speech == c["acceptedSpeech"] == native["deliveredLowerBound"] == 0
         and c["eachProfileAcceptedSpeech"] is False, "decision counts are not accepted/delivered speech")
    need(rejected == 0 and c["errorRate"] == 0 and sum(p["retryStarted"] for p in native["httpByProfile"]) == 0,
         "reported rejection/retry and measured ledger disagree")
    need(native["measuredHttpAttempts"] == native["measuredCompleted"] == c["generationPostsDispatched"] == 1202
         and c["loopP95Ms"] == native["engineLoopMilliseconds"]["p95LoopMs"] == 8,
         "request dispatch/completion or frame pacing mismatch")
    ticks = c["sampledFiveSecondBins"]
    need(ticks == native["processPrivateBytes"]["observed"] == native["engineGraphicsBytes"]["observed"] == 361
         and ticks/math.ceil(native["wallSeconds"]/5) >= LIMITS["minimumCoverage"]
         and h["warmup"] >= LIMITS["minimumWarmupSeconds"],
         "sample/time/warm-up summary inconsistent")
    for k,lim in (("privateMiBPerMin","maxPrivateGrowthMiBPerMin"),("pendingActorsPerMin","maxPendingGrowthPerMin"),
                  ("errorRate","maxApplicationErrorRate"),("loopP95Ms","maxLoopP95Ms")):
        need(finite(c[k]) and c[k] <= LIMITS[lim], "reported threshold exceeded: "+k)
    need(c["minFreeRamMiB"] >= LIMITS["minFreeRamMiB"] and c["minFreeRamMiB"] == 15941
         and c["externalModelMemoryBytes"] is None, "failed/unsupported memory scope")
    need(c["measuredTokenTotals"] == {"input":219058,"output":14637,"reasoning":None}
         and c["tokenUsageStatus"] == "partial" and c["contradictoryUsageResponses"] == 0
         and c["allWorkloadTokensPerAppliedSpeech"] is c["moneyPerAppliedSpeech"] is None,
         "unknown reasoning/cost cannot be converted to measured zero")
    need(set(c["thresholdChecks"]) == {"bothProfilesApplied","warmup","duration","samples","privateGrowth",
            "queueGrowth","errorRate","framePacing","availableRam","noContradictoryTokenUsage","positiveNativeGenerationDispatch"}
         and all(passed is True for passed in c["thresholdChecks"].values()), "threshold receipts incomplete")
    preview = real["preview"]
    need(preview["acceptedReplies"] == preview["personalSummaries"] == 2 and preview["playbackActive"] is True
         and preview["noWorldOrSave"] is True and preview["closedCleanly"] is True,
         "separate audible preview observations were not retained")
    return {"scope":"historical supplied Windows source and test-copy export summaries; no new native run, raw trace, or attestation",
            "historicalSourceCommit":BASE,"historicalSourceTree":TREE,
            "originalOuterReturnSha256":OUTER_SHA256,"originalWindowsExportSha256":WINDOWS_SHA256,
            "historicalLoadedSource":identity,"acceptedDecisions":applied,"acceptedSpeech":speech,
            "inputTokens":c["measuredTokenTotals"]["input"],"outputTokens":c["measuredTokenTotals"]["output"],
            "reasoningTokens":None,"workloadTokensPerAppliedSpeech":None,"moneyPerAppliedSpeech":None,
            "suppliedThresholdConclusion":"PASS for recorded two-actor rendered source workload only; raw samples not supplied",
            "suppliedOldExportSmoke":"FAIL; isolated copied-settings tests passed separately",
            "shortNewMeshDiagnosticSeconds":30,"shortNewMeshDiagnosticCompletedPosts":9,
            "repairedWindowsSmoke":"NOT RUN by this review"}


def controls(data):
    def w(d):return d["windows-results.json"]
    def stats(d):return w(d)["realModels"]["soak"]["cycles"][0]
    tests = {
        "embedded-export-vs-outer-hash":lambda d:w(d)["windows"]["export"].update(originalArtifactSha256=OUTER_SHA256),
        "relabel-original-driver-as-pass":lambda d:d["export-resources-override-result.json"].update(unmodifiedPackageDriverPassed=True),
        "swap-source-dll-mid-receipt":lambda d:d[LIVE[2]].update(runtimeAssemblySha256="a"*64),
        "change-reported-runtime":lambda d:w(d)["windows"].update(exportBundledRuntime="11.0.0"),
        "change-one-borrowed-drain":lambda d:d[LIVE[2]]["cycles"][0]["httpByProfile"][0].update(inFlightAfterDrain=1),
        "threshold-relaxation":lambda d:w(d)["realModels"]["soak"]["thresholds"].update(maxPrivateGrowthMiBPerMin=128),
        "decisions-counted-as-speech":lambda d:stats(d).update(acceptedSpeech=1202),
        "negative-reported-threshold-despite-pass":lambda d:stats(d).update(privateMiBPerMin=40),
        "unknown-reasoning-is-not-measured-zero":lambda d:stats(d)["measuredTokenTotals"].update(reasoning=0),
        "no-speech-is-not-zero-cost":lambda d:stats(d).update(allWorkloadTokensPerAppliedSpeech=0),
        "claims-universal-preset":lambda d:w(d)["realModels"]["soak"].update(preset="Normal"),
        "mesh-extra-flag-missing":lambda d:w(d)["realModels"]["newMeshDiagnostic"].update(explicitAdditionalFlag="--preview"),
    }
    for name, change in tests.items():
        mutated = copy.deepcopy(data)
        change(mutated)
        try:
            audit(mutated)
        except ValueError:
            continue
        raise ValueError("unrejected negative control: " + name)
    return list(tests)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("evidence",type=Path,help="Sanitized evidence/ folder from Sam's repair input")
    args = parser.parse_args()
    data, hashes = load(args.evidence)
    result = audit(data)
    result["verifiedSummaryBytesSha256"] = hashes
    result["negativeControlsRejected"] = controls(data)
    print(json.dumps(result, indent=2))

if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, TypeError, OSError) as exc:
        sys.exit("evidence audit failed: " + str(exc))
