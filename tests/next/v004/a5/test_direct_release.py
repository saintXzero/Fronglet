"""Parser controls for current adapter disposition and legacy log replay."""
import sys,tempfile,unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[4]/"tools"/"next-acceptance"))
from audit import InvalidRun
from run import direct_receipts,failed_process_evidence

class DirectRelease(unittest.TestCase):
    owned="FRONGLET_DIRECT_LLAMA_RELEASE port=12345 mode=owned outcome=owned-exited remote_quiescence_proven=True"
    bound="FRONGLET_DIRECT_LLAMA_RELEASE port=12345 mode=borrowed outcome=borrowed-untouched remote_quiescence_proven=False"
    full=" local_requests_drained=True owned_exit_confirmed=True had_uncertain_dispatch=True borrowed_reuse_blocked=False"
    clear=" local_requests_drained=True owned_exit_confirmed=False had_uncertain_dispatch=False borrowed_reuse_blocked=False"

    def setUp(self):
        d=tempfile.TemporaryDirectory();self.addCleanup(d.cleanup);self.p=Path(d.name)/"native.log"

    def setlog(self,mode,release):
        self.mode={12345:mode}
        self.p.write_text("\n".join(("FRONGLET_NEXT_CYCLE_BEGIN 1",f"FRONGLET_DIRECT_LLAMA_READY port=12345 mode={mode} slots=2 context=8192",release,"FRONGLET_NEXT_CYCLE_END 1")),encoding="utf-8")

    def test_original_and_current_receipt(self):
        self.setlog("owned",self.owned)
        self.assertEqual(direct_receipts(self.p,1,self.mode),[dict(cycle=1,ownedExited=1,borrowedUntouched=0)])
        self.setlog("owned",self.owned+self.full)
        r=direct_receipts(self.p,1,self.mode)[0]
        self.assertEqual((r["ownedExited"],r["extendedReleaseMarkers"],r["hadUncertainDispatch"],r["borrowedReuseBlocked"]),(1,1,1,0))
        failure=failed_process_evidence(self.p,self.mode)
        self.assertIsNone(failure["cleanupProven"])
        self.assertEqual((failure["invalidMarkers"],failure["cycles"][0]["verifiedOwnedExitMarkers"]),(0,1))

    def test_borrowed_local_drain_is_not_quiescence(self):
        self.setlog("borrowed",self.bound+self.clear)
        self.assertEqual(direct_receipts(self.p,1,self.mode)[0]["borrowedUntouched"],1)
        self.setlog("borrowed",self.bound+" local_requests_drained=True owned_exit_confirmed=False had_uncertain_dispatch=True borrowed_reuse_blocked=True")
        r=direct_receipts(self.p,1,self.mode)[0]
        self.assertEqual((r["ownedExited"],r["borrowedUntouched"],r["hadUncertainDispatch"],r["borrowedReuseBlocked"]),(0,1,1,1))

    def test_no_trailing_text_truncated_bool_or_unproven_disposition(self):
        for tail in (" local_requests_drained=True",self.full+" unexpected=True",self.full+" local_requests_drained=True",
                     self.full.replace("owned_exit_confirmed=True","owned_exit_confirmed=False"),
                     self.full.replace("local_requests_drained=True","local_requests_drained=False"),
                     self.full.replace("had_uncertain_dispatch=True","had_uncertain_dispatch=TRUE"),
                     self.full.replace("borrowed_reuse_blocked=False","borrowed_reuse_blocked=True")):
            with self.subTest(tail=tail):
                self.setlog("owned",self.owned+tail)
                with self.assertRaises(InvalidRun):direct_receipts(self.p,1,self.mode)
                r=failed_process_evidence(self.p,self.mode)
                self.assertEqual((r["invalidMarkers"],r["cycles"][0]["verifiedOwnedExitMarkers"]),(1,0))
        self.setlog("borrowed",self.bound+self.clear.replace("had_uncertain_dispatch=False","had_uncertain_dispatch=True"))
        with self.assertRaises(InvalidRun):direct_receipts(self.p,1,self.mode)
