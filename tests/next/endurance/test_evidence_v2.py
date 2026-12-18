import copy
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/"tools/next-acceptance"))
from audit import audit, boundaries, decoded, InvalidRun, validate_negative
from source_identity import effective
from run import direct_receipts, process_inventory, failed_process_evidence

A="a"*64;B="b"*64
def count(profile,starts,ends,retries=0,hard=0):
    return dict(profile=profile,started=starts,finished=ends,retryStarted=retries,hardFailures=hard)
def sample():
    ids=[A,B]
    h=dict(evidenceRevision=2,sourceFingerprint=A,assemblySha256=B,coreAssemblySha256=A,selectedProfiles=ids,
           mode="live",backend="direct",directSpecSha256=A,synthetic=False,renderer="forward_plus",rendered=True,width=960,height=640,ground=1,sun=1,
           seconds=5,warmup=1,cycles=1,expectPreview=True,inputFingerprint=A,setupFingerprint=B,backgroundLoad="shared")
    w=dict(cycle=1,observedBackend="direct",actualPresentation="hd2d",requestBoundary=[count(A,3,2),count(B,0,0)],
           preview=True,imageW=960,imageH=640,internalWidth=1440,internalHeight=960)
    obs=dict(cycle=1,activePermits=1,peakPermits=2,permitLimit=2,graphicsObserved=False,graphicsBytes=None,externalModelAllocationBytes=None)
    m=dict(cycle=1,actualPresentation="hd2d",requestBoundary=[count(A,6,6,1),count(B,3,2)],observedProfileDigests=[B],profilesObservedInFlight=1,
           measuredHttpAttempts=6,measuredCompleted=4,validGraphicsSamples=0,seconds=5.1,simulatedSeconds=5,frames=22,rendered=True)
    r=dict(cycle=1,requestBoundary=[count(A,6,6,1),count(B,3,3)],worldReturnedToHub=True,schedulerGone=True,clientLockReleased=True,saveReload=True)
    return [("header",h),("window",w),("sample",obs),("measured",m),("retired",r),("footer",dict(success=True,complete=True,cycles=1))]
def write(p,rows):
    p.write_text("".join(json.dumps(dict(seq=i,version=1,kind=k,data=d))+"\n" for i,(k,d) in enumerate(rows,1)))
