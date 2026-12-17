"""Private, offline human review for a new grounded run. No model or network access.
Prepare blinded frozen responses and whole free episodes. Grade blank fields by hand.
Unserved/rejected/undelivered frozen requests remain failures; missing ratings are unknown.
"""
import argparse, csv, json, random
from collections import Counter
from pathlib import Path
from summarize import report

def load_lines(path):
    with open(path,encoding='utf-8-sig') as s: return [json.loads(line) for line in s]
def write_json(path,value):
    with open(path,'x',encoding='utf-8') as out: json.dump(value,out,ensure_ascii=False,indent=2);out.write('\n')
def prepare(rows, seed):
    summary,_=report(rows)
    labels=summary['comparison_arms']
    if not labels or labels[1] not in ('grounded','witness'):
        raise ValueError('Expected separately matched grounded/witness-vs-control data.')
    fixtures={r['pair']:r for r in rows if r.get('kind')=='fixture'}
    arms={}; reasons={}
    for r in rows:
        if 'run' in r: arms.setdefault(r['run'],[]).append(r)
    pool=[]
    for group in ('frozen','free'):
        for pair,p in summary['comparisons'][group].items():
            if not p['eligible']:reasons[pair]=p['exclusion_reasons'];continue
            for label in labels:
                a=p['arms'][label];rr=arms[pair+'/'+label]
                outcomes={r['RequestId']:r for r in rr if r['kind']=='turn_result'}
                deliveries={r['RequestId']:r for r in rr if r['kind']=='delivery_result'};turns=[]
                for ctx in (r for r in rr if r['kind']=='turn_context'):
                    c=ctx['context'];request=c['RequestId'];out=outcomes.get(request,{})
                    line=deliveries.get(request,{});decision=out.get('Decision') or {}
                    turns.append(dict(speaker=c.get('Name'),speaker_id=c.get('CreatureId'),members=c.get('GroupMembers'),
                        personally_heard=ctx.get('knownDelivered',[]),journal=ctx.get('actorJournal'),perceptions=ctx.get('actorPerceptions'),
                        actual_outcome=c.get('ActionOutcome'),known_reports=(c.get('TurnState') or {}).get('Facts'),
                        reflection_not_proof=ctx.get('MeditationSummary'),delivered_question=(c.get('SpeechPacket') or {}).get('OpenQuestion'),
                        explicit_recipient=decision.get('RecipientId'),visible_line=(line.get('line') or {}).get('Text') if line.get('deliveredToOther') else None,
                        outcome='delivered' if line.get('deliveredToOther') and out.get('applied') else
                            'voluntary_exit' if out.get('applied') and decision.get('Action')=='leave' else 'not_delivered'))
                if group=='frozen' and len(turns)!=1:raise ValueError('Unexpected number of frozen decisions.')
                # All-attempt cost for that arm, including retries, rejected and discarded responses.
                value=dict(group=group,label=label,pair=pair,eligible_delivered=any(t['outcome']=='delivered' for t in turns),
                        cost=a['complete_input_plus_output'],arm_ended=a['ended'])
                pool.append((value,dict(kind=group,objective=fixtures[pair].get('Rubric'),turns=turns,ending=a['ended'])))
    random.Random(seed).shuffle(pool);keys={};items=[]
    for i,(private,item) in enumerate(pool):
        mark=f'R{i+1:04}';keys[mark]=private;items.append(dict(review_id=mark,**item))
    return dict(labels=labels,excluded=reasons,coverage=summary['coverage'],
                complete_run=(summary.get('run_end') or {}).get('complete') is True,keys=keys),items

FIELDS=['id','kind','owner','relevance','grounding','no_invented_experience','progression','no_semantic_loop','natural_exit','notes']
def score(key,ratings):
    labels=key['labels'];totals={a:dict(frozen=0,clean=0,missing=0,not_delivered=0,tokens=0,missing_cost=0,
                                     free_episodes=0,progression=[],no_semantic_loop=[],natural_exit=[]) for a in labels}
    read={r['id']:r for r in ratings}
    if set(read)!=set(key['keys']) or len(read)!=len(ratings):raise ValueError('Missing, duplicate or unrecognized review IDs; keep all rows.')
    def grade(row,k):
        v=(row.get(k) or '').strip()
        if v not in ('','0','1'):raise ValueError('Grades must be 0, 1 or blank.')
        return None if v=='' else int(v)
    for i,k in key['keys'].items():
        t=totals[k['label']];r=read[i]
        if r['kind']!=k['group']:raise ValueError('Review kind changed.')
        if k['group']=='frozen':
            t['frozen']+=1
            if k['cost'] is None:t['missing_cost']+=1
            else:t['tokens']+=k['cost']
            if not k['eligible_delivered']:t['not_delivered']+=1;continue
            grades=[grade(r,v) for v in ('owner','relevance','grounding','no_invented_experience')]
            if None in grades:t['missing']+=1
            elif all(grades):t['clean']+=1
        else:
            t['free_episodes']+=1
            for dim in ('progression','no_semantic_loop','natural_exit'):t[dim].append(grade(r,dim))
    for t in totals.values():
        t['clean_fraction']=t['clean']/t['frozen'] if t['frozen'] and not t['missing'] else None
        t['tokens_per_clean_frozen']=t['tokens']/t['clean'] if t['clean'] and not t['missing_cost'] and not t['missing'] else None
        for dim in ('progression','no_semantic_loop','natural_exit'):
            v=t[dim];t[dim]={'rated':sum(x is not None for x in v),'yes':sum(x==1 for x in v),'unrated':sum(x is None for x in v)}
    cov=key['coverage'];complete=bool(key['complete_run'] and cov.get('expected_pairs') and not key['excluded']
                and cov.get('explicit_skips')==0 and cov.get('unstarted_or_unrecorded_pairs')==0 and cov.get('recorded_fixtures')==cov['expected_pairs'])
    return dict(matched_observed_only=totals,all_prespecified_pairs_complete=complete,excluded=key['excluded'],coverage=cov,
                note='No automatic promotion. Cost includes all attempts only for comparable observed pairs. Free ratings apply to whole trajectories.')
def main():
    cli=argparse.ArgumentParser(description=__doc__);sub=cli.add_subparsers(dest='mode',required=True)
    p=sub.add_parser('prepare');p.add_argument('jsonl',type=Path);p.add_argument('new_private_directory',type=Path);p.add_argument('--shuffle-seed',required=True,type=int)
    p=sub.add_parser('score');p.add_argument('key',type=Path);p.add_argument('ratings',type=Path);p.add_argument('new_result',type=Path)
    a=cli.parse_args()
    if a.mode=='prepare':
        key,items=prepare(load_lines(a.jsonl),a.shuffle_seed);d=a.new_private_directory;d.mkdir(parents=True,exist_ok=False)
        write_json(d/'private-key.json',key);write_json(d/'blind-items.json',items)
        with (d/'ratings.csv').open('x',encoding='utf-8',newline='') as f:
            w=csv.DictWriter(f,fieldnames=FIELDS);w.writeheader()
            w.writerows({'id':v['review_id'],'kind':v['kind']} for v in items)
        print(f'{len(items)} blinded frozen responses/free episodes. Keep key away from reviewers.')
    else:
        key=json.loads(a.key.read_text(encoding='utf-8'))
        with a.ratings.open(encoding='utf-8-sig',newline='') as f:ratings=list(csv.DictReader(f))
        write_json(a.new_result,score(key,ratings))
if __name__=='__main__':main()
