"""Portable independent checks of A5's launch wiring. No renderer/process/model runs."""
import argparse
import contextlib
import hashlib
import io
import json
from pathlib import Path
import sys
import tempfile

def need(ok, text):
    if not ok:
        raise ValueError(text)

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source",type=Path,default=Path(__file__).resolve().parents[3])
    args=parser.parse_args()
    root=args.source.resolve(strict=True)
    sys.path.insert(0,str(root/"tools"/"next-acceptance"))
    import run as runner
    from audit import InvalidRun,audit
    from source_identity import effective
    requested=effective(root)
    def synthetic_raw(self, cmd, raw, actual, display):
        plan=json.loads(Path(cmd[-1].split("=",1)[1]).read_text())
        profile=[hashlib.sha256(b).hexdigest() for b in (b"review-0",b"review-1")]
        rev={"mode":"mock","ground":1,"sun":1,"cycles":1,"seconds":5,"warmup":0,
             "rendered":display,"expectPreview":plan["ExpectPreview"],"width":960,"height":640,
             "backend":"mock","evidenceRevision":3,"sourceFingerprint":requested["effectiveSha256"]}
        header=dict(rev,synthetic=True,selectedProfiles=profile,assemblySha256=profile[0],coreAssemblySha256=profile[1],
                    setupFingerprint=profile[0],inputFingerprint=profile[1],backgroundLoad="idle",renderer="forward_plus" if display else None)
        win=dict(cycle=1,observedBackend="mock",actualPresentation=actual,requestBoundary=None,
                 imageW=960 if display else None,imageH=640 if display else None,preview=plan["ExpectPreview"])
        sample=dict(cycle=1,activePermits=1,peakPermits=1,permitLimit=2,pending=0,graphicsObserved=False,
                    graphicsBytes=None,externalModelAllocationBytes=None)
        measured=dict(cycle=1,actualPresentation=actual,requestBoundary=None,validGraphicsSamples=0,
                      seconds=5.1,simulatedSeconds=5,frames=22,rendered=display)
        retired=dict(cycle=1,requestBoundary=None,worldReturnedToHub=True,schedulerGone=True,clientLockReleased=True,
                     saveReload=True,hubProviderDetached=True)
        rows=[("header",header),("window",win),("sample",sample),("measured",measured),("retired",retired),
              ("footer",{"success":True,"complete":True,"cycles":1})]
        raw.write_text("".join(json.dumps(dict(version=1,seq=n,kind=kind,data=obj))+"\n" for n,(kind,obj) in enumerate(rows,1)))
    cases={}
    with tempfile.TemporaryDirectory(prefix="fronglet-b5-routes-") as name:
        d=Path(name)
        class ReceiptSession:
            def __init__(self,key,expected,actual,display):
                self.private=d/key
                self.private.mkdir()
                self.manifest={"workingSource":requested}
                self.expected=expected
                self.actual=actual
                self.display=display
                self.calls=0
            def step(self,tag,cmd,expected_exit):
                self.calls+=1
                need(tag=="native" and expected_exit==0,"unexpected lane or exit gate")
                marker=cmd.index("--")
                need(marker>0 and not any(str(x).startswith("--hd2d-") for x in cmd[:marker]),
                     "Godot engine arguments contain presentation user switches")
                after=cmd[marker+1:]
                need(after[:-1]==self.expected and str(after[-1]).startswith("--next-endurance="),"wrong user argv or ordering")
                need(("--headless" in cmd)==(not self.display),"actual launch flags contradict requested renderer")
                if self.display:
                    i=cmd.index("--rendering-method")
                    need(cmd[i+1]=="forward_plus","unexpected renderer")
                raw=self.private/"native.jsonl"
                synthetic_raw(self,cmd,raw,self.actual,self.display)
            def summarize(self,tag,raw,is_native,expected):
                need(tag=="native" and is_native is True,"skipped native receipts")
                need(expected["expectPreview"] is bool(self.expected),"new switch changed expectation semantics")
                return audit(raw,native=True,expected=expected,background="idle")
        for key,more,flags,observed,display in (
            ("native-original",[],[],"original-2d",True),
            ("legacy-preview",["--preview"],["--hd2d-world-preview"],"hd2d",True),
            ("requested-next",["--preview","--preview-next"],["--hd2d-world-preview","--hd2d-world-next"],"hd2d",True),
            ("unchanged-headless",["--headless"],[],"original-2d",False),
            ("fallback-refused",["--preview","--preview-next"],["--hd2d-world-preview","--hd2d-world-next"],"original-2d",True),
        ):
            a=runner.parse(["native-mock",str(d/(key+"-unused")),"--background","idle","--godot","SyntheticEngineNoExecution",
                            "--cycles","1",*more])
            s=ReceiptSession(key,flags,observed,display)
            fails=False
            try:
                result=runner.native_window(s,a,False)
            except InvalidRun:
                fails=True
            need(fails==(key=="fallback-refused"),"fixture fallback was accepted/rejected unexpectedly")
            m=s.manifest["nativePresentation"]
            need(s.calls==1 and m=={"requestedRoute":flags[-1][2:] if flags else "original-2d",
                    "presentationUserFlags":flags,"engineObservedPresentation":None if fails else observed,
                    "engineObservedVariant":None},"requested flags promoted into renderer/mesh facts")
            cases[key]="PASS"
        for key,argv,reason in (
            ("next-without-preview",["native-mock","--preview-next"],"requires --preview"),
            ("next-headless",["native-mock","--headless","--preview","--preview-next"],"invalid rendering combination"),
            ("next-cancel",["native-cancel","--headless","--preview","--preview-next"],"native-cancel requires"),
            ("next-audit",["audit-native","--raw",str(d/"unused"),"--preview","--preview-next"],"invalid rendering combination"),
            ("next-host-controls",["host-controls","--preview","--preview-next"],"invalid rendering combination"),
        ):
            err=io.StringIO()
            try:
                with contextlib.redirect_stderr(err):
                    runner.parse([argv[0],str(d/(key+"-unused")),"--background","idle","--godot","SyntheticEngineNoExecution",
                                  "--cycles","1",*argv[1:]])
            except SystemExit as exc:
                need(exc.code==2 and reason in err.getvalue(),"wrong parser rejection: "+key)
            else:
                raise ValueError("unsupported route admitted: "+key)
            cases[key]="PASS"
    print(json.dumps({"scope":"synthetic launch transport and real JSONL verifier only; no real Godot, Windows, model or mesh run",
                      "source":requested,"checks":cases},indent=2))

if __name__=="__main__":
    main()
