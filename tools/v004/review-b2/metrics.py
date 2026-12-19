"""Independent boundary checks for the post-warmup accounting object (synthetic rows only)."""
import json,sys,tempfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[3]/'tools'/'next-acceptance'))
from audit import InvalidRun
from stability import analyze
from copy import deepcopy
ids=['1'*64,'2'*64]
verified={'lane':'native','mode':'live','rendered':True,'cycles':[{'cycle':1,'actualBackend':'direct',
    'measuredHttpAttempts':8,'httpByProfile':[{'profile':p,'started':4,'finished':4,'retryStarted':1,'inFlightAtStart':0,'inFlightAtEnd':0} for p in ids]}]}
def check(native=8,reason=3,output=8):
    app=[dict(profile=p,accepted=3,acceptedSpeech=2,cancelled=0,rejected=0,received=3,queuedReads=3,admissionMeanMs=6,providerReads=3,activeProviderMeanMs=8) for p in ids]
    with tempfile.TemporaryDirectory() as d:
        raw=Path(d)/'fixture.jsonl';rows=[('header',{'warmup':60,'selectedProfiles':ids})]
        rows.extend(('sample',dict(cycle=1,elapsed=i*.5,pending=0,availablePhysicalMiB=3000,processPrivateBytes=128*1024**2)) for i in range(3601))
        rows.append(('measured',dict(cycle=1,seconds=1800,measuredHttpAttempts=8,nativeGenerationPosts=native,applicationDecisions=app,acceptedSpeech=4,measuredInputTokens=12,measuredOutputTokens=output,measuredReasoningTokens=reason,workloadTokensPerAcceptedSpeech=(12+output)/4,p95LoopMs=16)))
        raw.write_text(''.join(json.dumps(dict(version=1,seq=i+1,kind=k,data=r))+'\n' for i,(k,r) in enumerate(rows)),encoding='utf-8')
        return analyze(raw,deepcopy(verified))
assert check()['sustainedWindowThresholdsPassed']
print('PASS benign synthetic reference; not real soak evidence')
fail=[]
for name,opts in [('zero_native_posts',dict(native=0)),('reasoning_exceeds_combined',dict(reason=15))]:
    try: result=check(**opts)
    except InvalidRun: print('PASS rejected '+name);continue
    invalid=result['sustainedWindowThresholdsPassed'] if name=='zero_native_posts' else result['cycles'][0]['measuredTokenTotals']['reasoning'] is not None
    if invalid: fail.append(name);print('FAIL contradiction counted as known/pass: '+name)
    else: print('PASS appropriately downgraded '+name)
sys.exit(bool(fail))
