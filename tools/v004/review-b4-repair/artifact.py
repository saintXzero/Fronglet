"""Verify the exact Windows inner ZIP, its committed identity and runtime digest continuity."""
import argparse, hashlib, io, json, stat, sys, zipfile
from pathlib import Path

MANAGED={'Fronglet.dll','Fronglet.Core.dll','Fronglet.Props.dll','Fronglet.PropWorld.dll'}
def sha(data):
    return hashlib.sha256(data).hexdigest()
def require(ok,message):
    if not ok: raise ValueError(message)
def inspect(path):
    archive=path.read_bytes()
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        records=z.infolist()
        require(0<len(records)<1_000 and sum(x.file_size for x in records)<500_000_000,'unexpected package shape')
        observed={}
        folded=set()
        manifest=None
        for record in records:
            name=record.filename;rel=name.split('/')
            require(not record.is_dir() and not any(x in ('.','..','') for x in rel)
                    and ':' not in name and '\\' not in name and '\0' not in name
                    and not stat.S_ISLNK(record.external_attr>>16) and name.casefold() not in folded,
                    'unsafe package entry or duplicate alias')
            folded.add(name.casefold())
            contents=z.read(record)  # CRC checked by zipfile before SHA-256
            if name=='PACKAGE.json':manifest=json.loads(contents)
            else: observed[name]=sha(contents)
        require(manifest and manifest['version']=='0.04' and manifest['files']==observed,'exact package manifest mismatch')
        managed=manifest['shape']['managedDir']
        runtime={x:observed[managed+'/'+x] for x in MANAGED}
        require(runtime['Fronglet.dll']==manifest['shape']['managedAssemblySha256'],'actual managed identity mismatch')
        return dict(sha256=sha(archive), members=len(records), verifiedPayloads=len(observed), source=manifest['source'],
                    dotnetRuntime=manifest['runtime'], appAssemblies=runtime, pck=observed['Fronglet.pck'],
                    template=observed['Fronglet.exe'], managedDir=managed, WindowsExecution='NOT RUN by this verifier')

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('package',type=Path);parser.add_argument('--compare',type=Path)
    parser.add_argument('--expect-commit');parser.add_argument('--expect-tree');parser.add_argument('--expect-sha256')
    a=parser.parse_args(); current=inspect(a.package)
    if a.expect_commit:require(current['source']['commit']==a.expect_commit,'commit mismatch')
    if a.expect_tree:require(current['source']['tree']==a.expect_tree,'tree mismatch')
    if a.expect_sha256:require(current['sha256']==a.expect_sha256,'ZIP digest mismatch')
    result={'artifact':current,'integrity':'PASS: CRC, SHA-256, exact recorded source and complete payload membership'}
    if a.compare:
        baseline=inspect(a.compare)
        result['comparedBaseline']={'source':baseline['source'],'sha256':baseline['sha256'],
            'identicalManagedAssemblyBytes':sorted(n for n,v in current['appAssemblies'].items() if baseline['appAssemblies'][n]==v),
            'changedManagedAssemblyBytes':sorted(n for n,v in current['appAssemblies'].items() if baseline['appAssemblies'][n]!=v),
            'sameReleaseTemplate':current['template']==baseline['template'],'samePckBytes':current['pck']==baseline['pck'],
            'limitation':'Byte equality does not substitute for Windows acceptance of the repaired driver'}
    print(json.dumps(result,indent=2))
if __name__=='__main__':main()
