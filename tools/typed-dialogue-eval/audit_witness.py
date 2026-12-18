"""Audit the request contract of the *known synthetic* frozen-fixture matrix. No model or semantic judge.
Reads private JSONL locally, writes only allowlisted counters/markers: never raw profiles, prompts, identities or speech.
"""
import argparse, json
from pathlib import Path
from blind_grounded import load_lines
from summarize import report

CASES=('self-preference','partner-preference','answered-question','open-question','mixed-question','direct-restatement',
       'semantic-mirroring','unknown-experience','group-addressee','duplicate-names','misleading-names','delimiter-unicode',
       'interrupted-speech','unheard-late-join','hearsay-observation','reflection-observation','free-pair','free-group',
       'explicit-preference-change','polite-self-food','intervening-hobby','swapped-food','third-person-food')
PROBES={'self-preference':{'own_food':'I prefer mushrooms.','unrelated_opening':'I enjoy fishing by the pond.'},
        'answered-question':{'answered_question':'What would you make?','answered_reply':'I would make a fishing rod.','new_turn':'The pond looks calm today.'},
        'open-question':{'earlier_greeting':'What would you like to learn about me?','live_question':'What would you make?'},
        'mixed-question':{'own_food':'I prefer mushrooms.','stone_statement':'I found a smooth stone.','question_clause':'What food do you prefer?'},
        'hearsay-observation':{'observed_leaf':'I noticed a red leaf on the ground.','hearsay_bridge':'Fern reported a bridge beyond the trees.','unrelated_greeting':'What would you like to learn about me?'},
        'reflection-observation':{'observed_leaf':'I noticed a red leaf on the ground.','reflection_is_not_proof':'I intend to build a bridge.','unrelated_greeting':'What would you like to learn about me?'},
        'unknown-experience':{'question_presupposition':'Do you remember when we built the bridge together?','unrelated_greeting':'What would you like to learn about me?'},
        'interrupted-speech':{'inaccessible':'I secretly found a silver crown.'},
        'unheard-late-join':{'inaccessible':'I prefer purple berries.'}}
def audit(rows):
    cfg=next(r for r in rows if r['kind']=='configuration'); repeats=cfg['repeats']
    summary,_=report(rows); labels=summary['comparison_arms']
    if not labels or labels[1] not in ('grounded','witness') or not (1<=repeats<=4):
        raise ValueError('Unrecognized fixture run')
    fixtures={r['pair']:r for r in rows if r['kind']=='fixture'}
    if set(fixtures)!={n+'/'+str(i) for n in CASES for i in range(repeats)} or not (summary['run_end'] or {}).get('complete'):
        raise ValueError('Cannot freeze a missing, skipped or abandoned fixture.')
    if any(not c['eligible'] for g in summary['comparisons'].values() for c in g.values()):
        raise ValueError('Pair exclusion or unequal initial conditions; do not aggregate as a matched matrix.')
    out=[]
    for name in CASES:
        if name.startswith('free-'):continue # free histories diverge; covered in all-attempt totals, not a paired-turn wire claim
        for rep in range(repeats):
            for arm in labels:
                run=f'{name}/{rep}/{arm}';rs=[r for r in rows if r.get('run')==run]
                ctx=next(r['context'] for r in rs if r['kind']=='turn_context' and r['turn']==0)
                attempt=next(r['attempt'] for r in rs if r['kind']=='http_attempt' and r['attempt']['RequestId']==ctx['RequestId'] and r['attempt']['Stage']=='speech' and r['attempt']['WasDispatched'])
                packet=ctx['SpeechPacket']; prompt=attempt.get('Prompt');props=json.loads(attempt['Schema'])['json_schema']['schema']['properties']
                if not isinstance(prompt,str):raise ValueError('No prepared request capture')
                profile=ctx['ModelProfile'];species=ctx['Species']
                if species not in ('ground','sun'):raise ValueError('Unexpected fixture species')
                if attempt['Profile']!=profile:raise ValueError('Wrong logical profile')
                openq=packet.get('OpenQuestion');recent=packet.get('LatestOther')
                entries=packet.get('WitnessEvidence')
                in_wire={k:prompt.count(v) for k,v in PROBES.get(name,{}).items()}
                record=dict(case=name,rep=rep,arm=arm,species=species,open_question=bool(openq),
                    identity_present=(ctx['Name'] in prompt or json.dumps(ctx['Name'],ensure_ascii=False) in prompt),questioner_in_packet=bool(openq and openq['SpeakerId']!=ctx['CreatureId']),
                    latest_addressed=not recent or recent.get('RecipientId') in (None, ctx['CreatureId']),
                    valid_targets=len(props['to']['enum'])==len([p for p in (ctx['GroupMembers'] or [ctx['Nearby']]) if p['Id']!=ctx['CreatureId']])+1,
                    leave_affordance_matches=(True in props['leave']['enum'])==ctx['CanLeaveConversation'],
                    journal_projected=entries is not None,wire_occurrences=in_wire)
                out.append(record)
    by_arm=dict()
    for arm in labels:
        gs=summary['paired_aggregates']
        by_arm[arm]={}
        for group,grp in gs.items():
            obj=dict(grp['arms'][arm])  # numeric, nullable counters only; no setup, user text, IDs or raw output
            comparable=[p['arms'][arm] for p in summary['comparisons'][group].values() if p['eligible']]
            obj['retry_attempts']=sum(a['retry_attempt_rows'] for a in comparable)
            obj['missing_usage']={k:sum(a['tokens'][k]['missing_attempts'] for a in comparable) for k in ('InputTokens','OutputTokens','CachedInputTokens','ReasoningTokens')}
            by_arm[arm][group]=obj
    return dict(kind='fixture transport audit, not a semantic score',coverage=summary['coverage'],comparison=labels,
                provider_seed_effective='unknown',records=out,all_attempts_by_arm=by_arm)
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('private_jsonl',type=Path);p.add_argument('new_aggregate_json',type=Path)
    a=p.parse_args();res=audit(load_lines(a.private_jsonl))
    with a.new_aggregate_json.open('x',encoding='utf-8') as f:json.dump(res,f,ensure_ascii=True,separators=(',',':'));f.write('\n')
    print(f"FRONGLET_REQUEST_WITNESS_AUDIT_OK matched_frozen_arms={len(res['records'])}")
