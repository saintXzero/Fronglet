"""B6 read-only post-integration scope and provenance check for the exact acceptance-repair candidate."""
import argparse, fnmatch, hashlib, json, re, struct, subprocess
from pathlib import Path
BASE='d529180e8cfff95509385c3b0a2c2685637fcfdf'
TREE='19bba4867a219b0bbd5583f46fd462e3836977ae'
TAG='790cbace4b1d0825168be8cf4e540c91f7d5b5d9'
ROLE={'A4','A5','A6','B4','B5','B6'}
def require(value, message):
    if not value:
        raise ValueError(message)
def report(repo,own):
    def git(*args):
        return subprocess.check_output(['git','-C',str(repo),*args])
    def rev(ref):
        return git('rev-parse',ref).decode().strip()
    require(rev(BASE+'^{tree}')==TREE,'mismatched baseline tree')
    require(rev('refs/tags/v0.03.7^{}')==TAG,'public release tag changed')
    require(git('tag','--list').splitlines()==[b'v0.03.7'] and not git('remote').strip(),'unexpected tag or remote')
    require(not git('status','--porcelain','--untracked-files=all').strip(),'uncommitted source')
    head=rev('HEAD'); end=rev('HEAD^{tree}')
    def tree(ref):
        result={}
        for row in git('ls-tree','-rz','--full-tree',ref).split(b'\0'):
            if not row:continue
            meta,path=row.split(b'\t',1)
            result[path.decode()]=meta
        return result
    old,new=tree(BASE),tree(head)
    require(all(old.get(p)==new.get(p) for p in own['protectedConfig']),'protected public settings changed')
    require('config/model-settings.json' not in new,'private override checked in')
    require(re.search(rb'^config/version="0\.04"\r?$',git('show','HEAD:project.godot'),re.M),'incorrect candidate version')
    skipped=[x[2:].decode() for x in git('ls-files','-v','-z').split(b'\0') if x.startswith(b'S ')]
    require(len(skipped)==2766 and all(new.get(p)==old.get(p) for p in skipped),'sparse history changed')
    paths={p for p in old.keys()|new.keys() if old.get(p)!=new.get(p)}
    require(not any(fnmatch.fnmatchcase(p,f) for p in paths for f in own['prohibited']),'protected production path changed')
    allowed={a['id'].lower():a['paths'] for a in own['agents']}
    seen=set()
    revisions=git('rev-list','--reverse',BASE+'..HEAD').decode().splitlines()
    for rev_id in revisions:
        role_addr=git('show','-s','--format=%ae',rev_id).decode().strip()
        require(role_addr.endswith('@fronglet.invalid'),'unexpected author')
        role=role_addr.split('@')[0]
        if role.upper() in ROLE:
            seen.add(role.upper())
            changed=git('diff','--name-only','-z',rev_id+'^',rev_id).decode().split('\0')[:-1]
            require(all(any(fnmatch.fnmatchcase(p,f) for f in allowed[role]) for p in changed),'path outside declared owner scope: '+role)
        else:
            require(role=='dot','unknown author')
            changed=git('diff','--name-only','-z',rev_id+'^',rev_id).decode().split('\0')[:-1]
            require(all(p.startswith('reports/v004/acceptance-repair/') for p in changed),'unrecorded coordinator write')
    return {'status':'PASS','baseline':BASE,'baselineTree':TREE,'sourceCommit':head,'sourceTree':end,
            'commits':len(revisions),'roleAuthors':sorted(seen),'changedPaths':len(paths),
            'protectedConfigStates':len(own['protectedConfig']),'historicalEntriesUnchanged':len(skipped),
            'version':'0.04','existingTagUnchanged':True,'remoteConfigured':False}
