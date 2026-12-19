#!/usr/bin/env python3
"""Run v0.04 validation by lane; no private machine-store discovery by this runner."""
import argparse, datetime, hashlib, json, os, pathlib, signal, subprocess, sys, tempfile, time
P=pathlib.Path
ap=argparse.ArgumentParser(description=__doc__)
ap.add_argument('lane',choices=['synthetic','native','real','export'])
ap.add_argument('--godot',type=P)
ap.add_argument('--package',type=P)
ap.add_argument('--out',type=P,required=True,help='Fresh evidence directory (outside source recommended)')
ap.add_argument('--seconds',type=int,default=300)
ap.add_argument('--disposable-windows-account',action='store_true',
    help='Assert the supplied Windows account/VM has no personal Fronglet saves, settings or credentials')
ap.add_argument('--verified-real-command',nargs=argparse.REMAINDER,help='Explicit standalone pinned real workload command; never guessed')
a=ap.parse_args()
root=P(__file__).resolve().parents[2]
if os.name=='nt' and a.lane in ('synthetic','native','real','export') and not a.disposable_windows_account:
 ap.error('Use a disposable Windows account/VM and pass --disposable-windows-account; APPDATA alone does not isolate native Godot')
a.out=a.out.resolve()
if a.out.exists(): ap.error('--out must not exist')
a.out.mkdir(parents=True)
env=os.environ.copy()
home=a.out/'fixture-home'
for key,name in {'XDG_DATA_HOME':'data','XDG_CONFIG_HOME':'config','XDG_STATE_HOME':'state','APPDATA':'appdata','LOCALAPPDATA':'localappdata'}.items():
 p=home/name; p.mkdir(parents=True); env[key]=str(p)
env.pop('FRONGLET_BACKEND_SPEC',None)
env.pop('FRONGLET_TEST_ROOT',None)
env['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
env['DOTNET_NOLOGO']='1'
py=sys.executable
if a.seconds<1: ap.error('seconds must be positive')
if a.lane in ('native','real') and a.godot and not a.godot.is_file(): ap.error('missing --godot')
def git(*args):
 return subprocess.check_output(['git',*args],cwd=root,text=True).strip()
def run(label, command, *, timeout=None):
 start=time.monotonic()
 with (a.out/(label+'.log')).open('wb') as log:
  flags=subprocess.CREATE_NEW_PROCESS_GROUP if os.name=='nt' else 0
  with subprocess.Popen(command,cwd=root,env=env,stdout=log,stderr=subprocess.STDOUT,
                        start_new_session=os.name!='nt',creationflags=flags) as proc:
   try: code=proc.wait(timeout=timeout or a.seconds)
   except (subprocess.TimeoutExpired,KeyboardInterrupt) as e:
    if proc.poll() is None:
     try:
      if os.name=='nt': proc.send_signal(signal.CTRL_BREAK_EVENT)
      else: os.killpg(proc.pid,signal.SIGTERM)
     except (OSError,ValueError): proc.terminate()
     try: proc.wait(timeout=8)
     except subprocess.TimeoutExpired:
      if os.name=='nt': proc.kill() # only the exact child spawned by this runner
      else: os.killpg(proc.pid,signal.SIGKILL)
      proc.wait()
    code=124 if isinstance(e,subprocess.TimeoutExpired) else 130
 entry={'label':label,'exit':code,'elapsedSeconds':round(time.monotonic()-start,3),'log':label+'.log'}
 if a.lane!='real': entry['argv']=list(map(str,command))
 else: entry['argv']='explicit CLI; not persisted because pins or paths may be private'
 results.append(entry)
 if code==130: raise KeyboardInterrupt
 return code
results=[]
try:
 if a.lane in ('synthetic','native'):
  (root/'work'/'creation-ui').mkdir(parents=True,exist_ok=True)
 if a.lane=='synthetic':
  run('core',['dotnet','run','--project','tests/Fronglet.Tests.csproj'])
  run('backend',['dotnet','run','--project','tools/llama-backend/BackendChecks.csproj','--','self-test'])
  run('icons',[py,'-B','tools/pixel-icon-kit/bake.py','--check'])
  run('icon-inventory',[py,'-B','tools/pixel-icon-kit/inventory.py','--check'])
 elif a.lane=='native':
  if not a.godot: ap.error('native requires --godot')
  if os.name=='nt':
   run('native-suite',['powershell','-NoProfile','-File','tools/Test-Fronglet.ps1','-GodotPath',str(a.godot.resolve())])
  else:
   if run('linux-native-build',['dotnet','build','Fronglet.csproj','-m:1','-nr:false','-p:BuildInParallel=false'])==0 and run('resource-import',[str(a.godot.resolve()),'--headless','--path',str(root),'--editor','--import'])==0:
    for label,flags in {
         'world':['--smoke-test'],'hub':['--hub-smoke'],'close':['--exit-smoke'],
         'interaction':['--interaction-smoke'],'menus':['--p6-menu-smoke','--p6-keyboard-review'],
         'hub-exit':['--p6-hub-exit-smoke'],'creation-preview':['--creation-hub-preview-check']
        }.items():
     run(label,[str(a.godot.resolve()),'--headless','--path',str(root),'--',*flags])
 elif a.lane=='real':
  if not a.verified_real_command: ap.error('real requires a reviewed explicit command after --verified-real-command')
  if a.seconds<1800: ap.error('real lane requires --seconds of at least 1800 (plus practical warmup/cleanup headroom)')
  run('real-caller-workload',a.verified_real_command)
 elif a.lane=='export':
  if not a.package or not a.package.is_dir(): ap.error('export requires a real extracted --package directory')
  identity=['--expect-commit',git('rev-parse','HEAD'),'--expect-tree',git('rev-parse','HEAD^{tree}')]
  run('export-verify',[py,'tools/package-windows/package.py','verify','--package',str(a.package.resolve()),*identity])
  if os.name=='nt' and results[-1]['exit']==0:
   run('export-smoke',[py,'tools/package-windows/package.py','smoke','--package',str(a.package.resolve()),'--out',str(a.out/'windows-smoke'),*identity])
  elif os.name!='nt':
   results.append({'label':'windows-native','status':'NOT RUN','reason':'Windows execution is required'})
except KeyboardInterrupt:
 pass
finally:
 payload={'lane':a.lane,'commit':git('rev-parse','HEAD'),'tree':git('rev-parse','HEAD^{tree}'),
          'platform':sys.platform,'utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),
          'checks':results,'note':'Exit zero records command completion; it does not certify G4, G5, G7, or readiness.'}
 (a.out/'receipt.json').write_text(json.dumps(payload,indent=2)+'\n',encoding='utf-8')
sys.exit(1 if not results or any(x.get('exit',0)!=0 for x in results) else 0)
