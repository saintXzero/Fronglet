#!/usr/bin/env python3
"""Offline analysis of private JSONL. No model calls, no semantic auto-grading."""
import argparse
import collections
import csv
import json
import math
from pathlib import Path


def count_by(values):
    return dict(sorted(collections.Counter(values).items()))


def dist(values):
    values = sorted(x for x in values if isinstance(x, (int, float)) and math.isfinite(x))
    if not values:
        return {'n': 0, 'p50': None, 'p95': None, 'max': None}
    return {'n': len(values), 'p50': values[math.ceil(len(values)*.5)-1],
            'p95': values[math.ceil(len(values)*.95)-1], 'max': values[-1]}


def usage(attempts, key, complete):
    values = [a.get(key) for a in attempts]
    known = [v for v in values if type(v) is int and v >= 0]
    return {'reported_subtotal': sum(known), 'known_attempts': len(known),
            'missing_attempts': len(values)-len(known),
            'complete_total': sum(known) if complete and len(known)==len(values) else None}


def time_usage(attempts, key, complete):
    values = [a.get(key) for a in attempts]
    known = [v for v in values if type(v) in (float,int) and math.isfinite(v) and v >= 0]
    return {'observed_subtotal_ms': sum(known), 'known_attempts': len(known),
            'missing_attempts': len(values)-len(known),
            'complete_total_ms': sum(known) if complete and len(known)==len(values) else None}


def ratio(total, count, complete=True):
    return total/count if complete and total is not None and count else None


def normalize(text):
    return ' '.join((text or '').casefold().split()).strip('.,!?')