class Evidence(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup);self.p=Path(self.temp.name)
    def audit(self,rows):
        p=self.p/"s.jsonl";write(p,rows);return audit(p,native=True,background="shared")
    def test_provider_detach_in_every_native_cycle_not_inferred_from_scheduler(self):
        rows=sample();rows[0][1].update(evidenceRevision=3,cycles=2);rows[-1][1]["cycles"]=2
        rows[4][1]["hubProviderDetached"]=True
        second=copy.deepcopy(rows[1:-1])
        for _,fields in second:fields["cycle"]=2
        rows[-1:-1]=second
        self.assertEqual([r["hubProviderDetached"] for r in self.audit(rows)["cycles"]],[True,True])
        for bad in (False,None,1,"true"):
            rows[-2][1]["hubProviderDetached"]=bad
            with self.assertRaisesRegex(InvalidRun,"retired provider"):self.audit(rows)
        del rows[-2][1]["hubProviderDetached"]
        with self.assertRaisesRegex(InvalidRun,"retired provider"):self.audit(rows)
        self.assertIsNone(self.audit(sample())["cycles"][0]["hubProviderDetached"])  # historical v2 is unmeasured
    def test_exact_boundaries_count_crossing_requests_and_retries(self):
        row=self.audit(sample())["cycles"][0]
        self.assertEqual(row["httpByProfile"][0],dict(profile=A,inFlightAtStart=1,started=3,finished=4,retryStarted=1,inFlightAtEnd=0,startedDuringDrain=0,finishedDuringDrain=0,inFlightAfterDrain=0))
        self.assertEqual(row["httpByProfile"][1]["finishedDuringDrain"],1)
        self.assertEqual(row["profilesObservedInFlight"],1) # both real by event counters, only one sampled
    def test_missing_selected_profile_replaced_by_unrelated_is_rejected(self):
        for i,k in ((1,"requestBoundary"),(3,"requestBoundary"),(4,"requestBoundary")):
            s=sample();s[i][1][k][0]["profile"]="3"*64
            with self.assertRaises(InvalidRun):self.audit(s)
    def test_no_activity_on_one_profile_is_not_a_mixed_run(self):
        s=sample();s[3][1]["requestBoundary"][1]=count(B,0,0)
        with self.assertRaises(InvalidRun):self.audit(s)
    def test_framebuffer_not_proof_hd2d_or_backend(self):
        for i,k,v in ((1,"actualPresentation","original-2d"),(3,"actualPresentation","original-2d"),(1,"observedBackend","bionic")):
            s=sample();s[i][1][k]=v
            with self.assertRaises(InvalidRun):self.audit(s)
    def test_hard_kv_or_context_failure_in_drain_is_not_erased(self):
        s=sample();s[4][1]["requestBoundary"][0]["hardFailures"]=1
        with self.assertRaises(InvalidRun):self.audit(s)
    def test_zero_on_unavailable_sensor_rejected(self):
        for v in (0,-1):
            s=sample();s[2][1]["graphicsBytes"]=v
            with self.assertRaises(InvalidRun):self.audit(s)
    def test_unknown_external_and_internal_process_memory_not_interchangeable(self):
        s=sample();s[2][1]["processPrivateBytes"]=147;s[2][1]["externalModelAllocationBytes"]=None
        r=self.audit(s)["cycles"][0];self.assertEqual(r["processPrivateBytes"]["maximum"],147);self.assertIsNone(r["externalModelAllocationBytes"]["maximum"])
    def test_no_drain_or_duplicate_counter_or_wrong_attempt_total(self):
        for op in (lambda s:s[4][1]["requestBoundary"][1].update(finished=2),lambda s:s[3][1]["requestBoundary"][0].update(profile=B),lambda s:s[3][1].update(measuredHttpAttempts=7)):
            s=sample();op(s)
            with self.assertRaises(InvalidRun):self.audit(s)
    def test_malformed_duplicate_keys_or_receipts(self):
        with self.assertRaises(InvalidRun):decoded('{"cycle":2,"cycle":1}')
        s=sample();s[2],s[3]=s[3],s[2]
        with self.assertRaises(InvalidRun):self.audit(s)
    def test_legacy_actual_receipt_not_recertified_from_count_alone(self):
        s=sample();s[0][1].pop("evidenceRevision")
        with self.assertRaises(InvalidRun):self.audit(s)
    def test_original_and_final_match_entire_expected_inventory(self):
        p=self.p/"log"; rows=["FRONGLET_NEXT_CYCLE_BEGIN 1","FRONGLET_DIRECT_LLAMA_READY port=8200 mode=borrowed slots=2 context=8192",
                              "FRONGLET_DIRECT_LLAMA_RELEASE port=8200 mode=borrowed outcome=borrowed-untouched remote_quiescence_proven=False","FRONGLET_NEXT_CYCLE_END 1"]
        p.write_text("\n".join(rows))
        self.assertEqual(direct_receipts(p,1,{8200:"borrowed"})[0]["borrowedUntouched"],1)
        for exp in ({8200:"borrowed",8201:"owned"},{8201:"borrowed"},{8200:"owned"}):
            with self.assertRaises(InvalidRun):direct_receipts(p,1,exp)
        for changed in ([rows[0],rows[1],rows[1].replace("borrowed","owned"),*rows[2:]], [rows[0],rows[1]+" trailing",*rows[2:]], [*rows[:2],rows[2].replace("borrowed-untouched","owned-exited"),rows[3]]):
            p.write_text("\n".join(changed))
            with self.assertRaises(InvalidRun):direct_receipts(p,1,{8200:"borrowed"})
    def test_failed_partial_startup_never_turns_into_proven_cleanup(self):
        p=self.p/"failed.log";p.write_text("FRONGLET_NEXT_CYCLE_BEGIN 1\nFRONGLET_DIRECT_LLAMA_READY port=8200 mode=owned slots=2 context=8192\n")
        r=failed_process_evidence(p,{8200:"owned",8201:"borrowed"})
        self.assertIsNone(r["cleanupProven"]);self.assertFalse(r["accepted"])
        self.assertEqual((r["cycles"][0]["unobservedExpected"],r["cycles"][0]["observedReadyWithoutVerifiedDisposition"]),(1,1))
        with p.open("a") as f:f.write("FRONGLET_DIRECT_LLAMA_RELEASE port=8200 mode=owned outcome=owned-exited remote_quiescence_proven=True\n")
        r=failed_process_evidence(p,{8200:"owned",8201:"borrowed"})
        self.assertIsNone(r["cleanupProven"]);self.assertEqual(r["cycles"][0]["verifiedOwnedExitMarkers"],1)
    def test_shared_direct_port_counts_one_binding_not_two(self):
        p=self.p/"spec"; rows=[dict(RegistryId="g",Port=8200,Mode="owned"),dict(RegistryId="s",Port=8200,Mode="owned")]
        p.write_text(json.dumps(rows));self.assertEqual(process_inventory(p),{8200:"owned"})
        rows[1]["Mode"]="borrowed";p.write_text(json.dumps(rows))
        with self.assertRaises(InvalidRun):process_inventory(p)
    def test_dirty_source_staged_unstaged_new_file_delete_and_private_output(self):
        r=self.p/"repo";r.mkdir();src=r/"src";src.mkdir();p=src/"Example.cs";p.write_text("old")
        def git(*args):subprocess.run(["git","-C",str(r),*args],capture_output=True,check=True)
        git("init","-q");git("add","src/Example.cs");git("-c","user.name=test","-c","user.email=x@example.invalid","commit","-qm","fixture")
        first=effective(r);self.assertFalse(first["dirtyRuntimeInputs"])
        p.write_text("repair");dirty=effective(r);self.assertNotEqual(first["effectiveSha256"],dirty["effectiveSha256"]);self.assertEqual(first["gitHead"],dirty["gitHead"])
        git("add","src/Example.cs");self.assertEqual(effective(r),dirty)
        (src/"Extra.cs").write_text("extra");extra=effective(r);self.assertTrue(extra["dirtyRuntimeInputs"]);self.assertNotEqual(dirty["effectiveSha256"],extra["effectiveSha256"])
        p.unlink();missing=effective(r);self.assertNotEqual(missing["effectiveSha256"],extra["effectiveSha256"])
        (r/"private-save.sqlite").write_text("PRIVATE");self.assertEqual(missing,effective(r))
    def test_negative_requires_original_cancellation_and_final_cleanup(self):
        h=sample()[0][1];h.update(mode="mock",backend="mock",synthetic=True,rendered=False);p=self.p/"negative"
        rows=[("header",h),("window",{}),("failure",dict(error="OperationCanceledException",complete=False,worldMayNeedCleanup=True)),
              ("negative_cleanup",dict(expected="cancel-in-measurement",observed=True,scope="mock-client-hub",borrowedTermination=False)),
              ("footer",dict(success=False,complete=False,canceled=True))]
        write(p,rows);self.assertTrue(validate_negative(p,A)["cleanupObserved"])
        for idx,key,v in ((2,"error","IOException"),(3,"observed",False),(4,"success",True)):
            bad=copy.deepcopy(rows);bad[idx][1][key]=v;write(p,bad)
            with self.assertRaises(InvalidRun):validate_negative(p,A)

    def test_canceled_hub_requires_actual_detach_for_new_runs(self):
        h=sample()[0][1];h.update(evidenceRevision=3,mode="mock",backend="mock",synthetic=True,rendered=False);p=self.p/"neg3"
        cleanup=dict(expected="cancel-in-measurement",observed=True,scope="mock-client-hub",borrowedTermination=False)
        rows=[("header",h),("window",{}),("failure",dict(error="OperationCanceledException",complete=False,worldMayNeedCleanup=True)),
              ("negative_cleanup",cleanup),("footer",dict(success=False,complete=False,canceled=True))]
        for value in (None,False,1,True):
            if value is not None:cleanup["hubProviderDetached"]=value
            write(p,rows)
            if value is True:self.assertIs(validate_negative(p,A,require_provider_detach=True)["hubProviderDetached"],True)
            else:
                with self.assertRaisesRegex(InvalidRun,"retired provider"):validate_negative(p,A,require_provider_detach=True)
        h["evidenceRevision"]=2;del cleanup["hubProviderDetached"];write(p,rows)
        with self.assertRaisesRegex(InvalidRun,"evidence revision"):validate_negative(p,A,require_provider_detach=True)
