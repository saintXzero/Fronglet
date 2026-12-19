"""Re-derive pinned Win64 package inputs and challenge the packaging gate offline."""
import argparse, io, json, os, sys, tempfile, zipfile
from pathlib import Path, PurePosixPath
from xml.etree import ElementTree as XML
from probe import digest, git, make_module

PACK_SHA='1078cb1b159bb7936fd5671ec9ff73f9352f55efb74a49c4672391f7167e9746'
CREATE_DUMP_SHA='eab13dac937aa1f39e4516cf73032f20df5b8040159a01ec1518e4d96308236a'
BINDINGS_SHA='2afe2686aacfefac36da6601b59aeb05e560f06e4970cd5036100acd2ca4249d'
APPS=['Fronglet.dll','Fronglet.Core.dll','Fronglet.Props.dll','Fronglet.PropWorld.dll','GodotSharp.dll']

def checked(f, expected):
    data=f.read_bytes()
    if digest(data)!=expected: raise ValueError(f'not the verified input {f.name}')
    return zipfile.ZipFile(io.BytesIO(data))

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--runtime-pack',type=Path,required=True)
    p.add_argument('--godot-pack',type=Path,required=True)
    o=p.parse_args()
    stock=make_module()
    lock=stock.load_runtime_lock()
    with checked(o.runtime_pack,PACK_SHA) as z, zipfile.ZipFile(o.godot_pack) as g, tempfile.TemporaryDirectory(prefix='b4 closure ') as td:
        target=Path(td)
        # Compare by explicit native/managed namespaces and actual bytes, independent
        # of PACKAGE.json. Require the authoritative physical input list from Microsoft.
        physical={n.rsplit('/',1)[1]:n for n in z.namelist() if n.startswith(('runtimes/win-x64/lib/net11.0/','runtimes/win-x64/native/'))}
        entries=[entry.attrib['Path'] for entry in XML.fromstring(z.read('data/RuntimeList.xml'))]
        from_upstream={PurePosixPath(n).name:z.read(n) for n in entries}
        dll=g.read('lib/net8.0/GodotSharp.dll')
        target_name='.NETCoreApp,Version=v11.0/win-x64'
        labels={'runtimeTarget':{'name':target_name},'targets':{target_name:{
            'Fronglet/0.04':{'runtime':dict.fromkeys(APPS,{})},
            'Microsoft.NETCore.App.Runtime.win-x64/11.0.1':{
                'runtime':{'System.Text.Json.dll':{}},'native':{'createdump.exe':{}}}}}}
        good={(f'catalogue-has-unique-and-physical-entries'):len(entries)==len(from_upstream)==195 and all(physical[n]==p for p in entries for n in (PurePosixPath(p).name,)),
              'exact-byte-lock':lock=={n:digest(b) for n,b in from_upstream.items()},
              'verified-debug-helper':digest(from_upstream['createdump.exe'])==CREATE_DUMP_SHA,
              'verified-engine-bindings':digest(dll)==BINDINGS_SHA}
        for name,data in from_upstream.items():(target/name).write_bytes(data)
        for app in APPS:(target/app).write_bytes(dll if app=='GodotSharp.dll' else b'fixture application assembly')
        good['official-runtime-fixture-accepted']=stock.inspect_runtime(target,labels,lock)==7
        def denial(label,needle,change=lambda:None,restore=lambda:None):
            change()
            try:
                stock.inspect_runtime(target,labels,lock)
            except ValueError as ex:good[label]=needle in str(ex)
            else:good[label]=False
            finally:restore()
        text_json=target/'System.Text.Json.dll'
        denial('missing-managed-runtime-rejected','Missing pinned runtime member: System.Text.Json.dll',
               text_json.unlink,lambda:text_json.write_bytes(from_upstream[text_json.name]))
        createdump=target/'createdump.exe'
        denial('wrong-createdump-bytes-rejected','Changed pinned runtime member: createdump.exe',
               lambda:createdump.write_bytes(b'wrong inert bytes'),lambda:createdump.write_bytes(from_upstream['createdump.exe']))
        extra=target/'unrelated.exe'
        denial('extra-exe-not-allowed','Unexpected file in managed/native runtime payload',
               lambda:extra.write_bytes(b'inert extra file'),extra.unlink)
        app=labels['targets'][target_name]['Fronglet/0.04']['runtime']
        denial('missing-app-declaration-rejected','Missing application dependency declaration',
               lambda:app.pop('Fronglet.Props.dll'),lambda:app.update({'Fronglet.Props.dll':{}}))
        denial('unlisted-required-payload-rejected','Unknown declared runtime dependency',
               lambda:app.update({'AnotherDependency.dll':{}}),lambda:app.pop('AnotherDependency.dll'))
    report={'source':git('rev-parse','HEAD').decode().strip(),'tree':git('rev-parse','HEAD^{tree}').decode().strip(),
        'officialRuntimeFiles':len(lock),'physicalRuntimeInputs':len(physical),'notInRuntimeInventory':sorted(set(physical)-set(lock)),
        'checks':good,'WindowsExecution':'NOT RUN','status':'PASS' if all(good.values()) else 'FAIL'}
    print(json.dumps(report,indent=2));sys.exit(0 if all(good.values()) else 1)

if __name__=='__main__':main()
