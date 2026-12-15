"""Synthetic accounting-only data. Not Fronglet model outputs or measurements."""
import unittest
from summarize import report, summarize_arm, dist, aggregate_pairs


def attempt(r, stage='speech', n=1, outcome='validated', inp=100, out=20, reason=5, cache=10, sent=True):
    return {'kind':'http_attempt','run':'p/canonical','attempt':{'RequestId':r,'Stage':stage,'Attempt':n,'Outcome':outcome,'InputTokens':inp,'OutputTokens':out,'ReasoningTokens':reason,'CachedInputTokens':cache,'WasDispatched':sent,'HttpMilliseconds':20}}


def arm():
    rows=[]
    for r in ['a','b','c']:
        rows.append({'kind':'turn_context','run':'p/canonical','turn':len(rows),'context':{'RequestId':r},'knownDelivered':[]})
    rows += [attempt('a','social focus',inp=60,out=10),attempt('a',outcome='InvalidJson',inp=100,out=8),attempt('a',n=2,inp=110,out=20),attempt('b',inp=100,out=20),attempt('c',inp=30,out=5)]
    rows += [{'kind':'turn_result','run':'p/canonical','turn':0,'RequestId':'a','CreatureId':'actor','applied':True,'Decision':{'Action':'speak','Message':'A reply'}},
             {'kind':'delivery_result','run':'p/canonical','RequestId':'a','line':{'Delivery':'delivered'},'deliveredToOther':True},
             {'kind':'turn_result','run':'p/canonical','turn':1,'RequestId':'b','CreatureId':'actor','applied':False,'Decision':{'Action':'speak','Message':'Rejected'}},
             {'kind':'discarded_result','run':'p/canonical','RequestId':'c','Error':'Cancelled'},
             {'kind':'arm_end','run':'p/canonical','queued':3,'usage':{'HttpRequests':5},'traceComplete':True,'drained':True,'bindingStable':True}]
    return rows


class Accounting(unittest.TestCase):
    def test_total_includes_planner_retry_discard_rejection(self):
        s,_=summarize_arm(arm());self.assertEqual(s['http_attempts'],5);self.assertEqual(s['retry_previous_outcomes'],{'InvalidJson':1})
        self.assertEqual(s['complete_input_plus_output'],463);self.assertEqual(s['tokens_per_delivered_to_other'],463)
        self.assertEqual(s['discarded_results'],1);self.assertEqual(s['rejected_or_error'],1)
    def test_missing_usage(self):
        rows=arm();rows[4]['attempt']['InputTokens']=None
        s,_=summarize_arm(rows);self.assertEqual(s['tokens']['InputTokens']['missing_attempts'],1);self.assertIsNone(s['tokens_per_delivered_to_other'])
    def test_censored_delivery(self):
        rows=[r for r in arm() if r['kind']!='delivery_result'];s,_=summarize_arm(rows)
        self.assertEqual(s['censored_delivery'],1);self.assertIsNone(s['tokens_per_delivered_to_other']);self.assertEqual(s['tokens_per_accepted_speech'],463)
    def test_missing_discard(self):
        s,_=summarize_arm([r for r in arm() if r['kind']!='discarded_result']);self.assertFalse(s['correlated']);self.assertIsNone(s['complete_input_plus_output'])
    def test_predispatch_no_tokens_and_incomplete_trace(self):
        rows=arm();rows.insert(3,attempt('a','preflight',sent=False,inp=None,out=None));s,_=summarize_arm(rows)
        self.assertEqual(s['http_attempts'],5);self.assertEqual(s['tokens']['InputTokens']['complete_total'],400)
        rows[-1]['traceComplete']=False;s,_=summarize_arm(rows);self.assertIsNone(s['tokens']['OutputTokens']['complete_total'])
    def test_zero_denominator(self):
        rows=arm();rows[8]['applied']=False;s,_=summarize_arm(rows);self.assertIsNone(s['tokens_per_accepted_speech'])
    def test_unmatched_arm_not_eligible(self):
        s,_=report(arm()+[{'kind':'fixture','pair':'p','free':False},{'kind':'pair_end','pair':'p','complete':True}]);self.assertFalse(s['comparisons']['frozen']['p']['eligible'])
    def test_pair_aggregate_includes_failed_arm_cost(self):
        a,_=summarize_arm(arm()); b=dict(a,accepted_actions=0,accepted_speech=0,delivered_to_other=0)
        groups={'one':{'eligible':True,'arms':{'canonical':a,'typed':b}},'two':{'eligible':True,'arms':{'canonical':b,'typed':a}}}
        result=aggregate_pairs(groups);self.assertEqual(result['eligible_pairs'],2)
        self.assertEqual(result['arms']['canonical']['tokens_per_delivered_to_other'],926)
        b['complete_input_plus_output']=None;self.assertIsNone(aggregate_pairs(groups)['arms']['canonical']['tokens_per_accepted_speech'])
    def test_latency(self):
        self.assertEqual(dist([1,None,10,20,30]),{'n':4,'p50':10,'p95':30,'max':30});self.assertIsNone(dist([])['p95'])

if __name__=='__main__':unittest.main(verbosity=2)
