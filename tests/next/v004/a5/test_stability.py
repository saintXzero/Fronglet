"""Deterministic raw-window controls. No model or personal data."""
import json,sys,tempfile,unittest
from pathlib import Path
from types import SimpleNamespace
sys.path.insert(0,str(Path(__file__).resolve().parents[4]/"tools"/"next-acceptance"))
from audit import InvalidRun
from run import native_stability
from stability import analyze

class Stability(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup);self.p=Path(self.temp.name)/"native.jsonl"
        ids=["a"*64,"b"*64]; self.verified=dict(lane="native",mode="live",rendered=True,secondsPerCycle=1800,cycles=[dict(cycle=1,actualBackend="direct")])
        self.rows=[("header",dict(selectedProfiles=ids,warmup=60))]+[("sample",dict(cycle=1,elapsed=i*5+.05,pending=0,availablePhysicalMiB=2048,processPrivateBytes=100*1048576)) for i in range(360)]
        stats=[dict(profile=p,acceptedSpeech=4,accepted=8,rejected=0,cancelled=0,received=8,queuedReads=8,admissionMeanMs=5,providerReads=8,activeProviderMeanMs=15) for p in ids]
        self.m=dict(cycle=1,seconds=1800,p95LoopMs=16,applicationDecisions=stats,acceptedSpeech=8,nativeGenerationPosts=28,measuredInputTokens=120,measuredOutputTokens=40,measuredReasoningTokens=None,workloadTokensPerAcceptedSpeech=20)
        self.rows.append(("measured",self.m))
    def write(self):
        with self.p.open("w") as f:
            for n,(k,d) in enumerate(self.rows):print(json.dumps(dict(kind=k,data=d,version=1,seq=n+1)),file=f)
    def runaudit(self):
        self.write();return analyze(self.p,self.verified)
    def test_synthetic_complete_window(self):
        r=self.runaudit();self.assertTrue(r["sustainedWindowThresholdsPassed"]);self.assertEqual(r["cycles"][0]["allWorkloadTokensPerAppliedSpeech"],20)
    def test_clustered_samples(self):
        for i,(_,d) in enumerate(self.rows[1:-1]):d["elapsed"]=i/200
        self.assertFalse(self.runaudit()["cycles"][0]["thresholdChecks"]["samples"])
    def test_missing_ram(self):
        for _,d in self.rows[1:201]:d["availablePhysicalMiB"]=None
        self.assertFalse(self.runaudit()["cycles"][0]["thresholdChecks"]["availableRam"])
    def test_incomplete_token_usage(self):
        self.m.update(measuredOutputTokens=None,workloadTokensPerAcceptedSpeech=None)
        r=self.runaudit()["cycles"][0]
        self.assertIsNone(r["allWorkloadTokensPerAppliedSpeech"])
        self.assertEqual(r["tokenUsageStatus"],"partial")
        self.assertTrue(r["thresholdChecks"]["noContradictoryTokenUsage"])
    def test_completely_unknown_usage_is_not_a_zero_cost(self):
        self.m.update(measuredInputTokens=None,measuredOutputTokens=None,measuredReasoningTokens=None,workloadTokensPerAcceptedSpeech=None)
        r=self.runaudit()["cycles"][0]
        self.assertEqual(r["tokenUsageStatus"],"unknown")
        self.assertTrue(r["thresholdChecks"]["noContradictoryTokenUsage"])
        self.assertIsNone(r["allWorkloadTokensPerAppliedSpeech"])
    def test_reasoning_is_subset_of_combined_completion(self):
        self.m.update(measuredOutputTokens=8,measuredReasoningTokens=15,workloadTokensPerAcceptedSpeech=16)
        r=self.runaudit();c=r["cycles"][0]
        self.assertFalse(r["sustainedWindowThresholdsPassed"])
        self.assertEqual(c["tokenUsageStatus"],"inconsistent")
        self.assertEqual(c["measuredTokenTotals"],dict(input=120,output=None,reasoning=None))
        self.assertIsNone(c["allWorkloadTokensPerAppliedSpeech"])
        self.m["measuredReasoningTokens"]=8
        r=self.runaudit();self.assertTrue(r["sustainedWindowThresholdsPassed"]);self.assertEqual(r["cycles"][0]["tokenUsageStatus"],"complete")
    def test_sanitized_provider_reasoning_can_still_be_inconsistent(self):
        self.rows[0][1]["v004WindowAccounting"]=1
        with self.assertRaisesRegex(InvalidRun,"missing contradictory usage"):
            self.runaudit()
        self.m.update(measuredInconsistentReasoningUsages=1,workloadTokensPerAcceptedSpeech=None)
        r=self.runaudit();c=r["cycles"][0]
        self.assertFalse(r["sustainedWindowThresholdsPassed"])
        self.assertEqual((c["contradictoryUsageResponses"],c["tokenUsageStatus"]),(1,"inconsistent"))
        self.assertIsNone(c["allWorkloadTokensPerAppliedSpeech"])
        self.m.update(measuredInconsistentReasoningUsages=0,workloadTokensPerAcceptedSpeech=20)
        r=self.runaudit();self.assertTrue(r["sustainedWindowThresholdsPassed"]);self.assertEqual(r["cycles"][0]["tokenUsageStatus"],"partial")
    def test_unrelated_per_profile_data_is_never_public(self):
        self.m["applicationDecisions"][0]["privateTranscript"]={"hidden":"PRIVATE_INPUT_NOT_FOR_RETURN"}
        self.m["applicationDecisions"][0]["profile"]="A"*64
        r=self.runaudit();p=r["cycles"][0]["acceptedByProfile"][0]
        self.assertEqual(p["profile"],"a"*64)
        self.assertNotIn("privateTranscript",p)
        self.assertNotIn("PRIVATE_INPUT_NOT_FOR_RETURN",json.dumps(r))
    def test_invented_cost(self):
        self.m["workloadTokensPerAcceptedSpeech"]=1
        with self.assertRaises(InvalidRun):self.runaudit()
    def test_bad_profile(self):
        self.m["applicationDecisions"][1]["profile"]="a"*64
        with self.assertRaises(InvalidRun):self.runaudit()
    def test_null_generation_posts(self):
        self.m["nativeGenerationPosts"]=None
        with self.assertRaises(InvalidRun):self.runaudit()
    def test_zero_direct_generation_posts_cannot_pass(self):
        self.m["nativeGenerationPosts"]=0
        r=self.runaudit();c=r["cycles"][0]
        self.assertTrue(c["thresholdChecks"]["bothProfilesApplied"])
        self.assertFalse(c["thresholdChecks"]["positiveNativeGenerationDispatch"])
        self.assertFalse(r["sustainedWindowThresholdsPassed"])
    def test_bionic_unobserved_native_posts_are_not_zero(self):
        self.verified["cycles"][0]["actualBackend"]="bionic"
        self.m["nativeGenerationPosts"]=None
        r=self.runaudit();c=r["cycles"][0]
        self.assertTrue(r["sustainedWindowThresholdsPassed"])
        self.assertNotIn("positiveNativeGenerationDispatch",c["thresholdChecks"])
        self.assertIsNone(c["generationPostsDispatched"])
        self.m["nativeGenerationPosts"]=0
        with self.assertRaises(InvalidRun):self.runaudit()
    def test_missing_speech_is_not_measured_speech(self):
        self.m["applicationDecisions"][0]["acceptedSpeech"]=0;self.m.update(acceptedSpeech=4,workloadTokensPerAcceptedSpeech=40)
        r=self.runaudit()["cycles"][0];self.assertTrue(r["thresholdChecks"]["bothProfilesApplied"]);self.assertFalse(r["eachProfileAcceptedSpeech"])
    def test_reconciled_ledger(self):
        self.m["applicationDecisions"][1]["received"]+=1
        with self.assertRaises(InvalidRun):self.runaudit()
    def test_short_run_not_sustained(self):
        del self.rows[4:-1];self.m["seconds"]=15
        self.assertFalse(self.runaudit()["sustainedWindowThresholdsPassed"])
    def test_process_growth(self):
        for i,(_,d) in enumerate(self.rows[1:-1]):d["processPrivateBytes"]+=i*2097152
        self.assertFalse(self.runaudit()["cycles"][0]["thresholdChecks"]["privateGrowth"])
    def test_pre_window_point_cannot_dilute_in_window_growth(self):
        for i,(_,d) in enumerate(self.rows[1:-1]):d["processPrivateBytes"]+=i*2097152
        self.assertAlmostEqual(self.runaudit()["cycles"][0]["privateMiBPerMin"],24)
        self.rows.insert(1,("sample",dict(self.rows[1][1],elapsed=-1e6)))
        with self.assertRaisesRegex(InvalidRun,"clock outside"):
            self.runaudit()
        self.rows.pop(1)
        self.rows.insert(-1,("sample",dict(self.rows[-2][1],elapsed=1800.1)))
        with self.assertRaisesRegex(InvalidRun,"clock outside"):
            self.runaudit()
    def test_latency_coverage(self):
        self.m["applicationDecisions"][0]["queuedReads"]=0
        with self.assertRaises(InvalidRun):self.runaudit()
    def test_reaudit_keeps_full_window_failure_and_short_diagnostic_distinct(self):
        session=SimpleNamespace(manifest={})
        self.write();native_stability(session,self.p,self.verified,allow_legacy=True)
        self.assertEqual(session.manifest["v004Stability"]["status"],"passed")
        self.m["nativeGenerationPosts"]=0;self.write()
        with self.assertRaisesRegex(InvalidRun,"sustained window did not meet"):
            native_stability(session,self.p,self.verified,allow_legacy=True)
        self.assertEqual(session.manifest["v004Stability"]["status"],"failed")
        self.verified["secondsPerCycle"]=15;del self.rows[4:-1];self.m.update(seconds=15,nativeGenerationPosts=4);self.write()
        native_stability(session,self.p,self.verified,allow_legacy=True)
        self.assertEqual(session.manifest["v004Stability"]["status"],"short-diagnostic")
        self.assertFalse(session.manifest["v004Stability"]["sustainedWindowThresholdsPassed"])
    def test_historical_lifecycle_without_v004_shape_not_certified(self):
        session=SimpleNamespace(manifest={})
        for key in ("applicationDecisions","nativeGenerationPosts"):del self.m[key]
        self.write();native_stability(session,self.p,self.verified,allow_legacy=True)
        self.assertEqual(session.manifest["v004Stability"]["status"],"legacy-lifecycle-only")
        self.assertIsNone(session.manifest["v004Stability"]["sustainedWindowThresholdsPassed"])
        self.rows[0][1]["v004WindowAccounting"]=1;self.write()
        with self.assertRaisesRegex(InvalidRun,"two application outcomes"):
            native_stability(session,self.p,self.verified,allow_legacy=True)
