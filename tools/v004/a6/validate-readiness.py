"""Validate the evidence envelope in a *freshly extracted* single return. Offline; read-only."""
import argparse, hashlib, json, re, sys
from pathlib import Path, PurePosixPath

class Invalid(ValueError):
    pass

def must(test, why):
    if not test: raise Invalid(why)

def object_pairs(pairs):
    result={}
    for key,value in pairs:
        must(key not in result, "duplicate JSON key: "+key)
        result[key]=value
    return result

def digest(file):
    with file.open('rb') as f: return hashlib.file_digest(f,'sha256').hexdigest()

def validate(root, expected_commit=None, expected_tree=None):
    root=root.resolve(strict=True)
    def member(rel):
        must(isinstance(rel,str) and rel and '\\' not in rel and ':' not in rel, "invalid archive-relative path")
        p=PurePosixPath(rel)
        must(not p.is_absolute() and p.as_posix()==rel and all(x not in ('..','.') for x in p.parts),"non-canonical archive-relative path")
        f=root.joinpath(*p.parts)
        must(f.resolve(strict=True).is_relative_to(root) and all(not x.is_symlink() for x in (f,*f.parents) if x.is_relative_to(root)) and f.is_file(),"invalid evidence file: "+rel)
        return f
    obj=json.loads(member('release/READINESS.json').read_text(encoding='utf-8-sig'),object_pairs_hook=object_pairs)
    must(isinstance(obj,dict) and type(obj.get('schema')) is int and obj['schema']==1 and obj.get('version')=='0.04', "expected v0.04 schema 1")
    def desc(x):return isinstance(x,str) and bool(x.strip())
    def h(s,n):return isinstance(s,str) and re.fullmatch('[a-f0-9]{'+str(n)+'}',s) is not None
    src=obj.get('source')
    must(isinstance(src,dict) and all(h(src.get(k),40) for k in ('commit','tree')), "missing exact source commit/tree")
    must(expected_commit is None or expected_commit==src['commit'], "source commit disagrees with replay")
    must(expected_tree is None or expected_tree==src['tree'], "source tree disagrees with replay")
    for group,keys in {'platform':['os','architecture'],'tools':['godot','dotnet'],'runtime':['llama','models']}.items():
        values=obj.get(group)
        must(isinstance(values,dict), "missing "+group)
        for k in keys:
            v=values.get(k);must(desc(v) or (isinstance(v,dict) and bool(v)) or (isinstance(v,list) and bool(v)),group+'.'+k+" needs an identity or explicit unavailability")
    gates=obj.get('gates')
    must(isinstance(gates,dict) and set(gates)=={'G'+str(i) for i in range(9)},"exactly G0–G8 required")
    passed=0
    for gid,g in gates.items():
        must(isinstance(g,dict) and g.get('status') in ('PASS','FAIL','NOT RUN'), gid+": unknown gate status")
        ev=g.get('evidence');lim=g.get('limitations')
        must(isinstance(ev,list) and all(desc(x) for x in ev) and len(ev)==len(set(ev)), gid+": invalid evidence list")
        must(isinstance(lim,list) and all(desc(x) for x in lim), gid+": invalid limitations")
        if g['status']=='PASS':
            must(bool(ev),gid+": PASS without evidence");passed+=1
        else: must(bool(lim),gid+": unpassed gate needs a specific limitation")
        for path in ev:
            must(path not in ('release/READINESS.json','SHA256SUMS.txt'),gid+": readiness is not its own evidence")
            must(member(path).stat().st_size>0,gid+": empty evidence")
    a=obj.get('artifact')
    must(isinstance(a,dict) and {'status','path','sha256','sourceCommit'}<=a.keys(),"artifact identity or absence must be explicit")
    status=a['status']
    must(status in ('BUILT','NOT BUILT'),"unrecognized artifact status")
    if status=='BUILT':
        must(isinstance(a['path'],str) and a['path'].startswith('artifacts/') and h(a['sha256'],64) and a['sourceCommit']==src['commit'],"bad artifact source/hash")
        must(digest(member(a['path']))==a['sha256'],"artifact bytes disagree with recorded digest")
    else:
        must(all(a[k] is None for k in ('path','sourceCommit','sha256')),"unbuilt artifact must not claim identity")
    blockers=obj.get('blockers')
    must(isinstance(blockers,list) and all(desc(x) for x in blockers),"blockers must be a string array")
    complete=(passed==9 and status=='BUILT' and not blockers)
    overall=obj.get('overall')
    must(overall in ('PARTIAL','READY') and ((overall=='READY' and complete) or (overall=='PARTIAL' and bool(blockers))),"overall status contradicts gate/artifact/blocker state")
    return dict(schema=1,overall=overall,gatesPassed=passed,status='PASS',scope='manifest shape, local evidence paths, artifact bytes; not an independent rerun of gates')

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--root',required=True,type=Path)
    p.add_argument('--expect-commit');p.add_argument('--expect-tree');a=p.parse_args()
    try:print(json.dumps(validate(a.root,a.expect_commit,a.expect_tree)))
    except (OSError,ValueError,TypeError) as e:
        print(json.dumps({'status':'FAIL','reason':str(e) if isinstance(e,Invalid) else type(e).__name__}),file=sys.stderr);return 1
    return 0
if __name__=='__main__':sys.exit(main())