def summarize_arm(rows):
    contexts = {r['context']['RequestId']: r for r in rows if r['kind']=='turn_context'}
    results = [r for r in rows if r['kind']=='turn_result']
    deliveries = {r['RequestId']: r for r in rows if r['kind']=='delivery_result'}
    discards = [r for r in rows if r['kind']=='discarded_result']
    attempts = [r['attempt'] for r in rows if r['kind']=='http_attempt']
    dispatched = [a for a in attempts if a.get('WasDispatched') is True]
    end = next((r for r in reversed(rows) if r['kind']=='arm_end'), {})
    trace_complete = (end.get('traceComplete') is True and end.get('drained') is True
                      and end.get('usage', {}).get('HttpRequests') == len(dispatched))
    # Cost and disposition denominators must include all queued requests, not
    # merely the requests for which a final result happened to be printed.
    result_ids = [r['RequestId'] for r in results+discards]
    correlated = (len(result_ids)==len(set(result_ids))==len(contexts)==end.get('queued')
                  and set(result_ids)==set(contexts)
                  and all(a.get('RequestId') in contexts for a in attempts))
    complete = trace_complete and correlated and end.get('bindingStable') is True
    token = {key:usage(dispatched,key,trace_complete) for key in
             ('InputTokens','OutputTokens','ReasoningTokens','CachedInputTokens')}
    visible = []
    for a in dispatched:
        o, r = a.get('OutputTokens'), a.get('ReasoningTokens')
        visible.append({'visible': o-r if type(o) is int and type(r) is int and o>=r>=0 else None})
    token['VisibleOutputTokens'] = usage(visible, 'visible',trace_complete)
    complete_input,complete_output = token['InputTokens']['complete_total'],token['OutputTokens']['complete_total']
    total = complete_input+complete_output if complete and complete_input is not None and complete_output is not None else None
    accepted = [r for r in results if r.get('applied') is True]
    accepted_speech = [r for r in accepted if (r.get('Decision') or {}).get('Action')=='speak']
    known_delivery = [r for r in accepted_speech if r['RequestId'] in deliveries]
    delivered = [r for r in known_delivery if deliveries[r['RequestId']].get('deliveredToOther') is True]
    # A missing delivery row is censored, not a failed meal/speech. Explicit
    # pending at the presentation tick cap is also not a known final outcome.
    censored = [r for r in accepted_speech if r['RequestId'] not in deliveries
                or (deliveries[r['RequestId']].get('line') or {}).get('Delivery') not in ('delivered','interrupted')]
    delivery_complete = complete and not censored
    http_ms = time_usage(dispatched,'HttpMilliseconds',complete)
    attempt_ms = time_usage(dispatched,'AttemptMilliseconds',complete)
    first = next((r for r in rows if r['kind']=='turn_context' and r.get('turn')==0),{})
    first_context = first.get('context',{})
    budgets = [a.get('Budget') for a in attempts if isinstance(a.get('Budget'),dict)]
    prior = {(a.get('RequestId'),a.get('Stage'),a.get('Attempt')): a for a in attempts}
    retries = [a for a in attempts if (a.get('Attempt') or 0)>1]
    causes = [prior.get((a.get('RequestId'),a.get('Stage'),a['Attempt']-1),{}).get('Outcome','unknown') for a in retries]
    # Exact lexical comparisons only; a valid direct answer can repeat an own report.
    review = []
    for r in results:
        c = contexts.get(r['RequestId'],{}); context=c.get('context',{}); text=(r.get('Decision') or {}).get('Message') or ''
        heard=c.get('knownDelivered',[]); norm=normalize(text)
        same = [l.get('Id') for l in heard if len(norm)>=20 and normalize(l.get('Text'))==norm]
        d=deliveries.get(r['RequestId'],{}); question=context.get('TurnState') or {}; packet=context.get('SpeechPacket') or {}
        review.append({'run':r['run'],'turn':r['turn'],'request_id':r['RequestId'],'actor_id':r['CreatureId'],
                       'actor_name':context.get('Name'),'participants':context.get('GroupMembers'),'model_profile':context.get('ModelProfile'),
                       'message_id':r.get('messageId'),'recipient_id':(r.get('Decision') or {}).get('RecipientId'),
                       'applied':r.get('applied'),'delivered_to_other':d.get('deliveredToOther'),
                       'delivery':(d.get('line') or {}).get('Delivery'),'audience':(d.get('line') or {}).get('HeardBy'),
                       'error':r.get('Error'),'reply':text,'question_id':question.get('QuestionId'),
                       'questioner_id':question.get('QuestionerId'),'question':question.get('QuestionText'),
                       'response_attempted':question.get('ResponseAttempted'),'retrieval_need':question.get('RetrievalNeed'),'grounded_binding':c.get('groundedBinding'),'facts':question.get('Facts'),
                       'packet_open_question':packet.get('OpenQuestion'),'packet_latest_other':packet.get('LatestOther'),'packet_last_own':packet.get('LastOwn'),
                       'heard_message_ids':[l.get('Id') for l in heard],'heard_ledger':heard,
                       'actor_journal':c.get('actorJournal'),'offered_evidence':context.get('Evidence'),'reflection':c.get('MeditationSummary'),
                       'exact_match_ids_signal_only':same,'attribution_0_1_2':'','question_0_1_2':'',
                       'evidence_0_1_2':'','progression_0_1_2':'','naturalness_0_1_2':'','audience_0_1_2':'',
                       'review_evidence_ids_and_notes':''})
    return ({'trace_complete':trace_complete,'correlated':correlated,'complete':complete,
             'ended':end.get('ended'),'queued':end.get('queued'),'results':len(results),
             'initial_context_hash':first.get('contextHash'),'initial_species':first_context.get('Species'),
             'initial_packet_present':first_context.get('SpeechPacket') is not None if first else None,
             'contexts_missing_packet':sum(r['context'].get('SpeechPacket') is None for r in contexts.values()),
             'context_budget':{'known_attempt_budgets':len(budgets),'missing_attempt_budgets':len(attempts)-len(budgets),
                               'context_limited':sum(b.get('ContextLimited') is True for b in budgets),
                               'context_failures':count_by(a['Outcome'] for a in attempts if a.get('Outcome') in ('ContextBudget','ContextExceeded'))},
             'accepted_actions':len(accepted),'accepted_speech':len(accepted_speech),'accepted_non_speech':len(accepted)-len(accepted_speech),
             'rejected_or_error':len(results)-len(accepted),'provider_error_results':sum(bool(r.get('Error')) for r in results),
             'simulation_rejected_no_provider_error':sum(not r.get('applied') and not r.get('Error') for r in results),
             'discarded_results':len(discards),'missing_result_ids':sorted(set(contexts)-set(result_ids)),
             'delivered_to_other':len(delivered),'known_not_delivered':len(known_delivery)-len(delivered)-sum(r in known_delivery for r in censored),
             'censored_delivery':len(censored),'attempt_rows':len(attempts),'http_attempts':len(dispatched),
             'predispatch_outcomes':count_by(str(a.get('Outcome')) for a in attempts if not a.get('WasDispatched')),
             'dispatched_stages':count_by(str(a.get('Stage')) for a in dispatched),
             'dispatched_outcomes':count_by(str(a.get('Outcome')) for a in dispatched),'retry_attempt_rows':len(retries),
             'retry_previous_outcomes':count_by(causes),'provider_usage':end.get('usage'),
             'tokens':token,'complete_input_plus_output':total,
             'tokens_per_accepted_action':total/len(accepted) if total is not None and accepted else None,
             'tokens_per_accepted_speech':total/len(accepted_speech) if total is not None and accepted_speech else None,
             'tokens_per_delivered_to_other':ratio(total,len(delivered),delivery_complete),
             'http_attempts_per_accepted_speech':ratio(len(dispatched),len(accepted_speech),complete),
             'http_attempts_per_delivered_to_other':ratio(len(dispatched),len(delivered),delivery_complete),
             'latency_coverage':{'http':http_ms,'dispatched_attempt':attempt_ms},
             'http_ms_per_accepted_speech':ratio(http_ms['complete_total_ms'],len(accepted_speech)),
             'http_ms_per_delivered_to_other':ratio(http_ms['complete_total_ms'],len(delivered),delivery_complete),
             'attempt_ms_per_accepted_speech':ratio(attempt_ms['complete_total_ms'],len(accepted_speech)),
             'attempt_ms_per_delivered_to_other':ratio(attempt_ms['complete_total_ms'],len(delivered),delivery_complete),
             'latency_ms':{'turn_wall':dist([r.get('wallMilliseconds') for r in results]),
                           'queue':dist([(r.get('Timing') or {}).get('QueueMilliseconds') for r in results+discards]),
                           'permit_wait':dist([(r.get('Timing') or {}).get('PermitWaitMilliseconds') for r in results+discards]),
                           'model_wait':dist([(r.get('Timing') or {}).get('ModelWaitMilliseconds') for r in results+discards]),
                           'provider':dist([(r.get('Timing') or {}).get('ProviderMilliseconds') for r in results+discards]),
                           'http':dist([a.get('HttpMilliseconds') for a in dispatched]),
                           'attempt':dist([a.get('AttemptMilliseconds') for a in attempts])}},review)


