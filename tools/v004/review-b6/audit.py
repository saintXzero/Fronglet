"""Independent offline B6 return verifier. Uses a fresh, disposable source bootstrap for actual Git patch replay."""
import argparse, fnmatch, hashlib, io, json, os, re, stat, subprocess, sys, tempfile, zipfile
from pathlib import Path, PurePosixPath

BASE='8e5d3a0181dc700a4d41854fe554d1b38ebd53d9'
BASEROOT='9e49f68df0f5b69e96c08c179667ce5db37ebdca'
INTACT='790cbace4b1d0825168be8cf4e540c91f7d5b5d9'
SHA='SHA256SUMS.txt'
ANYLANE={f'{c}{i}' for c in ('A','B') for i in range(1,7)}
def need(flag, reason):
    if not flag:raise ValueError(reason)
def no_duplicate(pairs):
    out={}
    for k,v in pairs:
        need(k not in out,'duplicate JSON field')
        out[k]=v
    return out
def obj(data):return json.loads(data,object_pairs_hook=no_duplicate)
def digest(data):return hashlib.sha256(data).hexdigest()
def chunks_digest(stream):
    h=hashlib.sha256()
    for b in iter(lambda:stream.read(1024*1024),b''): h.update(b)
    return h.hexdigest()
def rel(s):
    return bool(isinstance(s,str) and s and not re.search(r'[\\:\x00-\x1f]',s) and not s.startswith('/') and
                all(x not in ('','.','..') for x in s.split('/')))
def zinventory(z):
    names=set()
    for e in z.infolist():
        need(rel(e.filename) and e.filename not in names and not e.is_dir(),'ambiguous archive path')
        typ=stat.S_IFMT(e.external_attr>>16)
        need(typ in (0,stat.S_IFREG),'unexpected archive entry type')
        need(not (e.flag_bits&1),'encrypted archive entry')
        names.add(e.filename)
    return names
def digest_member(z,name):
    with z.open(name) as f:return chunks_digest(f)
def coverage(z):
    names=zinventory(z)
    need(SHA in names,'missing checksum list')
    expected={}
    for line in z.read(SHA).decode('utf-8-sig').splitlines():
        # Both coreutils text and binary marker forms accepted.
        m=re.fullmatch(r'([a-f0-9]{64}) [ *](.+)',line)
        need(m and rel(m[2]) and m[2] not in expected,'bad checksum row')
        expected[m[2]]=m[1]
    need(set(expected)==names-{SHA},'checksum coverage differs from member set')
    for name,h in expected.items():need(digest_member(z,name)==h,'checksum mismatch: '+name)
    need(z.testzip() is None,'bad ZIP CRC')
    return names
def git(repo,*args,body=None):
    cmd=['git','-c','core.hooksPath=/dev/null','-c','user.name=B6 replay','-c','user.email=b6@fronglet.invalid','-C',str(repo),*args]
    p=subprocess.run(cmd,input=body,stdout=subprocess.PIPE,stderr=subprocess.PIPE)
    p.check_returncode()
    return p.stdout
def rev(repo,key):return git(repo,'rev-parse',key).decode().strip()
def tree(repo,commit):
    res={}
    for entry in git(repo,'ls-tree','-rz','--full-tree',commit).split(b'\0'):
        if not entry:continue
        info,p=entry.split(b'\t',1);mode,kind,oid=info.decode().split()
        need(kind=='blob','nonordinary tracked object')
        res[p.decode()]=(mode,oid)
    return res
def preflight(repo,own):
    t0=tree(repo,BASE);head=rev(repo,'HEAD');tn=tree(repo,head)
    need(rev(repo,BASE+'^{tree}')==BASEROOT,'wrong baseline')
    need(rev(repo,'v0.03.7^{}')==INTACT,'release tag moved')
    need(not git(repo,'remote').strip(),'unexpected remote')
    omitted=[x[2:].decode() for x in git(repo,'ls-files','-v','-z').split(b'\0') if x.startswith(b'S ')]
    need(len(omitted)==2745 and all(t0.get(p)==tn.get(p) for p in omitted),'historical sparse entries changed')
    need(all(t0.get(p)==tn.get(p) for p in own['protectedConfig']),'public config changed')
    need('config/model-settings.json' not in t0,'unexpected tracked private settings')
    changed={p for p in t0.keys()|tn.keys() if t0.get(p)!=tn.get(p)}
    need(not any(fnmatch.fnmatchcase(p,f) for p in changed for f in own['prohibited']),'protected path changed')
    return changed
