"""B4 independent, offline Windows packaging checks. No executable from a package runs."""
import argparse, contextlib, hashlib, importlib.util, json, os, struct, subprocess, sys
import tempfile
from pathlib import Path, PurePosixPath
ROOT=Path(__file__).resolve().parents[3]
def make_module():
    spec=importlib.util.spec_from_file_location('b4_candidate_pack',ROOT/'tools/package-windows/package.py')
    module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module);return module
def git(*a):
    return subprocess.check_output(['git','-C',str(ROOT),*a])
def digest(data):
    return hashlib.sha256(data).hexdigest()
def need(ok,message):
    if not ok: raise ValueError(message)
def read_pck(path):
    # Independent data-directory reader for the unencrypted 4.7.2 Windows target.
    data=path.read_bytes()
    magic,fmt,major,minor,patch,flags,base,directory=struct.unpack_from('<4s5I2Q',data,0)
    need(magic==b'GDPC' and fmt in (3,4) and (major,minor,patch)==(4,7,2) and flags in (0,2),'unknown PCK header')
    at=directory
    def pop(code):
        nonlocal at
        vals=struct.unpack_from(code,data,at); at+=struct.calcsize(code);return vals
    count,=pop('<I'); records={}
    for _ in range(count):
        n,=pop('<I'); name=data[at:at+n].rstrip(b'\0').decode().removeprefix('res://');at+=n
        offset,size,md5,mode=pop('<QQ16sI'); pos=base+offset
        need(mode==0 and base<=pos<=pos+size<=directory and name not in records,'bad PCK entry')
        records[name]=data[pos:pos+size]
    return records
def write_fixture(path,entries):
    # Synthetic resources are labels, not executable scripts or model files.
    base=96; data=bytearray(); directory=bytearray(struct.pack('<I',len(entries)))
    for k,v in sorted(entries.items()):
        s=k.encode(); n=len(s)+(-len(s)%4)
        directory+=struct.pack('<I',n)+s.ljust(n,b'\0')+struct.pack('<QQ16sI',len(data),len(v),bytes(16),0)
        data+=v
    header=struct.pack('<4s5I2Q',b'GDPC',4,4,7,2,2,base,base+len(data))
    path.write_bytes(header.ljust(base,b'\0')+data+directory)
def portable_closure(managed):
    deps=json.loads((managed/'Fronglet.deps.json').read_text(encoding='utf-8-sig'))
    label=deps['runtimeTarget']['name']
    need(label.endswith('/win-x64'),'not win-x64')
    required=set()
    for package,entry in deps['targets'][label].items():
        for group in ('runtime','native'):
            for rel in entry.get(group,{}):
                name=PurePosixPath(rel).name
                if name.endswith(('.dll','.dat')): required.add(name.casefold())
    need('fronglet.dll' in required,'no root assembly in declared target')
    physically={p.name.casefold() for p in managed.iterdir() if p.is_file()}
    return sorted(required-physically),len(required)
