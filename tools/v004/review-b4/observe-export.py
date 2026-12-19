"""Cross-export with the standard packer and report independent content observations before validation.
A failed candidate stays failed. This reader cannot publish an unsigned/untested package.
"""
import argparse, importlib.util, json, struct
from pathlib import Path
from probe import digest, git, make_module, portable_closure, read_pck

def run(args):
    module=make_module()
    observer=module.shape
    def see(root):
        try:return observer(root)
        finally:
            dlls=list(root.glob('data_*/Fronglet.dll')); manifest=None;mcount=None; missing=[]
            if len(dlls)==1:
                d=dlls[0].parent
                missing,mcount=portable_closure(d)
            pck=root/'Fronglet.pck'
            records=read_pck(pck) if pck.is_file() else {}
            pe=(root/'Fronglet.exe').read_bytes() if (root/'Fronglet.exe').exists() else b''
            if len(pe)>64 and pe[:2]==b'MZ':
                pos=struct.unpack_from('<I',pe,0x3c)[0]
                machine=struct.unpack_from('<H',pe,pos+4)[0]
            else: machine=None
            summary=dict(source=git('rev-parse','HEAD').decode().strip(),tree=git('rev-parse','HEAD^{tree}').decode().strip(),
              scope='temporary Linux cross-export; no Windows execution',projectSettingsBytes=len(records.get('project.binary',b'')),
              packedEntries=len(records),peMachine=machine,managedAssemblySha256=digest(dlls[0].read_bytes()) if len(dlls)==1 else None,
              uniqueDeclaredFlatRuntimeFiles=mcount,missingDeclaredRuntimeFiles=missing,
              otherPublishedExecutables={f.name:digest(f.read_bytes()) for f in (dlls[0].parent.glob('*.exe') if dlls else [])},
              stockShape='checked by original validator; observe its separate exit status')
            print('B4_REAL_CROSS_EXPORT_OBSERVED '+json.dumps(summary,sort_keys=True),flush=True)
    module.shape=see
    args.probe=True
    module.prep_build(args)
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    for key in ('godot','templates','feed','out'): p.add_argument('--'+key,type=Path,required=True)
    run(p.parse_args())
