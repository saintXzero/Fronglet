"""Reproduce the *argument* rejection from Sam's actual historical Windows receipt.

This executes only the auditable original Python driver in a synthetic fixture.
No Windows binary, original archive, engine or owner account is used locally.
"""
import argparse, json, subprocess, sys
import tempfile, types
from pathlib import Path
from unittest.mock import patch

ROOT=Path(__file__).resolve().parents[3]
BASE='d529180e8cfff95509385c3b0a2c2685637fcfdf'
RESTRICTED='Scene path was specified on the command line, but this Godot binary was compiled without support for path overrides. Aborting.'
DIAGNOSTIC='res://tools/package-windows/ExportSmoke.tscn'

def run(evidence):
    source=subprocess.check_output(['git','-C',str(ROOT),'show',BASE+':tools/package-windows/package.py'])
    old=types.ModuleType('baseline_windows_package_driver')
    old.__file__=str(ROOT/'tools/package-windows/package.py')
    exec(compile(source,'<reviewed original package.py>','exec'), old.__dict__)
    log=(evidence/'export-scene-cli-failure.log').read_text(encoding='utf-8-sig')
    manual=json.loads((evidence/'export-resources-override-result.json').read_text(encoding='utf-8-sig'))
    review=json.loads((evidence/'windows-results.json').read_text(encoding='utf-8-sig'))
    if RESTRICTED not in log or manual['sourceCommit']!=BASE or review['sourceCommit']!=BASE:
        raise ValueError('Wrong Windows evidence for baseline')
    if not manual['testCopySettingsOverride'] or manual['unmodifiedPackageDriverPassed'] or manual['exit']!=0:
        raise ValueError('Actual Windows receipt does not distinguish settings override from unchanged driver')
    invoked=[]; windows_template_standin_rejected=False
    with tempfile.TemporaryDirectory(prefix='B4 baseline arguments ') as td:
        root=Path(td)/'package';root.mkdir()
        (root/'Fronglet.exe').write_bytes(b'inert fixture: never executed')
        out=Path(td)/'evidence'
        def fake_template(cmd, **kwargs):
            nonlocal windows_template_standin_rejected
            a=list(map(str,cmd)); engine=a[:a.index('--')]; user=a[a.index('--')+1:]
            invoked.append((engine,user))
            windows_template_standin_rejected=DIAGNOSTIC in engine
            if not windows_template_standin_rejected:
                raise ValueError('Original driver no longer matches the historical argv')
            engine_log=Path(a[a.index('--log-file')+1])
            engine_log.write_text('ERROR: '+RESTRICTED,encoding='utf-8')
            raise subprocess.CalledProcessError(1,a)
        try:
            with patch.object(old.sys,'platform','win32'), patch.object(old,'verify',return_value={'source':{'commit':BASE}}), patch.object(old,'run',side_effect=fake_template):
                old.smoke(root,out)
        except subprocess.CalledProcessError as e:
            if e.returncode!=1: raise
        if len(invoked)!=1 or not windows_template_standin_rejected or list(out.rglob('*.log')):
            raise ValueError('Expected old stop-on-first-resource and log loss')
        engine,user=invoked[0]
        if len(user)!=1 or not user[0].startswith('--package-user=Fronglet-v004-smoke-'):
            raise ValueError('Unexpected original user-isolation argv')
        return dict(source=BASE, platform=sys.platform,
            actualHistoricalWindowsReceipt={'diagnosticErrorMatched':True,'copySettingPassSeparate':True,'unchangedDriverPassed':False},
            portableReproduction={'windowsDidNotRunLocally':True,'launches':len(invoked),
              'engineArgs':['--log-file','<fixture log>','--headless',DIAGNOSTIC],
              'userArgs':['--package-user=<fixture slug>'],'exit':1,'persistedGodotLog':False},
            status='PASS: historic rejection condition reproduced with a simulated launcher')

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--evidence',type=Path,required=True)
    a=p.parse_args();print(json.dumps(run(a.evidence),indent=2))
if __name__=='__main__':main()
