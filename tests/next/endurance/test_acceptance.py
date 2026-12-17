"""Private-data/censored-measurement regressions. Run python -B -m unittest discover -s tests/next/endurance -v."""
import contextlib
import copy
import io
import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/"tools/next-acceptance"))
from audit import audit, clean_metrics, InvalidRun
from run import parse, capacity, direct_receipts

FP="a"*64
TOKEN={"knownTokens":16,"coveredAttempts":1,"dispatchedAttempts":2,"total":999}
METRIC={"profile":"sun-default","queue":{"samples":12,"p50":2300,"p95":31000,"p99":None},
        "http":{"samples":12,"p50":350,"p95":1100,"p99":None},"httpAttempts":2,"retryHttpAttempts":1,
        **{k:TOKEN for k in ("input","output","visible","reasoning","cached")}}
HDR={"mode":"loopback","synthetic":True,"ground":1,"sun":1,"seconds":5,"warmup":0,"cycles":1}
SCHED={"activePermits":1,"peakPermits":2,"permitLimit":3}
SUM={"cycle":1,"measurementCompleted":True,"accounting":True,"roundTripSelectedFields":True,"hardFailure":None,"queued":4,"taken":4,
     "metricsAtCompletionPhase":{"warmup":[],"measurement":[METRIC],"drain":[]}}
SOAK=[("header",HDR),("input",{"fingerprint":FP,"snapshotSha256":FP,"requested":[{"token":"scrub-me"}]}),
      ("sample",{"cycle":1,"scheduler":SCHED,"memory":{"managedBytes":31,"privateBytes":None}}),
      ("window_end",{"cycle":1,"phase":"measurement","wallSeconds":5.06,"simulatedSeconds":4.05}),
      ("cycle_summary",SUM),("footer",{"completedCycles":1,"success":True,"canceled":False,"complete":True})]
NATIVE=[("header",{**HDR,"mode":"mock","backend":"mock","renderer":"forward_plus","rendered":True,"backgroundLoad":"shared","setupFingerprint":FP,"inputFingerprint":FP,
        "expectPreview":True,"width":960,"height":640}),
        ("window",{"cycle":1,"imageW":960,"imageH":640,"internalWidth":1440,"internalHeight":960,"canvasWidth":960,"canvasHeight":640,"preview":True}),
        ("sample",{"cycle":1,**SCHED,"managedHeapBytes":12,"graphicsBytes":None}),
        ("measured",{"cycle":1,"seconds":5,"simulatedSeconds":4.8,"frames":60,"rendered":True}),
        ("retired",{"cycle":1,**{k:True for k in ("worldReturnedToHub","schedulerGone","clientLockReleased","saveReload")}}),
        ("footer",{"cycles":1,"success":True,"complete":True})]


