"""Independently exercise the shipped A6 SceneTree guard in a tiny disposable Godot project.

Linux inotify observes data opens/reads/writes (not stat-only probes); no real
account, Windows template, models, world or regular Fronglet project is opened.
Main is a tripwire exercising normal Godot user:// path resolution, not Fronglet
gameplay. The actual save-level/validator procedures must be tested separately.
"""
import argparse, ctypes, json, os, shutil, struct, subprocess, sys, tempfile, time
from pathlib import Path

HERE=Path(__file__).resolve().parent
PROJECT=HERE.parents[2]
START=b'[gd_scene load_steps=2 format=3]\n\n[ext_resource type="Script" path="res://tripwire.gd" id="1"]\n[node name="B6Tripwire" type="Node"]\nscript = ExtResource("1")\n'
PROJECT_TEXT='''config_version=5
[application]
config/name="FgtFallback-9804125cae2fb60ff50cb414"
config/version="0.04"
[rendering]
renderer/rendering_method="gl_compatibility"
[debug]
file_logging/enable_file_logging=false
'''
# ACCESS | MODIFY | ATTRIB | CLOSE_WRITE | OPEN | MOVED_FROM | MOVED_TO |
# CREATE | DELETE | DELETE_SELF | MOVE_SELF. Watches are local to the sandbox.
MASK=0x1|0x2|0x4|0x8|0x20|0x40|0x80|0x100|0x200|0x400|0x800
SLUG="FgtTest-5ea7a416093e29d676c7ad10"

def require(test, detail):
    if not test:raise AssertionError(detail)

class Watch:
    def __init__(self, targets):
        fs=ctypes.CDLL(None,use_errno=True)
        fs.inotify_add_watch.argtypes=[ctypes.c_int,ctypes.c_char_p,ctypes.c_uint32]
        self.fd=fs.inotify_init1(os.O_CLOEXEC|os.O_NONBLOCK)
        if self.fd<0:raise OSError(ctypes.get_errno(),'inotify_init1')
        try:
            for p in targets:
                if fs.inotify_add_watch(self.fd,os.fsencode(p),MASK)<0:
                    raise OSError(ctypes.get_errno(),'inotify_add_watch')
        except BaseException:
            self.close()
            raise
    def collect(self):
        events=[]
        while True:
            try: chunk=os.read(self.fd,65536)
            except BlockingIOError:break
            offset=0
            while offset<len(chunk):
                wd,mask,cookie,size=struct.unpack_from('=iIII',chunk,offset)
                require(not mask&0x4000,'kernel notification queue overflow')
                if mask&MASK:events.append(mask)
                offset+=16+size
        return events
    def close(self):
        os.close(self.fd)
    def __enter__(self):return self
    def __exit__(self,*args):self.close()

def deadline(test, seconds):
    end=time.monotonic()+seconds
    while time.monotonic()<end:
        if test():return True
        time.sleep(.025)
    return bool(test())

def terminate(p):
    if p.poll() is None:
        p.terminate()
        try:p.wait(timeout=3)
        except subprocess.TimeoutExpired:p.kill();p.wait(timeout=3)