def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--package',type=Path);args=parser.parse_args()
    m=make_module();results={}
    def chk(name,ok):results[name]=bool(ok)
    def reject(thunk):
        try: thunk()
        except (ValueError,FileNotFoundError,KeyError):return True
        else:return False
    with tempfile.TemporaryDirectory(prefix='B4 Açúcar ') as temp:
        q=Path(temp);stage=q/'staged';stage.mkdir();m.stage(stage)
        actual={p.relative_to(stage).as_posix() for p in stage.rglob('*') if p.is_file()}
        # Stage a changed tracked file and an untracked file only in an independent synthetic
        # fixture repo, not the live checkout; ordinary HEAD source must still win.
        fixture=q/'git fixture';fixture.mkdir()
        def fg(*a):
            subprocess.run(['git','-C',str(fixture),*a],stdout=subprocess.DEVNULL,stderr=subprocess.PIPE,check=True)
        fg('-c','init.templateDir=','init','-q')
        (fixture/'src').mkdir();(fixture/'src/T.cs').write_text('// committed marker\n')
        fg('add','--','src/T.cs');fg('-c','user.name=B4','-c','user.email=b4@fronglet.invalid','-c','commit.gpgsign=false','commit','-qm','Synthetic source fixture')
        (fixture/'src/T.cs').write_text('// local marker\n');(fixture/'src/Extra.cs').write_text('// untracked marker\n')
        old=m.ROOT;m.ROOT=fixture
        try:
            target=q/'clean fixture staging';target.mkdir();m.stage(target)
            chk('stager-uses-committed-not-modified-or-untracked-files',
                (target/'src/T.cs').read_text()=='// committed marker\n' and not (target/'src/Extra.cs').exists())
        finally:m.ROOT=old
        chk('actual-staged-product-has-game-and-export-entry',{'project.godot','Main.tscn','Fronglet.csproj','tools/package-windows/ExportSmoke.cs'}.issubset(actual))
        chk('actual-staged-product-excludes-config-and-reports',not any(x.split('/')[0] in ('config','reports','tests','work','.git') for x in actual))
        chk('public-config-sidecars-from-Git',len(m.CONFIG)==6 and all(digest(git('show','HEAD:'+rel))==d for rel,d in m.CONFIG.items()))
        hand={'project.binary':b'fixture config','Main.tscn':b'fixture scene'}
        for k in (*m.RAW,*m.RES):hand[k]=b'fixture resource'
        pack=q/'test.pck';write_fixture(pack,hand)
        chk('whole-synthetic-directory-accepted-and-decoded',m.indexed_pck(pack)==len(hand) and read_pck(pack)==hand)
        for k in ['Main.tscn','assets/gui/fonts/ReedPixel.ttf','project.binary']:
            write_fixture(pack,{path:v for path,v in hand.items() if path!=k})
            chk('missing-'+k+'-rejected',reject(lambda:m.indexed_pck(pack)))
        d=q/'managed';d.mkdir()
        target='net11.0/win-x64';deps={'runtimeTarget':{'name':target},'targets':{target:{'Fronglet/1':{'runtime':{'Fronglet.dll':{}}},
            'runtimepack.Microsoft.NETCore.App.Runtime.win-x64/11.0.1':{'runtime':{'System.Text.Json.dll':{}},'native':{'coreclr.dll':{}}}}}}
        (d/'Fronglet.deps.json').write_text(json.dumps(deps))
        for name in ('Fronglet.dll','System.Text.Json.dll','coreclr.dll'):(d/name).write_bytes(b'fixture')
        chk('independent-runtime-closure-accepts-all-declared-files',portable_closure(d)==([],3))
        (d/'System.Text.Json.dll').unlink()
        chk('independent-runtime-closure-rejects-one-lost-managed-assembly',portable_closure(d)==(['system.text.json.dll'],3))
    if args.package:
        root=args.package.resolve();manifest=m.verify(root);records=read_pck(root/'Fronglet.pck')
        chk('export-includes-project-binary',bool(records.get('project.binary')))
        exe=(root/'Fronglet.exe').read_bytes();off=struct.unpack_from('<I',exe,0x3c)[0]
        chk('export-PE-is-native-windows-AMD64',exe[:2]==b'MZ' and exe[off:off+4]==b'PE\x00\x00' and struct.unpack_from('<H',exe,off+4)[0]==0x8664)
        d=root/manifest['shape']['managedDir'];missing,count=portable_closure(d)
        chk('export-declared-runtime-closure',count>5 and not missing)
    report={'source':git('rev-parse','HEAD').decode().strip(),'tree':git('rev-parse','HEAD^{tree}').decode().strip(),
            'nativeWindows':'NOT RUN','declaredChecks':results,'status':'PASS' if all(results.values()) else 'FAIL'}
    print(json.dumps(report,indent=2));return 0 if all(results.values()) else 1
if __name__=='__main__':sys.exit(main())
