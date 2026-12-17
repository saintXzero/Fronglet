"""Synthetic scoring tests; no gameplay or model inference."""
import unittest
from blind_grounded import prepare, score
from test_summarize import comparison
from summarize import report

class Blinded(unittest.TestCase):
    def fixtures(self,free=False):
        rows=comparison('task-card','grounded',free=free)
        # One frozen decision per arm; retain all three correlated outcomes for free runs.
        if not free:
            rows=[r for r in rows if r.get('RequestId',r.get('context',r.get('attempt',{})).get('RequestId','a'))=='a']
            for r in rows:
                if r['kind']=='arm_end':r['queued']=1;r['usage']['HttpRequests']=3
        return rows
    def test_blind_clean_adds_all_attempts(self):
        rows=self.fixtures();k,items=prepare(rows,51)
        self.assertEqual(len(items),2);self.assertEqual({i['kind'] for i in items},{'frozen'})
        self.assertTrue(all('label' not in i for i in items));self.assertNotEqual(k['keys']['R0001']['label'],k['keys']['R0002']['label'])
        sheet=[dict(id=i,kind='frozen',owner='1',relevance='1',grounding='1',no_invented_experience='1') for i in k['keys']]
        s=score(k,sheet);self.assertFalse(s['all_prespecified_pairs_complete'])
        self.assertEqual(s['matched_observed_only']['grounded']['tokens_per_clean_frozen'],308)
        sheet[0]['grounding']='';s=score(k,sheet);self.assertIsNone(s['matched_observed_only'][k['keys'][sheet[0]['id']]['label']]['clean_fraction'])
    def test_grounded_labels_all_controls(self):
        for control in ('canonical','typed','task-card'):
            stats,_=report(comparison(control,'grounded'));self.assertEqual(stats['comparison_arms'],[control,'grounded'])
    def test_reject_is_failure_not_missing_or_crash(self):
        rows=self.fixtures()
        for r in rows:
            if r.get('run')=='p/grounded' and r['kind']=='turn_result':r.update(applied=False,Decision=None,Error='InvalidSpeech')
            if r.get('run')=='p/grounded' and r['kind']=='delivery_result':r.update(deliveredToOther=False,line=None)
        key,items=prepare(rows,1);out=score(key,[dict(id=x['review_id'],kind='frozen') for x in items])
        g=out['matched_observed_only']['grounded'];self.assertEqual((g['frozen'],g['not_delivered'],g['clean_fraction']),(1,1,0));self.assertIsNone(g['tokens_per_clean_frozen'])
    def test_free_episodes_not_paired_per_turn(self):
        key,items=prepare(self.fixtures(True),2);self.assertEqual(len(items),2)
        out=score(key,[dict(id=x['review_id'],kind='free',progression='1',no_semantic_loop='0') for x in items])
        g=out['matched_observed_only']['grounded'];self.assertEqual((g['free_episodes'],g['frozen']),(1,0))
        self.assertEqual(g['progression'],dict(rated=1,yes=1,unrated=0));self.assertEqual(g['natural_exit']['unrated'],1)
        with self.assertRaises(ValueError):score(key,[])
if __name__=='__main__':unittest.main(verbosity=2)