def aggregate_pairs(group, labels=("canonical","typed")):
    # Sum all comparable pair costs, including failed replies and legitimate
    # closures, before dividing. Never average per-arm ratios or drop zero-denominator arms.
    eligible=[p for p in group.values() if p['eligible']]
    result={'eligible_pairs':len(eligible),'excluded_pairs':len(group)-len(eligible),'arms':{}}
    for arm in labels:
        arms=[p['arms'][arm] for p in eligible]
        a={k:sum(r[k] for r in arms) for k in ('http_attempts','accepted_actions','accepted_speech','delivered_to_other','censored_delivery','rejected_or_error','discarded_results')}
        known=all(r['complete_input_plus_output'] is not None for r in arms) and bool(arms)
        total=sum(r['complete_input_plus_output'] for r in arms) if known else None
        a['complete_input_plus_output']=total
        for name,denom in [('accepted_action','accepted_actions'),('accepted_speech','accepted_speech'),('delivered_to_other','delivered_to_other')]:
            a['tokens_per_'+name]=total/a[denom] if total is not None and a[denom] and (name!='delivered_to_other' or not a['censored_delivery']) else None
        for key in ('InputTokens','OutputTokens','ReasoningTokens','CachedInputTokens','VisibleOutputTokens'):
            known_totals=[r['tokens'][key]['complete_total'] for r in arms]
            a[key+'_complete_total']=sum(known_totals) if known_totals and all(v is not None for v in known_totals) else None
        a['http_attempts_per_accepted_speech']=ratio(a['http_attempts'],a['accepted_speech'])
        a['http_attempts_per_delivered_to_other']=ratio(a['http_attempts'],a['delivered_to_other'],not a['censored_delivery'])
        for key,label in [('http','http'),('dispatched_attempt','attempt')]:
            values=[r['latency_coverage'][key]['complete_total_ms'] for r in arms]
            elapsed=sum(values) if values and all(v is not None for v in values) else None
            a[label+'_complete_total_ms']=elapsed
            a[label+'_ms_per_accepted_speech']=ratio(elapsed,a['accepted_speech'])
            a[label+'_ms_per_delivered_to_other']=ratio(elapsed,a['delivered_to_other'],not a['censored_delivery'])
        result['arms'][arm]=a
    return result