def setup(root,guard,route,mode):
    project=root/'src';project.mkdir()
    (project/'project.godot').write_text(PROJECT_TEXT,encoding='utf-8')
    shutil.copyfile(guard,project/'native-save.gd')
    shutil.copyfile(HERE/'guard_tripwire.gd',project/'tripwire.gd')
    if mode!='missing-main':(project/'Main.tscn').write_bytes(START)
    env={k:v for k,v in os.environ.items() if not k.startswith('FRONGLET_')}
    for k,sub in [('XDG_DATA_HOME','xdg-data'),('XDG_CACHE_HOME','xdg-cache'),('XDG_CONFIG_HOME','xdg-config'),('XDG_STATE_HOME','xdg-state'),('XDG_RUNTIME_DIR','xdg-runtime'),('HOME','home')]:
        d=root/sub;d.mkdir(mode=0o700)
        env[k]=str(d)
    xdg=Path(env['XDG_DATA_HOME']); normal=xdg/'godot'/'app_userdata'/'Fronglet'
    expected=xdg/SLUG
    outsider=xdg/'fronglet-b6-wrong-custom'
    for d in (normal,expected,outsider):
        (d/'worlds').mkdir(parents=True)
        (d/'model-settings.json').write_text('B6 disposable user data sentinel\n')
        (d/'worlds'/'sentinel').write_text('B6 disposable copied save sentinel\n')
    override={
       'missing':None,
       'normal':'[application]\nconfig/name="Fronglet"\nconfig/use_custom_user_dir=false\n',
       'correct':f'[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name="{SLUG}"\n',
       'wrong':'[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name="fronglet-b6-wrong-custom"\n',
       'malformed':'[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name=\n',
    }[route]
    if override is not None:(project/'override.cfg').write_text(override)
    env.update(FRONGLET_A6_ROOT=str(root),FRONGLET_A6_PROJECT=str(project),FRONGLET_A6_USER=str(expected),
               FRONGLET_A6_SLUG=SLUG,FRONGLET_A6_VERSION='0.04',FRONGLET_A6_MODE='probe' if mode=='probe' else 'save',
               FRONGLET_B6_TRIPWIRE_ROOT=str(root))
    if mode=='wrong-project':
        other=root/'somebody-elses-project';other.mkdir();env['FRONGLET_A6_PROJECT']=str(other)
    if mode=='bad-slug':env['FRONGLET_A6_SLUG']='bad/name'
    if mode=='wrong-version':env['FRONGLET_A6_VERSION']='0.03.7'
    if mode not in ('missing-marker','probe'):
        (expected/'.fronglet-a6-fixture').write_text(SLUG if mode!='wrong-marker' else 'a different launch')
    return project,env,normal,expected,outsider

def case(godot,guard,label,route,mode):
    with tempfile.TemporaryDirectory(prefix='fronglet-b6-isolation-') as name:
        d=Path(name).resolve()
        src,env,normal,expected,outsider=setup(d,guard,route,mode)
        if mode=='stale-proof':
            cfg=src/'override.cfg'
            bad=cfg.read_bytes()
            cfg.write_text(f'[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name="{SLUG}"\n')
            before_cmd=[str(godot),'--headless','--path',str(src),'--log-file',str(d/'before.log'),'--script','res://native-save.gd']
            initial=subprocess.run(before_cmd,env={**env,'FRONGLET_A6_MODE':'probe'},capture_output=True,timeout=8)
            require(initial.returncode==0 and (d/'path-proof.json').is_file(),label+': could not establish real prior proof')
            require(not (d/'main-entered').exists(),label+': native preflight loaded Main')
            cfg.write_bytes(bad)
        watches=(normal,outsider,expected) if mode=='probe' else (normal,outsider)
        canaries=[p for store in watches for p in (store/'model-settings.json',store/'worlds',store/'worlds'/'sentinel')]
        snap={p:p.read_bytes() for p in canaries if p.is_file()}
        project_cfg={p:p.read_bytes() for p in (src/'project.godot',src/'override.cfg') if p.is_file()}
        cmd=[str(godot),'--headless','--path',str(src),'--audio-driver','Dummy','--max-fps','60',
             '--log-file',str(d/'engine.log'),'--script','res://native-save.gd']
        code=None
        with Watch(canaries) as watcher, (d/'console.log').open('wb') as log:
            p=subprocess.Popen(cmd,env=env,stdout=log,stderr=subprocess.STDOUT)
            try:
                if mode in ('close','cancel'):
                    require(deadline(lambda:(d/'continue-entered').exists() or p.poll() is not None,5),label+': continuation timed out')
                    require((d/'continue-entered').exists(),label+': positive Main tripwire not reached')
                    require((d/'main-entered').read_text()==str(expected),label+': Main reached on wrong root')
                    if mode=='close':(d/'request-close').touch()
                    else:terminate(p)
                code=p.wait(timeout=8)
            finally:terminate(p)
            events=watcher.collect()
        require(not events,label+': normal/other user-store kernel event')
        require(all(p.read_bytes()==b for p,b in snap.items()),label+': changed protected canary')
        require(all(p.read_bytes()==b for p,b in project_cfg.items()),label+': changed source settings')
        require(('override.cfg' in {p.name for p in project_cfg})==(src/'override.cfg').exists(),label+': override appeared/disappeared')
        reached=(d/'main-entered').exists(); closed=(d/'close-entered').exists()
        log=(d/'console.log').read_text(encoding='utf-8',errors='replace')
        verified='FRONGLET_A6_USER_DIR_VERIFIED' in log
        did_start='FRONGLET_A6_MAIN_STARTED' in log
        refused='FRONGLET_A6_ISOLATION_REFUSED' in log
        if mode=='probe':
            require(code==0 and not reached and not closed and not did_start,label+': path-only native probe touched Main')
            proof=json.loads((d/'path-proof.json').read_text(encoding='utf-8'))
            # Contract may include additional fields; proof must contain the actual
            # expected OS-specific path and not a value from the normal store.
            blob=json.dumps(proof,ensure_ascii=False)
            require(str(expected) in blob and str(normal) not in blob,label+': path-only probe did not attest expected route')
        elif mode=='close':
            require(code==0 and reached and closed and verified and did_start,label+': successful notified close did not exit')
            require((expected/'model-settings.json').read_text().startswith('synthetic tripwire replaced'),label+': intended synthetic store was not exercised')
        elif mode=='cancel':
            require(code!=0 and reached and not closed and verified and did_start,label+': canceled exact child did not exit')
        elif mode=='missing-main':
            require(code!=0 and not reached and not closed and verified,label+': failed Main load did not refuse after route proof')
        else:
            require(code==3 and refused and not reached and not closed and not did_start,label+': wrong route did not fail before Main')
        # No raw stderr or environment values, and no claim it ran on Windows.
        return {'case':label,'exit':code,'mainReached':reached,'notifiedClose':closed,'checkedUserStoreDataEvents':len(events),'routeVerifiedMarker':verified,'fixtureMainMarker':did_start,'refusalMarker':refused,'settingsBytesUnchanged':True}