def check_writer(ownership,lane,paths):
    # These are the explicit narrow transfers recorded by the coordinator, not wildcard production ownership.
    extra={'A3':['src/UI/GameUi.cs'],'A5':['src/World/GameplayUi.cs','src/World/PlayCalibrationFlows.cs',
           'src/UI/PlayCalibrationWindow.cs','src/Inference/ConversationPreview.cs','src/UI/ConversationPreviewPanel.cs',
           'src/UI/SaveHub.cs','tests/CapacityLabRun.cs']}
    by={a['id']:a['paths'] for a in ownership['agents']}
    allowed=ownership['integrationOnly'] if lane=='COORD' else by[lane]+extra.get(lane,[])
    for p in paths:
        need(not any(fnmatch.fnmatchcase(p,f) for f in ownership['prohibited']), 'prohibited write: '+p)
        need(any(fnmatch.fnmatchcase(p,f) for f in allowed), 'write outside recorded ownership: '+lane+' '+p)
def live_proof(z,root_path,commit,treeid):
    readiness=obj(z.read(root_path))
    need(readiness['source']==dict(readiness['source'],commit=commit,tree=treeid),'wrong readiness/source stamp')
    gate=readiness['gates']
    need(set(gate)=={'G'+str(i) for i in range(9)},'missing evidence gate')
    for gid,g in gate.items():
        need(g['status'] in {'PASS','FAIL','NOT RUN'},'invalid gate status')
        if g['status']=='PASS':need(g['evidence'],'pass with no file')
        for p in g['evidence']:need(rel(p) and p!=root_path and z.getinfo(p).file_size>0,'missing evidence')
    art=readiness['artifact']
    if art['status']=='NOT BUILT':
        need(all(art[k] is None for k in ('path','sourceCommit','sha256')),'unbuilt artifact claimed')
        need(not [n for n in z.namelist() if n.startswith('artifacts/') and n.lower().endswith(('.zip','.exe','.pck','.dll'))],'unlisted artifact')
        need(readiness['overall']=='PARTIAL','unbuilt READY')
        return False
    need(art['status']=='BUILT' and rel(art['path']) and art['path'].startswith('artifacts/'),'unsupported artifact status')
    need(art['sourceCommit']==commit and digest_member(z,art['path'])==art['sha256'],'artifact source or SHA mismatch')
    with z.open(art['path']) as f, tempfile.TemporaryFile() as tmp:
        for chunk in iter(lambda:f.read(1024*1024),b''):tmp.write(chunk)
        tmp.seek(0)
        with zipfile.ZipFile(tmp) as inner:
            names=zinventory(inner)
            mpath=[n for n in names if PurePosixPath(n).name=='PACKAGE.json']
            need(len(mpath)==1,'wrong nested package count')
            manifest=obj(inner.read(mpath[0])); prefix=mpath[0][:-len('PACKAGE.json')]
            need(manifest['source']=={'commit':commit,'tree':treeid} and manifest['version']=='0.04','nested artifact built from a different source')
            filemap=manifest['files']
            need({prefix+n for n in filemap}==names-{mpath[0]},'nested manifest coverage incomplete')
            for n,h in filemap.items():need(rel(n) and digest_member(inner,prefix+n)==h,'nested payload mismatch')
            need({'Fronglet.exe','Fronglet.pck'}<=set(filemap),'not playable layout')
            need(inner.testzip() is None,'bad nested CRC')
    return True