def report(rows):
    config=next((r for r in rows if r['kind']=='configuration'),{})
    schema2=config.get('schema')==2
    labels=(config.get('controlArm'),config.get('candidateArm')) if schema2 else ('canonical','typed')
    valid_labels=labels in (('canonical','typed'),('canonical','task-card'),('typed','task-card'),('canonical','grounded'),('typed','grounded'),('task-card','grounded')) or (labels[0] in ('canonical','typed','task-card','grounded') and labels[1]=='witness')
    if not valid_labels:
        # Keep individual arm evidence visible; never guess a comparison.
        labels=('canonical','typed')
    arms=collections.defaultdict(list); fixtures={}; ends={}; skipped=[]; review=[]; out={}
    for r in rows:
        if r['kind']=='fixture':fixtures[r['pair']]=r
        elif r['kind']=='pair_end':ends[r['pair']]=r
        elif r['kind']=='pair_skipped':skipped.append(r)
        if 'run' in r:arms[r['run']].append(r)
    for name,records in arms.items():
        out[name], sheet=summarize_arm(records)
        for item in sheet:
            item['rubric']=fixtures.get(name.rsplit('/',1)[0],{}).get('Rubric','')
        review.extend(sheet)
    comparisons={'frozen':{},'free':{}}
    for pair,f in fixtures.items():
        candidates={arm:out.get(pair+'/'+arm) for arm in labels}
        end=ends.get(pair,{})
        reasons=list(end.get('exclusions') or [])
        if not valid_labels:reasons.append('unrecognized comparison labels')
        if end.get('complete') is not True:reasons.append('missing or incomplete pair_end')
        for label,a in candidates.items():
            if a is None or not a['complete']:reasons.append(label+': missing or incomplete trace/disposition/binding')
        if schema2:
            if (f.get('controlArm'),f.get('candidateArm'))!=labels:reasons.append('fixture comparison labels mismatch')
            initial=end.get('firstContextHash')
            if not initial or any(a is None or a['initial_context_hash']!=initial for a in candidates.values()):
                reasons.append('missing or mismatched first context hash')
            starts=[]
            for label,a in candidates.items():
                start=next((r for r in arms.get(pair+'/'+label,[]) if r['kind']=='arm_start'),{})
                starts.append(start)
                if not start or start.get('sameBindings') is not True or start.get('arm')!=label or start.get('snapshotHash')!=f.get('snapshotHash') or start.get('requestedSeed')!=f.get('requestedSeed'):
                    reasons.append(label+': unmatched snapshot, requested seed or binding')
                if labels[1] in ('task-card','grounded','witness') and (not a or a['initial_packet_present'] is not True or a['contexts_missing_packet']):
                    reasons.append(label+': missing speech packet (would use fallback)')
                if labels[1]=='witness' and any(r['kind']=='turn_context' and not isinstance(((r.get('context') or {}).get('SpeechPacket') or {}).get('WitnessEvidence'),list) for r in arms.get(pair+'/'+label,[])):
                    reasons.append(label+': missing witness capture')
            if any(not start.get('bindings') for start in starts) or starts[0].get('bindings')!=starts[1].get('bindings'):
                reasons.append('missing or unequal observed initial runtime bindings')
        eligible=not reasons
        # Do not silently drop non-comparable rows. Free runs are independent
        # trajectories after the common start, not paired per-turn contexts.
        comparisons['free' if f.get('free') else 'frozen'][pair]={'eligible':eligible,'arms':candidates,'exclusion_reasons':reasons,'order':f.get('order')}
    expected=config.get('expectedPairs')
    coverage={'expected_pairs':expected,'recorded_fixtures':len(fixtures),'explicit_skips':len(skipped),
              'unstarted_or_unrecorded_pairs':max(0,expected-len(fixtures)-len(skipped)) if type(expected) is int else None}
    return {'comparison_arms':list(labels) if valid_labels else None,'coverage':coverage,'run_end':next((r for r in reversed(rows) if r['kind']=='run_end'),None),
            'run_errors':[r for r in rows if r['kind']=='run_error'],
            'inventory_after':next((r for r in reversed(rows) if r['kind']=='inventory_after'),None),
            'skipped_pairs':skipped,'arms':out,'comparisons':comparisons,
            'paired_aggregates':{group:aggregate_pairs(pairs,labels) for group,pairs in comparisons.items()},
            'interpretation':'Observed tokens include all dispatched attempts; reasoning/cached are subsets, not additive. Missing usage stays unknown. No automatic semantic or efficiency acceptance.'},review


