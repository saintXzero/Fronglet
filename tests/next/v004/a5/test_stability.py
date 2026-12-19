"""Deterministic raw-window controls. No model or personal data."""
import copy,json,sys,tempfile,unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[4]/"tools"/"next-acceptance"))
from audit import InvalidRun
from stability import analyze

class Stability(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup);self.p=Path(self.temp.name)/"native.jsonl"
        ids=["a"*64,"b"*64]; self.verified=dict(lane="native",mode="live",rendered=True,cycles=[dict(cycle=1,actualBackend="direct")])
        self.rows=[("header",dict(selectedProfiles=ids,warmup=60))]+[("sample",dict(cycle=1,elapsed=i*5+.05,pending=0,availablePhysicalMiB=2048,processPrivateBytes=100*1048576)) for i in range(360)]
        stats=[dict(profile=p,acceptedSpeech=4,accepted=8,rejected=0,cancelled=0,received=8,queuedReads=8,admissionMeanMs=5,providerReads=8,activeProviderMeanMs=15) for p in ids]
        self.m=dict(cycle=1,seconds=1800,p95LoopMs=16,applicationDecisions=stats,acceptedSpeech=8,nativeGenerationPosts=28,measuredInputTokens=120,measuredOutputTokens=40,measuredReasoningTokens=None,workloadTokensPerAcceptedSpeech=20)
        self.rows.append(("measured",self.m))
    def runaudit(self):
        with self.p.open("w") as f:
            for n,(k,d) in enumerate(self.rows):print(json.dumps(dict(kind=k,data=d,version=1,seq=n+1)),file=f)
        return analyze(self.p,self.verified)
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
        self.assertIsNone(self.runaudit()["cycles"][0]["allWorkloadTokensPerAppliedSpeech"])
    def test_invented_cost(self):
        self.m["workloadTokensPerAcceptedSpeech"]=1
        with self.assertRaises(InvalidRun):self.runaudit()
    def test_bad_profile(self):
        self.m["applicationDecisions"][1]["profile"]="a"*64
        with self.assertRaises(InvalidRun):self.runaudit()
    def test_null_generation_posts(self):
        self.m["nativeGenerationPosts"]=None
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
    def test_latency_coverage(self):
        self.m["applicationDecisions"][0]["queuedReads"]=0
        with self.assertRaises(InvalidRun):self.runaudit()
