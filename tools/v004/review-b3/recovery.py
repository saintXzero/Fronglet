"""Reproduce the ordinary hub's machine-store recovery on a fresh synthetic user."""
import argparse, os, subprocess, tempfile
from pathlib import Path
p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',required=True,type=Path)
args=p.parse_args()
root=Path(__file__).resolve().parents[3]
with tempfile.TemporaryDirectory(prefix='fronglet-b3-') as name:
    sandbox=Path(name).resolve();env=dict(os.environ)
    for var,child in [('XDG_CONFIG_HOME','cfg'),('XDG_DATA_HOME','data'),('XDG_CACHE_HOME','cache'),('APPDATA','roaming'),('LOCALAPPDATA','local')]:
        path=sandbox/child;path.mkdir();env[var]=str(path)
    user=(sandbox/'roaming/Godot/app_userdata/Fronglet' if os.name=='nt' else sandbox/'data/godot/app_userdata/Fronglet')
    (user/'direct-backend').mkdir(parents=True)
    (user/'b3-fixture-marker').write_text('disposable B3 fixture')
    (user/'direct-backend/direct-setups-v1.json').write_text('{not a valid machine selection')
    env['FRONGLET_B3_USER']=str(user)
    cmd=[str(args.godot.resolve()),'--headless','--path',str(root),'--script','res://tools/v004/review-b3/recovery.gd']
    test=subprocess.run(cmd,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,timeout=40)
    for line in test.stdout.splitlines():
        if line.startswith(('B3 ','B3_','SCRIPT ERROR:','ERROR:')):
            print(line)
    if test.returncode!=0 or 'B3_ORDINARY_CORRUPT_SETUP_OK' not in test.stdout:
        raise SystemExit(1)