def full(incoming,ret):
    with tempfile.TemporaryDirectory(prefix='fronglet-b6-audit-') as name, zipfile.ZipFile(incoming) as srczip, zipfile.ZipFile(ret) as z:
        source=Path(name)/'input'
        coverage(srczip); names=coverage(z)
        srczip.extractall(source)
        subprocess.run([sys.executable,'-B',str(source/'bootstrap_source.py')],check=True,capture_output=True)
        repo=source/'source'; own=obj(srczip.read('OWNERSHIP.json'))
        chain=obj(z.read('integration/CHAIN.json')); start=chain['baselineCommit']
        need(start==BASE and chain['baselineTree']==BASEROOT and rev(repo,'HEAD')==BASE,'noncanonical input')
        need(rev(repo,'HEAD^{tree}')==BASEROOT,'wrong initial tree')
        last=BASE; seen=set(); lanes=set()
        for row in chain['steps']:
            patch,raw=row['patch'],row['rawCommit']
            need(rel(patch) and patch.startswith('integration/patches/') and patch not in seen,'missing or duplicated patch')
            need(rel(raw) and raw.startswith('integration/raw-commits/') and raw not in seen,'missing or duplicated original metadata')
            seen.update((patch,raw))
            need(row['parent']==last and re.fullmatch('[a-f0-9]{40}',row['original']),'unlinked commit')
            need(row['lane'] in (ANYLANE|{'COORD'}),'unknown author lane')
            lanes.add(row['lane'])
            # Git independently extracts and applies the mail patch; no checkout of a supplied final snapshot.
            cmd=['git','-c','user.name=B6 replay','-c','user.email=b6@fronglet.invalid','-C',str(repo),'am','--keep','--keep-cr']
            proc=subprocess.run(cmd,input=z.read(patch),stdout=subprocess.PIPE,stderr=subprocess.PIPE)
            if proc.returncode:
                need(b'invalid object' in proc.stderr and b'write-tree' in proc.stderr,'patch did not apply')
                need(not git(repo,'ls-files','-u'),'unmerged entries')
                need(git(repo,'write-tree','--missing-ok').decode().strip()==row['tree'],'wrong sparse index tree')
                git(repo,'am','--continue')
            need(rev(repo,'HEAD^{tree}')==row['tree'],'applied tree differs')
            rawbytes=z.read(raw); oid=git(repo,'hash-object','-t','commit','-w','--stdin',body=rawbytes).decode().strip()
            need(oid==row['commit'] and git(repo,'rev-list','--parents','-n1',oid).decode().split()==[oid,last],'invalid commit identity')
            need(rev(repo,oid+'^{tree}')==row['tree'],'commit different tree')
            touched=git(repo,'diff','--name-only','-z',last,oid).decode().split('\0')[:-1]
            check_writer(own,row['lane'],touched)
            if row['lane']!='COORD':
                addr=git(repo,'show','-s','--format=%ae',oid).decode().strip().lower()
                need(addr.endswith('.invalid') and addr.split('@')[0]==row['lane'].lower(),'mismatched author')
            git(repo,'update-ref','HEAD',oid)
            last=oid
        need(last==chain['finalCommit'] and rev(repo,'HEAD^{tree}')==chain['finalTree'],'unexpected output head')
        need(any(row['lane']=='COORD' for row in chain['steps']) and ANYLANE<=lanes,'missing actual named lanes')
        changed=preflight(repo,own)
        old,new=tree(repo,BASE),tree(repo,last)
        entries=obj(z.read('integration/changed-files.json')); paths=set()
        prefix='integration/changed-files/'
        for ent in entries:
            p=ent['path'];need(rel(p) and p not in paths,'bad changed-file list'); paths.add(p)
            need(ent['deletion']==(p not in new),'wrong deletion flag')
            for label,mapping in [('baseline',old),('final',new)]:
                if p not in mapping:need(ent[label] is None,'unexpected tree entry');continue
                oid=mapping[p][1]
                b=git(repo,'cat-file','blob',oid)
                need(ent[label]['mode']==mapping[p][0] and ent[label]['gitBlob']==oid and ent[label]['sha256']==digest(b),'changed entry metadata mismatch')
                if label=='final':
                    need(z.read(prefix+p)==b,'changed bytes mismatch')
                    need((repo/p).read_bytes()==b,'working bytes differ')
        need(paths==changed,'changed paths incomplete')
        need({n[len(prefix):] for n in names if n.startswith(prefix)}==changed&new.keys(),'unlisted fallback bytes')
        need(not git(repo,'status','--porcelain','--untracked-files=all').strip(),'untracked or modified replay tree')
        artifact=live_proof(z,'release/READINESS.json',last,chain['finalTree'])
        return dict(status='PASS',baseline=BASE,finalCommit=last,finalTree=chain['finalTree'],steps=len(chain['steps']),changedPaths=len(changed),coveredMembers=len(names)-1,winPackageHashAndSourceVerified=artifact,windowsExecution='NOT RUN by archive audit')
def main():
    parser=argparse.ArgumentParser(description=__doc__);mode=parser.add_subparsers(dest='mode',required=True)
    s=mode.add_parser('scope');s.add_argument('source',type=Path);s.add_argument('ownership',type=Path)
    g=mode.add_parser('return');g.add_argument('original',type=Path);g.add_argument('returned',type=Path)
    a=parser.parse_args()
    if a.mode=='scope':
        changed=preflight(a.source,obj(a.ownership.read_bytes()))
        print(json.dumps({'status':'PASS','tree':rev(a.source,'HEAD^{tree}'),'changedPaths':len(changed),'protectedConfigPaths':7,'unchangedSkippedHistoricalBlobs':2745}))
    else:print(json.dumps(full(a.original,a.returned),indent=2))
if __name__=='__main__':main()
