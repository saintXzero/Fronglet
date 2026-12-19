"""B5 independent deterministic observations; no actors, engines, model files or network are used."""
from pathlib import Path
import copy, hashlib, json, sys, tempfile
ROOT=Path(__file__).resolve().parents[4]
sys.path.insert(0,str(ROOT/'tools/next-acceptance'))
from audit import audit, InvalidRun
from stability import analyze
from run import direct_receipts
ids=[hashlib.sha256(v.encode()).hexdigest() for v in ('fixture-ground','fixture-sun')]
def boundary(n): return [dict(profile=i,started=n,finished=n,retryStarted=0,hardFailures=0) for i in ids]
def make():
    header=dict(evidenceRevision=3,selectedProfiles=ids,sourceFingerprint=ids[1],assemblySha256=ids[0],coreAssemblySha256=ids[1],
        inputFingerprint=ids[1],setupFingerprint=ids[0],mode="live",backend="direct",directSpecSha256=ids[0],synthetic=False,renderer="forward_plus",
        rendered=True,width=960,height=640,ground=1,sun=1,seconds=1800,warmup=60,cycles=1,expectPreview=False,backgroundLoad="idle")
    window=dict(cycle=1,observedBackend='direct',actualPresentation='original-2d',preview=False,imageW=960,imageH=640,canvasWidth=960,canvasHeight=600,requestBoundary=boundary(1))
    sample=lambda sec:dict(cycle=1,elapsed=sec,activePermits=1,peakPermits=1,permitLimit=2,pending=0,graphicsObserved=False,graphicsBytes=None,
        availablePhysicalMiB=2048,managedHeapBytes=8*1048576,processPrivateBytes=128*1048576,externalModelAllocationBytes=None)
    app=[dict(profile=i,received=180,accepted=180,rejected=0,cancelled=0,acceptedSpeech=9,queuedReads=180,admissionMeanMs=5,providerReads=180,activeProviderMeanMs=15) for i in ids]
    measured=dict(cycle=1,seconds=1800.2,simulatedSeconds=1780,frames=108000,p50LoopMs=16,p95LoopMs=18,p99LoopMs=20,actualPresentation='original-2d',rendered=True,
        observedProfileDigests=ids,profilesObservedInFlight=2,measuredHttpAttempts=360,measuredCompleted=360,nativeGenerationPosts=360,validGraphicsSamples=0,
        requestBoundary=boundary(181),applicationDecisions=app,acceptedSpeech=18,measuredInputTokens=1260,measuredOutputTokens=360,measuredReasoningTokens=72,
        workloadTokensPerAcceptedSpeech=90.0,monetaryCostPerAcceptedSpeech=None)
    retired=dict(cycle=1,requestBoundary=boundary(181),worldReturnedToHub=True,schedulerGone=True,clientLockReleased=True,saveReload=True,hubProviderDetached=True)
    return [('header',header),('window',window),*[('sample',sample(t+.15)) for t in range(0,1800,5)],('measured',measured),('retired',retired),('footer',dict(success=True,complete=True,cycles=1))]
