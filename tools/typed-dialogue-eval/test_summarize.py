"""Synthetic accounting-only data. Not Fronglet model outputs or measurements."""
import unittest
import copy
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


def comparison(control='canonical', candidate='task-card', free=False):
    """Schema-2 matched artificial records; no actual model output."""
    labels=[control,candidate]
    rows=[{'kind':'configuration','schema':2,'controlArm':control,'candidateArm':candidate,'expectedPairs':2},
          {'kind':'fixture','pair':'p','free':free,'controlArm':control,'candidateArm':candidate,
           'snapshotHash':'snapshot','requestedSeed':42,'order':labels}]
    for label in labels:
        run='p/'+label
        rows.append({'kind':'arm_start','run':run,'arm':label,'pair':'p','sameBindings':True,'snapshotHash':'snapshot','requestedSeed':42,'bindings':['exact']})
        for r in copy.deepcopy(arm()):
            r['run']=run
            if r['kind']=='turn_context':
                r['contextHash']='common' if r['turn']==0 else label+'-diverged'
                r['context'].update({'Species':'ground','SpeechPacket':{'Window':[]}})
            if r['kind']=='http_attempt':
                r['attempt'].update({'AttemptMilliseconds':30,'Budget':{'ContextLimited':False}})
            rows.append(r)
    rows.append({'kind':'pair_end','pair':'p','complete':True,'firstContextHash':'common','exclusions':[]})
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

    def test_both_task_card_controls_and_separate_free(self):
        for control in ('canonical','typed'):
            for free in (False,True):
                s,_=report(comparison(control, free=free))
                group='free' if free else 'frozen'
                self.assertEqual(s['comparison_arms'],[control,'task-card'])
                self.assertTrue(s['comparisons'][group]['p']['eligible'])
                self.assertEqual(s['paired_aggregates'][group]['eligible_pairs'],1)
                self.assertEqual(s['paired_aggregates'][group]['arms']['task-card']['tokens_per_delivered_to_other'],463)
                self.assertEqual(s['paired_aggregates'][group]['arms']['task-card']['http_attempts_per_delivered_to_other'],5)
                self.assertEqual(s['paired_aggregates'][group]['arms']['task-card']['attempt_ms_per_delivered_to_other'],150)
                self.assertEqual(s['coverage']['unstarted_or_unrecorded_pairs'],1)
    def test_schema2_context_mismatch_excludes(self):
        rows=comparison()
        next(r for r in rows if r.get('run')=='p/task-card' and r['kind']=='turn_context')['contextHash']='wrong'
        s,_=report(rows)
        pair=s['comparisons']['frozen']['p']
        self.assertFalse(pair['eligible'])
        self.assertIn('missing or mismatched first context hash',pair['exclusion_reasons'])
    def test_schema2_missing_packet_and_changed_binding(self):
        rows=comparison('typed')
        next(r for r in rows if r.get('run')=='p/task-card' and r['kind']=='turn_context')['context']['SpeechPacket']=None
        next(r for r in rows if r.get('run')=='p/typed' and r['kind']=='arm_start')['sameBindings']=False
        s,_=report(rows);pair=s['comparisons']['frozen']['p']
        self.assertFalse(pair['eligible'])
        self.assertTrue(any('missing speech packet' in v for v in pair['exclusion_reasons']))
        self.assertTrue(any('binding' in v for v in pair['exclusion_reasons']))
    def test_observed_latency_and_budget_unknown_are_not_zero(self):
        rows=comparison()
        target=next(r for r in rows if r.get('run')=='p/task-card' and r['kind']=='http_attempt')
        target['attempt']['AttemptMilliseconds']=None
        target['attempt']['Budget']={'ContextLimited':True}
        s,_=report(rows);a=s['arms']['p/task-card']
        self.assertEqual(a['latency_coverage']['dispatched_attempt']['missing_attempts'],1)
        self.assertEqual(a['latency_coverage']['dispatched_attempt']['observed_subtotal_ms'],120)
        self.assertIsNone(a['attempt_ms_per_delivered_to_other'])
        self.assertIsNone(s['paired_aggregates']['frozen']['arms']['task-card']['attempt_ms_per_delivered_to_other'])
        self.assertEqual(a['http_ms_per_delivered_to_other'],100)
        self.assertEqual(a['context_budget']['context_limited'],1)
        self.assertEqual(a['http_attempts_per_delivered_to_other'],5)
    def test_no_unknown_label_comparison(self):
        rows=comparison()
        rows[0]['candidateArm']='unrecognized'
        s,_=report(rows)
        self.assertIsNone(s['comparison_arms'])
        self.assertFalse(s['comparisons']['frozen']['p']['eligible'])

if __name__=='__main__':unittest.main(verbosity=2)