def export_identity(repo,package,source):
    """No executable launched: bind this exact on-disk export and only its contents."""
    root=package.resolve(strict=True)
    require(not any(p.is_symlink() for p in root.rglob('*')),'symlink in export')
    m=json.loads((root/'PACKAGE.json').read_bytes())
    expected={'commit':source['sourceCommit'],'tree':source['sourceTree']}
    require(m['source']==expected and m['version']=='0.04','artifact source is not exact candidate')
    files={p.relative_to(root).as_posix():p for p in root.rglob('*') if p.is_file()}
    require(set(files)==set(m['files'])|{'PACKAGE.json'},'incomplete export inventory')
    config=sorted(k for k in m['files'] if k.startswith('config/'))
    require(len(config)==6 and 'config/model-settings.json' not in config,'unexpected packaged override/config')
    for k,h in m['files'].items():
        body=files[k].read_bytes()
        require(hashlib.sha256(body).hexdigest()==h,'wrong export hash: '+k)
        if k in config:
            tracked=subprocess.check_output(['git','-C',str(repo),'show','HEAD:'+k])
            require(body==tracked,'exported config differs from public Git object')
        for marker in ('/workspace/scratch/','/home/agent/'):
            require(marker.encode() not in body and marker.encode('utf-16le') not in body,'unexpected private workspace path')
    pe=files['Fronglet.exe'].read_bytes(); off,=struct.unpack_from('<I',pe,0x3c)
    require(pe[:2]==b'MZ' and pe[off:off+4]==b'PE\x00\x00' and struct.unpack_from('<H',pe,off+4)[0]==0x8664,'not Windows AMD64 PE')
    pck=files['Fronglet.pck'].read_bytes()
    require(pck[:4]==b'GDPC','not Godot pack')
    flags,base,di=struct.unpack_from('<IQQ',pck,20)
    n,=struct.unpack_from('<I',pck,di)
    require(0<n<50000,'unexpected pack directory')
    seen=set()
    off=di+4
    for _ in range(n):
        size,=struct.unpack_from('<I',pck,off);off+=4
        require(0<size<=4096,'bad pack entry')
        name=pck[off:off+size].rstrip(b'\x00').decode().removeprefix('res://')
        require(name not in seen and not any(x.casefold() in ('bin','obj') for x in name.split('/')),'unexpected packed build cache')
        seen.add(name);off+=size+36
    require('project.binary' in seen,'missing project.binary')
    return {'status':'PASS','packageSource':expected,'publicConfigsMatched':len(config),'windowsPayloads':len(m['files']),
            'packEntries':n,'architecture':'AMD64','windowsExecution':'NOT RUN (content inspection only)'}

def apply_adjustments(own,ledger):
    """Recognize only the explicitly approved fixture-only exception to the input map."""
    require(ledger['schema']==1 and isinstance(ledger['adjustments'],list) and len(ledger['adjustments'])==1,
            'unexpected ownership adjustment ledger')
    row,=ledger['adjustments']
    require((row['lane'],row['path'],row['baselineOwner'])==('A6','tools/v004/a6/Program.cs','A6') and
            bool(row['reason'].strip()) and bool(row['restriction'].strip()),'unrecognized ownership adjustment')
    own=json.loads(json.dumps(own))  # never change the supplied original OWNERSHIP.json
    lane,=(a for a in own['agents'] if a['id']==row['lane'])
    lane['paths'].append(row['path'])
    return own

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('repo',type=Path);p.add_argument('ownership',type=Path)
    p.add_argument('--package',type=Path,help='Optional unpacked candidate Windows export matching the exact supplied Git source')
    p.add_argument('--approved-adjustments',type=Path,help='Recorded exact A6 actorless synthetic fixture path only')
    a=p.parse_args()
    own=json.loads(a.ownership.read_bytes())
    if a.approved_adjustments:
        own=apply_adjustments(own,json.loads(a.approved_adjustments.read_bytes()))
    receipt=report(a.repo,own)
    if a.approved_adjustments:
        receipt['approvedAdjustment']='A6 tools/v004/a6/Program.cs synthetic seed only'
    if a.package:receipt['exportInspection']=export_identity(a.repo,a.package,receipt)
    print(json.dumps(receipt,indent=2))
