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
    accepted_speech = [r for r in accepted if r.get('Decision',{}).get('Action')=='speak']
    known_delivery = [r for r in accepted_speech if r['RequestId'] in deliveries]
    delivered = [r for r in known_delivery if deliveries[r['RequestId']].get('deliveredToOther') is True]
    # A missing delivery row is censored, not a failed meal/speech. Explicit
    # pending at the presentation tick cap is also not a known final outcome.
    censored = [r for r in accepted_speech if r['RequestId'] not in deliveries
                or (deliveries[r['RequestId']].get('line') or {}).get('Delivery') not in ('delivered','interrupted')]
    delivery_complete = complete and not censored
    prior = {(a.get('RequestId'),a.get('Stage'),a.get('Attempt')): a for a in attempts}
    retries = [a for a in attempts if (a.get('Attempt') or 0)>1]
    causes = [prior.get((a.get('RequestId'),a.get('Stage'),a['Attempt']-1),{}).get('Outcome','unknown') for a in retries]
    # Exact lexical comparisons only; a valid direct answer can repeat an own report.
    review = []
    for r in results:
        c = contexts.get(r['RequestId'],{}); context=c.get('context',{}); text=r.get('Decision',{}).get('Message') or ''
        heard=c.get('knownDelivered',[]); norm=normalize(text)
        same = [l.get('Id') for l in heard if len(norm)>=20 and normalize(l.get('Text'))==norm]
        d=deliveries.get(r['RequestId'],{}); question=context.get('TurnState') or {}
        review.append({'run':r['run'],'turn':r['turn'],'request_id':r['RequestId'],'actor_id':r['CreatureId'],
                       'actor_name':context.get('Name'),'participants':context.get('GroupMembers'),'model_profile':context.get('ModelProfile'),
                       'message_id':r.get('messageId'),'recipient_id':r.get('Decision',{}).get('RecipientId'),
                       'applied':r.get('applied'),'delivered_to_other':d.get('deliveredToOther'),
                       'delivery':(d.get('line') or {}).get('Delivery'),'audience':(d.get('line') or {}).get('HeardBy'),
                       'error':r.get('Error'),'reply':text,'question_id':question.get('QuestionId'),
                       'questioner_id':question.get('QuestionerId'),'question':question.get('QuestionText'),
                       'response_attempted':question.get('ResponseAttempted'),'facts':question.get('Facts'),
                       'heard_message_ids':[l.get('Id') for l in heard],'heard_ledger':heard,
                       'actor_journal':c.get('actorJournal'),'offered_evidence':context.get('Evidence'),'reflection':c.get('MeditationSummary'),
                       'exact_match_ids_signal_only':same,'attribution_0_1_2':'','question_0_1_2':'',
                       'evidence_0_1_2':'','progression_0_1_2':'','naturalness_0_1_2':'','audience_0_1_2':'',
                       'review_evidence_ids_and_notes':''})
    return ({'trace_complete':trace_complete,'correlated':correlated,'complete':complete,
             'ended':end.get('ended'),'queued':end.get('queued'),'results':len(results),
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
             'tokens_per_delivered_to_other':total/len(delivered) if total is not None and delivery_complete and delivered else None,
             'latency_ms':{'turn_wall':dist([r.get('wallMilliseconds') for r in results]),
                           'queue':dist([(r.get('Timing') or {}).get('QueueMilliseconds') for r in results+discards]),
                           'permit_wait':dist([(r.get('Timing') or {}).get('PermitWaitMilliseconds') for r in results+discards]),
                           'model_wait':dist([(r.get('Timing') or {}).get('ModelWaitMilliseconds') for r in results+discards]),
                           'provider':dist([(r.get('Timing') or {}).get('ProviderMilliseconds') for r in results+discards]),
                           'http':dist([a.get('HttpMilliseconds') for a in dispatched]),
                           'attempt':dist([a.get('AttemptMilliseconds') for a in attempts])}},review)


def aggregate_pairs(group):
    # Sum all comparable pair costs, including failed replies and legitimate
    # closures, before dividing. Never average per-arm ratios or drop zero-denominator arms.
    eligible=[p for p in group.values() if p['eligible']]
    result={'eligible_pairs':len(eligible),'excluded_pairs':len(group)-len(eligible),'arms':{}}
    for arm in ('canonical','typed'):
        arms=[p['arms'][arm] for p in eligible]
        a={k:sum(r[k] for r in arms) for k in ('http_attempts','accepted_actions','accepted_speech','delivered_to_other','censored_delivery','rejected_or_error','discarded_results')}
        known=all(r['complete_input_plus_output'] is not None for r in arms) and bool(arms)
        total=sum(r['complete_input_plus_output'] for r in arms) if known else None
        a['complete_input_plus_output']=total
        for name,denom in [('accepted_action','accepted_actions'),('accepted_speech','accepted_speech'),('delivered_to_other','delivered_to_other')]:
            a['tokens_per_'+name]=total/a[denom] if total is not None and a[denom] and (name!='delivered_to_other' or not a['censored_delivery']) else None
        result['arms'][arm]=a
    return result


def report(rows):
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
        candidates={arm:out.get(pair+'/'+arm) for arm in ('canonical','typed')}
        eligible=ends.get(pair,{}).get('complete') is True and all(a and a['complete'] for a in candidates.values())
        # Do not silently drop non-comparable rows. Free runs are independent
        # trajectories after the common start, not paired per-turn contexts.
        comparisons['free' if f.get('free') else 'frozen'][pair]={'eligible':eligible,'arms':candidates}
    return {'run_end':next((r for r in reversed(rows) if r['kind']=='run_end'),None),
            'run_errors':[r for r in rows if r['kind']=='run_error'],
            'inventory_after':next((r for r in reversed(rows) if r['kind']=='inventory_after'),None),
            'skipped_pairs':skipped,'arms':out,'comparisons':comparisons,
            'paired_aggregates':{group:aggregate_pairs(pairs) for group,pairs in comparisons.items()},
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
            for pair in group.values():pair['eligible']=False
        for arm in summary['arms'].values():
            arm['complete']=False
            arm['complete_input_plus_output']=None
            for u in arm['tokens'].values():u['complete_total']=None
            for key in list(arm):
                if key.startswith('tokens_per_'):arm[key]=None
        summary['paired_aggregates']={group:aggregate_pairs(pairs) for group,pairs in summary['comparisons'].items()}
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