def main():
    p=argparse.ArgumentParser();p.add_argument('jsonl',type=Path);p.add_argument('--out',type=Path,required=True,help='new private directory for report.json and review.csv');a=p.parse_args()
    rows=[];bad=[]
    with a.jsonl.open(encoding='utf-8-sig') as f:
        for i,line in enumerate(f,1):
            try:
                value=json.loads(line)
                if not isinstance(value,dict) or 'kind' not in value:raise ValueError('missing kind')
                rows.append(value)
            except (ValueError,TypeError) as e:bad.append({'line':i,'error':str(e)})
    summary,sheet=report(rows);summary['malformed_rows']=bad
    if bad:
        # Any malformed data can hide a cost attempt or outcome. Preserve
        # subtotals but disallow pair comparisons and exact ratio claims.
        for group in summary['comparisons'].values():
            for pair in group.values():
                pair['eligible']=False;pair['exclusion_reasons'].append('malformed input row')
        for arm in summary['arms'].values():
            arm['complete']=False
            arm['complete_input_plus_output']=None
            for u in arm['tokens'].values():u['complete_total']=None
            for value in arm['latency_coverage'].values():value['complete_total_ms']=None
            for key in list(arm):
                if key.startswith('tokens_per_') or '_per_' in key:arm[key]=None
        summary['paired_aggregates']={group:aggregate_pairs(pairs,summary['comparison_arms'] or ('canonical','typed')) for group,pairs in summary['comparisons'].items()}
    a.out.mkdir(parents=True,exist_ok=False)
    (a.out/'report.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    with (a.out/'review.csv').open('w',newline='',encoding='utf-8-sig') as f:
        cols=list(sheet[0]) if sheet else ['request_id','review_evidence_ids_and_notes']
        w=csv.DictWriter(f,fieldnames=cols);w.writeheader()
        for row in sheet:
            # Keep raw JSONL as authoritative. Spreadsheet-safe display of raw text.
            cells={k:json.dumps(v,ensure_ascii=False) if isinstance(v,(list,dict)) else v for k,v in row.items()}
            w.writerow({k:("'"+v if isinstance(v,str) and v.lstrip().startswith(('=','+','-','@')) else v) for k,v in cells.items()})
    print(f'{len(rows)} rows; {len(sheet)} responses for human review; {len(bad)} malformed rows')
    return 1 if bad else 0


if __name__=='__main__':raise SystemExit(main())
