"""Accounting and capture-gate regressions, not semantic tests."""
import unittest
from summarize import report
from test_summarize import comparison
from blind_grounded import prepare
from audit_witness import audit

class WitnessAudit(unittest.TestCase):
    def make(self,arm='canonical',free=False):
        rows=comparison(arm,'witness',free=free)
        for r in rows:
            if r['kind']=='turn_context':r['context']['SpeechPacket']['WitnessEvidence']=[]
        return rows
    def test_controls(self):
        for label in ('canonical','typed','task-card','grounded'):
            s,_=report(self.make(label)); self.assertEqual(s['comparison_arms'],[label,'witness'])
            self.assertTrue(s['comparisons']['frozen']['p']['eligible'])
    def test_missing_capture_excluded(self):
        rs=self.make()
        next(r for r in rs if r['kind']=='turn_context' and r['run']=='p/witness')['context']['SpeechPacket'].pop('WitnessEvidence')
        s,_=report(rs);self.assertFalse(s['comparisons']['frozen']['p']['eligible'])
        self.assertIn('witness: missing witness capture',s['comparisons']['frozen']['p']['exclusion_reasons'])
    def test_missing_capture_control_also_excluded(self):
        rs=self.make('grounded',True)
        next(r for r in rs if r['kind']=='turn_context' and r['run']=='p/grounded')['context']['SpeechPacket']['WitnessEvidence']=None
        key,items=prepare(rs,42)
        self.assertFalse(items);self.assertIn('p',key['excluded'])
    def test_wrong_workload_is_not_a_wire_audit(self):
        with self.assertRaises((ValueError, KeyError)):
            audit(self.make('grounded'))
if __name__=='__main__':unittest.main()
