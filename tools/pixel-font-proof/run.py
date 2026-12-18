#!/usr/bin/env python3
"""Exercise the real Fronglet hub on disposable committed-source copies; no network or personal data."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import uuid
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
FACE = Path('assets/gui/fonts/ReedPixel.ttf')
PROBE = 'res://tests/next/pixel-font/native.gd'
MARK = 'FRONGLET_FONT_PROOF '

def snapshot_source(source, targets):
    # Read only actual blobs under the current, named trees. git archive can try to inspect
    # attributes in unrelated omitted historical trees on Sam's deliberately sparse checkout.
    output=subprocess.check_output(['git','ls-tree','-r','-z','HEAD','--',*targets],cwd=source)
    entries=[]
    for entry in output.split(b'\0'):
        if not entry: continue
        meta, name=entry.split(b'\t',1)
        mode, kind, oid=meta.split()
        name=name.decode('utf-8')
        if kind != b'blob' or mode not in (b'100644', b'100755') or '\\' in name or ':' in name or Path(name).is_absolute() or '..' in Path(name).parts:
            raise ValueError(f'Unexpected source entry: {name}')
        entries.append((name,oid))
    raw=subprocess.check_output(['git','cat-file','--batch'],input=b''.join(oid+b'\n' for _,oid in entries),cwd=source)
    files={}; pos=0
    for name,oid in entries:
        end=raw.index(b'\n',pos)
        got,kind,size=raw[pos:end].split()
        if got!=oid or kind!=b'blob': raise ValueError('Bad source object: '+name)
        pos=end+1
        data=raw[pos:pos+int(size)]
        pos+=len(data)
        if len(data)!=int(size) or raw[pos:pos+1]!=b'\n': raise ValueError('Truncated source object')
        pos+=1
        files[name]=data
    return files

def install(snapshot, root):
    root.mkdir(exist_ok=True)
    for name,data in snapshot.items():
        dest=root/name
        dest.parent.mkdir(parents=True,exist_ok=True)
        dest.write_bytes(data)

def run(argv, cwd, env, timeout=180, marker=None):
    out = subprocess.run(argv, cwd=cwd, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                         encoding='utf-8', errors='replace', timeout=timeout)
    if marker:
        rows = [json.loads(line.split(marker,1)[1]) for line in out.stdout.splitlines() if line.startswith(marker)]
        if out.returncode == 0 and len(rows) == 1 and not rows[0]['failures']:
            return rows[0]
    elif out.returncode == 0:
        return out.stdout.strip()
    raise RuntimeError(f'{Path(str(argv[0])).name} failed ({out.returncode}):\n{out.stdout[-6000:]}')

def proof(args):
    gd = Path(args.godot).expanduser().resolve(strict=True)
    dot = Path(shutil.which(str(args.dotnet)) or args.dotnet).resolve(strict=True)
    packages = gd.parent / 'GodotSharp' / 'Tools' / 'nupkgs'
    if not packages.is_dir(): raise SystemExit('Pass the Godot .NET binary next to GodotSharp, not a standard binary.')
    # HEAD only, scoped to current source. No .git, untracked files, saves or working owner configs.
    targets = ['Fronglet.csproj','project.godot','Main.tscn','assets','src','tools','tests/next/pixel-font','tests/next/pixel-theme']
    snapshot = snapshot_source(args.source, targets)
    result = {'source':subprocess.check_output(['git','rev-parse','HEAD'],cwd=args.source,text=True).strip(),'arms':[]}
    with tempfile.TemporaryDirectory(prefix='fronglet-font-proof-') as name:
        work = Path(name).resolve()
        profile = 'Fronglet-FontProof-' + uuid.uuid4().hex
        env = os.environ.copy()
        for key in ('XDG_DATA_HOME','XDG_CONFIG_HOME','XDG_CACHE_HOME','APPDATA','LOCALAPPDATA','DOTNET_CLI_HOME','NUGET_PACKAGES'):
            d=work/key; d.mkdir(); env[key]=str(d)
        env.update(DOTNET_ROOT=str(dot.parent), DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', MSBuildEnableWorkloadResolver='false',
                   NUGET_CERT_REVOCATION_MODE='offline', DOTNET_NOLOGO='1', DOTNET_CLI_USE_MSBUILD_SERVER='0',
                   MSBUILDDISABLENODEREUSE='1', MSBUILDNOINPROCNODE='0', PATH=str(dot.parent)+os.pathsep+env.get('PATH',''))
        # Godot SDK discovery happens before the normal restore; nearest NuGet.Config feeds both.
        cfg=ET.Element('configuration'); feeds=ET.SubElement(cfg,'packageSources'); ET.SubElement(feeds,'clear')
        ET.SubElement(feeds,'add', key='godot-offline',value=str(packages))
        ET.ElementTree(cfg).write(work/'NuGet.Config', encoding='utf-8',xml_declaration=True)
        result['engine']=run([gd,'--version'],work,env)
        result['sdk']=run([dot,'--version'],work,env)
        for group in ('cold','warm'):
            arm_dir = work/group
            font = arm_dir/FACE
            if group=='warm':
                # Import *only* this font in a minimal temporary project. Leave the cache in place;
                # never copy someone else's .godot/imported folder, and never start the full game editor.
                font.parent.mkdir(parents=True); font.write_bytes(snapshot[FACE.as_posix()])
                (arm_dir/'project.godot').write_text('config_version=5\n[application]\nconfig/name="'+profile+'"\n')
                run([gd,'--headless','--path',str(arm_dir),'--import'],arm_dir,env)
                assert font.with_suffix('.ttf.import').exists()
            install(snapshot,arm_dir)
            # Never collect the owner's configurations, even if they happen to have been committed.
            config=arm_dir/'config'; config.mkdir()
            (config/'world.json').write_text('{"mode":"mock","autosaveEnabled":false}',encoding='utf-8')
            profiles=[dict(registryId=sp+'-default',displayName='Font proof '+sp,apiModelId='proof-'+sp,
                           endpoint='http://127.0.0.1:1/v1') for sp in ('ground','sun')]
            (config/'model-settings.json').write_text(json.dumps(dict(version=1,profiles=profiles)),encoding='utf-8')
            (arm_dir/'override.cfg').write_text('[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name="'+profile+'"\n')
            run([dot,'build','Fronglet.csproj','--configfile',str(work/'NuGet.Config'),'--nologo','-m:1','-nr:false',
                 '-p:BuildInParallel=false','-p:RestoreDisableParallel=true','-p:NuGetAudit=false',
                 '-p:UseSharedCompilation=false','--disable-build-servers'],arm_dir,env)
            if group=='cold':
                assert not font.with_suffix('.ttf.import').exists() and not list((arm_dir/'.godot/imported').glob('ReedPixel*'))
                result['ttf_sha256']=hashlib.sha256(font.read_bytes()).hexdigest()  # evidence only; not a hardcoded gate
            display=[] if args.displayed else ['--headless']
            for arm in (('cold','missing','corrupt','oversize') if group=='cold' else ('warm','warm-no-source')):
                if arm in ('missing','warm-no-source'): font.unlink()
                if arm=='corrupt': font.write_bytes(b'Not a font file, intentionally.')
                if arm=='oversize': font.write_bytes(bytes(1024*1024+1))
                row=run([gd,*display,'--path',str(arm_dir),'--audio-driver','Dummy','--rendering-method','gl_compatibility',
                         '--resolution','1440x900','--quit-after','900','--script',PROBE,'--','--font-proof-profile='+profile,'--font-proof-arm='+arm],
                        arm_dir,env,marker=MARK)
                assert row['arm']==arm
                result['arms'].append(row)
                if args.theme and arm in ('cold','warm'):
                    theme=run([gd,*display,'--path',str(arm_dir),'--audio-driver','Dummy','--rendering-method','gl_compatibility',
                               '--resolution','1440x900','--quit-after','900','--script','res://tests/next/pixel-theme/native.gd'],
                              arm_dir,env,marker='FRONGLET_PIXEL_THEME_RESULT ')
                    result.setdefault('theme',{})[arm]=theme
                print(f"{arm}: passed {row['assertions']} assertions ({row['family']})",flush=True)
    return result

if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--godot',required=True,help='Absolute path to Godot .NET executable')
    ap.add_argument('--dotnet',default='dotnet',help='Path to .NET SDK executable (or on PATH)')
    ap.add_argument('--source',type=Path,default=ROOT,help='Git checkout at the exact integrated HEAD to test')
    ap.add_argument('--theme',action='store_true',help='Also run existing Settings→New World theme tests in each healthy arm')
    ap.add_argument('--displayed',action='store_true',help='Use the real native window instead of headless; do not capture desktop pixels')
    ap.add_argument('--out',type=Path,help='Optional JSON result (no raw machine paths)')
    a=ap.parse_args()
    if a.theme and not a.displayed:
        ap.error('--theme requires --displayed: the layout proof needs a nonzero native window.')
    res=proof(a)
    report=json.dumps(res,indent=2,ensure_ascii=False)+'\n'
    if a.out: a.out.write_text(report,encoding='utf-8')
    else: print(report)