def review():
    results={}
    with tempfile.TemporaryDirectory() as td:
      raw=Path(td)/'fixture.jsonl'
      def check(change=None):
        rows=make()
        if change:change(rows)
        raw.write_text(''.join(json.dumps(dict(version=1,seq=n,kind=k,data=d))+'\n' for n,(k,d) in enumerate(rows,1)),encoding='utf-8')
        verified=audit(raw,native=True,background='idle')
        return analyze(raw,verified)
      def mutate_measure(f):return lambda rows:f(rows[-3][1])
      good=check(); r=good['cycles'][0]
      results['syntheticHealthy']=good['sustainedWindowThresholdsPassed'] and r['acceptedSpeech']==18 and r['allWorkloadTokensPerAppliedSpeech']==90 and r['moneyPerAppliedSpeech'] is None
      assert results['syntheticHealthy']
      bad=check(lambda rows:[d.update(availablePhysicalMiB=None) for k,d in rows if k=='sample' and 300<d['elapsed']<700])
      results['ramUnavailableGates']=not bad['sustainedWindowThresholdsPassed'];assert results['ramUnavailableGates']
      bad=check(lambda rows:[d.update(processPrivateBytes=d['processPrivateBytes']+int(d['elapsed']*1048576)) for k,d in rows if k=='sample'])
      results['growthGates']=not bad['sustainedWindowThresholdsPassed'];assert results['growthGates']
      bad=check(lambda rows:[d.update(pending=int(d['elapsed']//30)) for k,d in rows if k=='sample'])
      results['queueGrowthGates']=not bad['sustainedWindowThresholdsPassed'];assert results['queueGrowthGates']
      bad=check(mutate_measure(lambda m:m.update(p95LoopMs=None)))
      results['missingFrameQuantileGates']=not bad['sustainedWindowThresholdsPassed'];assert results['missingFrameQuantileGates']
      bad=check(mutate_measure(lambda m:m.update(measuredOutputTokens=None,workloadTokensPerAcceptedSpeech=None)))
      results['unknownCostIsNull']=bad['cycles'][0]['allWorkloadTokensPerAppliedSpeech'] is None;assert results['unknownCostIsNull']
      bad=check(mutate_measure(lambda m:m['applicationDecisions'][0].update(received=200,accepted=180,rejected=20)))
      results['applicationErrorGates']=not bad['sustainedWindowThresholdsPassed'];assert results['applicationErrorGates']
      def rejected(mod):
        try:return not check(mod)['sustainedWindowThresholdsPassed']
        except (ValueError,InvalidRun):return True
      results['wrongProfileRejected']=rejected(mutate_measure(lambda m:m['applicationDecisions'][1].update(profile=ids[0])));assert results['wrongProfileRejected']
      results['wrongCostRejected']=rejected(mutate_measure(lambda m:m.update(workloadTokensPerAcceptedSpeech=91)));assert results['wrongCostRejected']
      results['prematureShutdownRejected']=rejected(lambda rows:rows[-2][1].update(hubProviderDetached=False));assert results['prematureShutdownRejected']
      results['missingWindowCoverageRejected']=rejected(lambda rows:[d.update(elapsed=1+d['elapsed']*.25) for k,d in rows if k=='sample']);assert results['missingWindowCoverageRejected']
      results['inconsistentReasoningRejected']=rejected(mutate_measure(lambda m:m.update(measuredReasoningTokens=9999)))
      results['zeroNativePostsWithZeroInFlightEndpointsRejected']=rejected(mutate_measure(lambda m:m.update(nativeGenerationPosts=0)))
      marker='B5_SYNTHETIC_UNRELATED_RECORD'
      try: out=check(mutate_measure(lambda m:m['applicationDecisions'][0].update(unrelatedField=marker)))
      except (ValueError,InvalidRun): results['unknownAppFieldOmittedOrRejected']=True
      else: results['unknownAppFieldOmittedOrRejected']=marker not in json.dumps(out)
      testlog=Path(td)/'sanitize.log'
      lines=['FRONGLET_NEXT_CYCLE_BEGIN 1','FRONGLET_DIRECT_LLAMA_READY port=28473 mode=borrowed slots=1 context=8192',
             'FRONGLET_DIRECT_LLAMA_RELEASE port=28473 mode=borrowed outcome=borrowed-untouched remote_quiescence_proven=False','FRONGLET_NEXT_CYCLE_END 1']
      testlog.write_text('\n'.join(lines)); assert direct_receipts(testlog,1,{28473:'borrowed'})==[{'cycle':1,'ownedExited':0,'borrowedUntouched':1}]
      lines.insert(3,'FRONGLET_V004_DIRECT_DISPOSITION port=28473 local_requests_drained=True')
      testlog.write_text('\n'.join(lines)); assert direct_receipts(testlog,1,{28473:'borrowed'})==[{'cycle':1,'ownedExited':0,'borrowedUntouched':1}]
      results['separateDispositionMarkerPreservesStrictLegacyMatcher']=True
    return results
if __name__=='__main__':
    results=review()
    print(json.dumps(results,indent=2))
    sys.exit(0 if all(results.values()) else 1)