class Endurance(unittest.TestCase):
    def run_rows(self,rs,native=False,expected=None,background="shared"):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"raw.jsonl"
            seq,ver=("seq","version") if native else ("sequence","schemaVersion")
            p.write_text("".join(json.dumps({seq:i,ver:1,"kind":k,"data":v})+"\n" for i,(k,v) in enumerate(rs,1)),encoding="utf-8")
            return audit(p,native=native,expected=expected,background=background)

    def test_selected_retry_coverage_queue_vs_http(self):
        r=self.run_rows(SOAK);d=r["cycles"][0]["byCompletionPhase"]["measurement"][0]
        self.assertEqual((d["input"]["total"],d["input"]["knownTokens"],d["input"]["coveredAttempts"]),(None,16,1))
        self.assertEqual((d["queue"]["p95"],d["http"]["p95"],d["activeGenerationMs"],d["queue"]["p99"]),(31000,1100,None,None))
        self.assertNotIn("scrub-me",json.dumps(r));self.assertIsNone(r["recommendedPcPreset"]);self.assertIsNone(r["leakFree"])

    def test_redact_nonstandard_registry_id(self):
        d=copy.deepcopy(METRIC);d["profile"]="scrub-me";self.assertNotIn("scrub-me",json.dumps(clean_metrics([d])))

    def test_missing_usage_is_not_zero(self):
        d=copy.deepcopy(METRIC);d["visible"].update(coveredAttempts=0,dispatchedAttempts=0,knownTokens=0)
        self.assertIsNone(clean_metrics([d])[0]["visible"]["total"])

    def test_complete_zero_is_real_zero(self):
        d=copy.deepcopy(METRIC);d["visible"].update(coveredAttempts=2,dispatchedAttempts=2,knownTokens=0)
        self.assertEqual(clean_metrics([d])[0]["visible"]["total"],0)

    def test_false_complete_footer(self):
        # The existing GamePlaySoak runner writes complete:true on its cancellation/failure path.
        for change in ({"canceled":True},{"completedCycles":0},{"success":False}):
            s=copy.deepcopy(SOAK);s[-1][1].update(change)
            with self.assertRaises(InvalidRun):self.run_rows(s)
    def test_missing_warmth_is_not_sustained(self):
        for duration in (0,4.99,float("nan")):
            s=copy.deepcopy(SOAK);s[-3][1]["wallSeconds"]=duration
            with self.assertRaises(InvalidRun):self.run_rows(s)
    def test_lost_drain_or_accounting(self):
        for change in ({"queued":5},{"measurementCompleted":False},{"accounting":False},{"roundTripSelectedFields":False},{"hardFailure":"OOM"}):
            s=copy.deepcopy(SOAK);s[-2][1].update(change)
            with self.assertRaises(InvalidRun):self.run_rows(s)
    def test_requested_setup_and_population_are_not_measurements(self):
        for expect in ({"mode":"live"},{"ground":2},{"seconds":1800}):
            with self.assertRaises(InvalidRun):self.run_rows(SOAK,expected=expect)
    def test_truncated_duplicate_or_bad_permit(self):
        with self.assertRaises(InvalidRun):self.run_rows(SOAK[:-1])
        with self.assertRaises(InvalidRun):self.run_rows(SOAK[:-1]+SOAK[-2:])
        s=copy.deepcopy(SOAK);s[2][1]["scheduler"]["peakPermits"]=10
        with self.assertRaises(InvalidRun):self.run_rows(s)
    def test_missing_gpu_and_process_memory(self):
        r=self.run_rows(SOAK);self.assertIsNone(r["observedDeviceWideGpuMemoryMiB"]["maximum"])
        self.assertIsNone(r["cycles"][0]["processPrivateBytes"]["maximum"])
    def test_devicewide_not_process(self):
        s=SOAK[:-1]+[("gpu",{"sample":{"index":0,"usedMemoryMiB":8791}})]+SOAK[-1:]
        r=self.run_rows(s);self.assertEqual(r["observedDeviceWideGpuMemoryMiB"]["maximum"],8791);self.assertIsNone(r["deviceMemoryAttribution"])
    def test_archived_pixels_not_internal_pixels(self):
        # Literal, supplied native receipt; previous real subviewport differs from actual target pixel dimensions.
        r=json.loads((ROOT/"reports/visuals/overhaul/live-world-2026-12-17/960x640/candidate/receipt.json").read_bytes())
        cap=next(c for c in r["captures"] if c["filename"]=="meadow-normal.png");inside=r["timings"][0]["nodeCounts"]
        s=copy.deepcopy(NATIVE);s[1][1].update(imageW=cap["width"],imageH=cap["height"],internalWidth=inside["internalWidth"],internalHeight=inside["internalHeight"])
        result=self.run_rows(s,True)["cycles"][0]
        self.assertEqual((result["outputPixels"],result["internalPixels"]),([960,640],[1440,960]))
        s[1][1]["imageH"]=600
        with self.assertRaises(InvalidRun):self.run_rows(s,True)
    def test_headless_cannot_be_live_combined(self):
        s=copy.deepcopy(NATIVE);s[0][1].update(mode="live",backend="bionic",synthetic=False,rendered=False);s[3][1]["rendered"]=False
        with self.assertRaises(InvalidRun):self.run_rows(s,True)
    def test_rendered_mock_cannot_prove_live(self):
        self.assertEqual(self.run_rows(NATIVE,True)["evidenceClass"],"rendered-mock")
        with self.assertRaises(InvalidRun):self.run_rows(NATIVE,True,expected={"mode":"live"})
    def test_native_mixed_lane_requires_both_profiles(self):
        s=copy.deepcopy(NATIVE);s[0][1].update(mode="live",backend="bionic",synthetic=False)
        s[3][1].update(measuredHttpAttempts=12,measuredCompleted=11,profilesObservedInFlight=1)
        with self.assertRaises(InvalidRun):self.run_rows(s,True)
    def test_unretired_or_wrong_view_is_not_cleanup(self):
        for idx,key in ((4,"schedulerGone"),(4,"saveReload"),(1,"preview")):
            s=copy.deepcopy(NATIVE);s[idx][1][key]=False
            with self.assertRaises(InvalidRun):self.run_rows(s,True)
    def test_background_assumption_changes_do_not_pass(self):
        with self.assertRaises(InvalidRun):self.run_rows(NATIVE,True,background="idle")
    def test_reject_unsafe_live_or_silent_fallback(self):
        with contextlib.redirect_stderr(io.StringIO()):
            for args in (["live","new","--headless","--godot","gd"],["smoke","new","--setup","a"],["native-mock","new","--headless","--preview","--godot","gd"]):
                with self.assertRaises(SystemExit):parse([*args,"--background","unknown"])
    def test_direct_receipts_match_inside_cycle_without_releasing_borrowed(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"native.log"
            events=["FRONGLET_NEXT_CYCLE_BEGIN 1","FRONGLET_DIRECT_LLAMA_READY port=5678 mode=borrowed slots=2 context=8192",
                    "FRONGLET_DIRECT_LLAMA_RELEASE port=5678 mode=borrowed outcome=borrowed-untouched remote_quiescence_proven=False","FRONGLET_NEXT_CYCLE_END 1"]
            p.write_text("\n".join(events));self.assertEqual(direct_receipts(p,1),[{"cycle":1,"ownedExited":0,"borrowedUntouched":1}])
            for bad in ([events[0],events[-1]],events[:-2]+events[-1:],[*events[:2],events[2].replace("False","True"),events[3]]):
                p.write_text("\n".join(bad))
                with self.assertRaises(InvalidRun):direct_receipts(p,1)
    def test_capacity_checks_subsequent_cleanup_not_forgiveness(self):
        # Existing --capacity-lab CLI may retry cleanup. First report, not eventual process exit, is authoritative.
        from types import SimpleNamespace
        with tempfile.TemporaryDirectory() as d:
            sd=Path(d)
            class Fake:
                private=sd
                def step(self,_,command):
                    self.cmd=command
                    command[-1].write_text(json.dumps({"preflight":{"passed":True},"stages":[],"cleanup":"UNRESOLVED: lease"}))
            s=Fake();a=SimpleNamespace(setup=sd/"setup",dotnet="dotnet")
            with self.assertRaises(InvalidRun):capacity(s,a,True)
            self.assertEqual(s.cmd[4:9],["quick",0,0,30,1])


if __name__=="__main__":unittest.main()
