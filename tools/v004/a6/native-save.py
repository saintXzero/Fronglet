"""Test the actual Continue -> timed autosave -> WM-close/save route on a generated COPY."""
import argparse, base64, hashlib, json, os, re, sqlite3, subprocess, sys, tempfile, time
from pathlib import Path
from contextlib import closing

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[2]

def read(db):
    with closing(sqlite3.connect(db.resolve().as_uri() + '?mode=ro', uri=True, timeout=1)) as cn:
        return json.loads(cn.execute("select payload from world_save where slot='world'").fetchone()[0])

def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def run(godot, dotnet):
    dll = HERE / 'bin' / 'Release' / 'net11.0' / 'Compatibility.dll'
    game = PROJECT / '.godot/mono/temp/bin/Debug/Fronglet.dll'
    if not dll.is_file() or not game.is_file():
        raise ValueError("Build Compatibility (Release) and Fronglet (Debug), then import the project first.")
    with tempfile.TemporaryDirectory(prefix='fronglet-a6-native-') as name:
        d=Path(name).resolve()
        env=dict(os.environ)
        for variable,sub in [('XDG_DATA_HOME','data'),('XDG_CONFIG_HOME','cfg'),('XDG_CACHE_HOME','cache'),
                             ('APPDATA','roaming'),('LOCALAPPDATA','local')]:
            q=d/sub; q.mkdir(); env[variable]=str(q)
        user=(d/'roaming/Godot/app_userdata/Fronglet' if os.name=='nt' else d/'data/godot/app_userdata/Fronglet')
        user.mkdir(parents=True)
        env.update(FRONGLET_A6_ROOT=str(d),FRONGLET_A6_USER=str(user))
        (d/'a6-native-fixture').write_text('isolated synthetic fixture only')
        seedproc=subprocess.run([dotnet,str(dll),'--native-seed'],capture_output=True,env=env,timeout=30)
        if seedproc.returncode: raise RuntimeError('Synthetic seed failed; no game started')
        seed=json.loads(seedproc.stdout)
        if not re.fullmatch('[a-f0-9]{32}',seed['id']):raise ValueError('Bad synthetic ID')
        world=user/'worlds'/seed['id']; world.mkdir(parents=True)
        db=world/'world.sqlite'; db.write_bytes(base64.b64decode(seed['snapshot'],validate=True))
        before=read(db)
        cmd=[str(godot),'--headless','--path',str(PROJECT),'--audio-driver','Dummy','--max-fps','60','--script','res://tools/v004/a6/native-save.gd']
        with open(d/'console.txt','wb') as log:
            gameproc=subprocess.Popen(cmd,env=env,stdout=log,stderr=subprocess.STDOUT)
            try:
                stop=time.monotonic()+50
                while gameproc.poll() is None and time.monotonic() < stop:
                    time.sleep(.15)
                    try: sample=read(db)
                    except (sqlite3.Error,ValueError):continue
                    # Requiring a changed snapshot and a real rotated backup rules out mistaking creation for an autosave.
                    if sample['Time']>before['Time'] and any((world/'backups').glob('*.sqlite')):
                        auto=sample
                        break
                else: raise RuntimeError('Timed autosave not observed in isolated app (check Godot user-data routing and import)')
                time.sleep(.65)  # let live unsaved simulation advance beyond its most recent checkpoint
                (d/'request-close').touch()
                if gameproc.wait(timeout=15)!=0: raise RuntimeError('WM close did not finish normally')
            finally:
                if gameproc.poll() is None:
                    gameproc.terminate()
                    try:gameproc.wait(timeout=3)
                    except subprocess.TimeoutExpired:gameproc.kill();gameproc.wait(timeout=5)
        version=(d/'loaded-version').read_text()
        source_version=re.search(r'^config/version="([^"]+)"$',(PROJECT/'project.godot').read_text(),re.M)
        if not source_version or version!=source_version[1]:raise ValueError("Running Godot version disagrees with source")
        final=read(db); backups=[read(p) for p in (world/'backups').glob('*.sqlite')]
        for v in [auto,final,*backups]:
            if v['SaveId']!=seed['id'] or v['ModelProfiles']!=before['ModelProfiles'] or v['TerrainVersion']!=2:
                raise ValueError('Identity, portable profiles, or geography changed')
        if not (final['Time']>auto['Time'] and any(b['Time']==auto['Time'] for b in backups)):
            raise ValueError('Close did not preserve newer progress and previous autosave')
        return dict(gate='G6', scope='Godot-headless-mock', status='PASS',timedAutosave=True,wmClose=True,
                    persistedAutoSeconds=auto['Time'],persistedCloseSeconds=final['Time'],buildDllSha256=digest(game),applicationVersion=version,
                    mock=True,realModel='NOT RUN')
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',type=Path,required=True);p.add_argument('--dotnet',default='dotnet')
    a=p.parse_args()
    try:print(json.dumps(run(a.godot.resolve(),a.dotnet)))
    except (OSError,ValueError,RuntimeError,subprocess.SubprocessError) as e:
        print(json.dumps(dict(gate='G6',status='FAIL',message=str(e) if isinstance(e,(ValueError,RuntimeError)) else type(e).__name__)),file=sys.stderr);sys.exit(1)