def run(godot,guard):
    if sys.platform!='linux':raise RuntimeError('This reviewer proof needs Linux inotify, not a Windows execution proxy.')
    require(guard.is_file(),'missing supplied native guard')
    with tempfile.TemporaryDirectory(prefix='fronglet-b6-watch-control-') as d:
        p=Path(d)/'synthetic-normal';p.write_text('unchanged canary')
        with Watch([p]) as watcher:
            p.read_bytes()
            controls=watcher.collect()
        require(any(m&1 for m in controls),'negative-control read not observed')
    cases=[
        ('missing-override-fallback-route','missing','refuse'),
        ('explicit-normal-user-dir','normal','refuse'),
        ('valid-but-wrong-custom-route','wrong','refuse'),
        ('malformed-override','malformed','refuse'),
        ('right-route-wrong-project','correct','wrong-project'),
        ('right-route-bad-slug','correct','bad-slug'),
        ('right-route-wrong-version','correct','wrong-version'),
        ('right-route-missing-provenance-marker','correct','missing-marker'),
        ('right-route-wrong-provenance-marker','correct','wrong-marker'),
        ('right-route-path-proof-never-opens-main','correct','probe'),
        ('stale-valid-proof-after-override-points-normal','normal','stale-proof'),
        ('right-route-failed-main-load','correct','missing-main'),
        ('right-route-cancel-owned-process','correct','cancel'),
        ('right-route-continue-and-notified-close','correct','close'),
    ]
    env=dict(os.environ,XDG_CACHE_HOME=tempfile.gettempdir())
    version=subprocess.run([str(godot),'--version'],env=env,capture_output=True,check=True,text=True,timeout=10).stdout.splitlines()[0]
    return {'status':'PASS','engine':version,'platform':sys.platform,'normalSyntheticUserDataKernelReadControl':True,
            'cases':[case(godot,guard,*c) for c in cases],
            'limits':'Real Linux Godot routing with a synthetic Main tripwire; not the final Windows harness/save/renderer test.'}

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--godot',required=True,type=Path)
    p.add_argument('--guard',type=Path,default=PROJECT/'tools/v004/a6/native-save.gd')
    a=p.parse_args()
    print(json.dumps(run(a.godot.resolve(strict=True),a.guard.resolve(strict=True)),indent=2))
