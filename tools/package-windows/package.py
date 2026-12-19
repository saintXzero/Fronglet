"""Offline Windows x64 candidate builder and fresh-extraction verifier. Python 3.10+ (builder only)."""
import argparse, hashlib, json, os, re, shutil, struct, subprocess as sp, sys, tempfile, uuid, zipfile
from pathlib import Path, PurePosixPath
from xml.etree import ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
TEMPLATE='16e0ec3cfd398b938f514de95ff2474b532b5061ada78f92226dba3f7584d55d'
TPZ='92f8681e349ef1f90891b792da95e3b2b0bd1ed610b78018c58feb2d87e15a9d'
PACKS={'microsoft.netcore.app.runtime.win-x64':'1078cb1b159bb7936fd5671ec9ff73f9352f55efb74a49c4672391f7167e9746',
       'microsoft.netcore.app.host.win-x64':'7c8bebcf368eb6bc682f6ae8f0d466ce73a28d044b5ffa56ecb365d7ee038001',
       'microsoft.aspnetcore.app.runtime.win-x64':'d2261b69db0cad54c12343540050ccd979613ad420f691547a363d260f7ff4c3'}
CONFIG={'config/world.json':'9bc4221d978c5195ee49618f0fecdb253d6a3390ad14cad3706a0130e0b501ad',
'config/Models/ground.json':'701503736a9543aa66d6d102c5759348904306f4123d64b9197b8a9d808ad835',
'config/Models/sun.json':'498fbdb7c628fd0592b77cf79700ef23a5c13d9a4aed405c63152beb18a7ad37',
'config/Presets/genesis.json':'769f6af74c010e742b2e5ab99bc6f03bf09b6ecc47831ed495109bbf69335321',
'config/Species/ground.json':'596dae89763592b0fca498b96d3b3429d2a82d02957e0bf5dd911dbb25d6077d',
'config/Species/sun.json':'f4d645d82f316a5818fc15efb3e0826ea0b8352ccb8772336acf32b5f3d4774c'}
NOTICES={'Godot-COPYRIGHT.txt':'cb1980c88089573bcacd7221d777c689bb8bbd778799f24c27fca0fe5f774d6d',
'Godot-LICENSE.txt':'b0435e3b3e4e55238f05f4b306f30524a1b2e20147810d436eaa554fa6855c80',
'Dotnet-LICENSE.txt':'d7a68596ab69b06f51ca278a6545148e4269a9381c26d597c13df5d88e08cf5b',
'Dotnet-THIRD-PARTY-NOTICES.txt':'51fe2cc0347f36b3a22952fc7490e7ced90a557d5ce71344c1692f027285e66d'}
META='PACKAGE.json'
RAW=['project.binary','art-src/prop-kits/matte.v2.json']+['assets/props/presets/'+s+'.v1.json' for s in (
'buildings/house','buildings/restaurant','buildings/shop','bushes/leafy','stones/fieldstone','trees/small-deciduous')]
RES=['Main.tscn','tools/package-windows/ExportSmoke.tscn','assets/gui/fonts/ReedPixel.ttf','assets/crt-boot.gdshader',
    'assets/groundcover/meadow-v1.gdshader','assets/groundcover/landscape-sward-spatial.gdshader',
    'assets/groundcover/landscape-sward-canvas.gdshader','assets/landscape/water/bank_canvas.gdshader',
    'assets/landscape/water/bank_spatial.gdshader','assets/shaders/hd2d/window_receipt.gdshader']
def need(ok,msg):
    if not ok: raise ValueError(msg)
def digest(p):
    h=hashlib.sha256()
    with Path(p).open('rb') as f:
        for chunk in iter(lambda:f.read(1024*1024),b''): h.update(chunk)
    return h.hexdigest()
def jsonfile(path,obj):
    path.write_text(json.dumps(obj,indent=2,ensure_ascii=False,sort_keys=True)+'\n',encoding='utf-8')
def files(root):
    paths=list(root.rglob('*')); need(not any(p.is_symlink() for p in paths),'Symlink in exported files')
    return {p.relative_to(root).as_posix():digest(p) for p in sorted(paths) if p.is_file()}
def run(cmd,**kwargs): return sp.run([str(x) for x in cmd],check=True,**kwargs)
def git(*args):return sp.check_output(['git','-C',str(ROOT),*args])
def safe_rel(name):
    rel=PurePosixPath(name)
    return bool(name and re.fullmatch(r'[^:\\\x00]+',name) and not rel.is_absolute() and not any(x in ('.','..','') for x in name.split('/')))
def source_entry(s):
    if s in ('Main.tscn','project.godot','Fronglet.csproj','export_presets.cfg','art-src/prop-kits/matte.v2.json',
             'tools/next-acceptance/NextNativeEndurance.cs','tools/pixel-gui-acceptance/PixelGuiRoute.cs',
             'tools/package-windows/ExportSmoke.cs','tools/package-windows/ExportSmoke.tscn'): return True
    p=PurePosixPath(s)
    if s.startswith('src/'): return p.suffix in ('.cs','.csproj','.uid')
    if s.startswith('assets/'): return p.suffix in ('.cs','.uid','.json','.ttf','.gdshader','.gdshaderinc','.png')
    return False
def stage(dst,commit='HEAD'):
    """Populate only allowlisted committed blobs; never import personal working files, caches, symlinks, or reviews."""
    entries=git('ls-tree','-rz',commit).split(b'\0')
    for line in entries:
        if not line: continue
        meta,path=line.split(b'\t',1); s=path.decode()
        if not source_entry(s):continue
        mode,kind,oid=meta.split()
        need(safe_rel(s) and kind==b'blob' and mode==b'100644','Unexpected source mode/path: '+s)
        out=dst/s;out.parent.mkdir(parents=True,exist_ok=True);out.write_bytes(git('cat-file','blob',oid.decode()))
def packed_build_metadata(name):
    parts=PurePosixPath(name.casefold()).parts
    leaf=parts[-1]
    return (any(part in ('bin','obj') for part in parts) or
            leaf in ('project.assets.json','nuget.config','project.nuget.cache') or '.nuget.' in leaf or
            leaf.endswith(('.csproj','.sln','.slnx','.deps.json','.runtimeconfig.json')))

def reject_build_paths(pack,location):
    # Paths can hide in opaque compiled resource data, not only PCK member names.
    # Check the actual isolated build root without writing its value to receipts.
    forms={str(location),location.as_posix()}
    names=forms|{json.dumps(form,ensure_ascii=True)[1:-1] for form in forms}
    markers={name.encode(enc) for name in names for enc in ('utf-8','utf-16le')}
    tail=b''
    with pack.open('rb') as f:
        for chunk in iter(lambda:f.read(1024*1024),b''):
            block=tail+chunk
            need(not any(m in block for m in markers),'Exported PCK contains an absolute build path')
            tail=block[-max(map(len,markers)):]
def indexed_pck(path):
    """Validate an unencrypted ordinary Godot 4.7.2 V3/V4 PCK's directory, bounds and remapped payloads."""
    with path.open('rb') as f:
        length=path.stat().st_size
        def read(n):
            data=f.read(n);need(len(data)==n,'Truncated PCK');return data
        def u32(): return struct.unpack('<I',read(4))[0]
        def u64(): return struct.unpack('<Q',read(8))[0]
        need(read(4)==b'GDPC','Bad PCK magic')
        need((u32(),u32(),u32(),u32()) in ((3,4,7,2),(4,4,7,2)),'Wrong PCK/engine version')
        flags=u32();need(flags in (0,2),'Unsupported encrypted/sparse PCK')
        base=u64();di=u64();need(40<=di<=length-4 and base<=di,'Bad PCK directory')
        f.seek(di);count=u32();need(1<=count<=50000,'Bad PCK count'); records={}
        for i in range(count):
            n=u32();need(0<n<=4096,'Bad PCK path')
            name=read(n).rstrip(b'\0').decode().removeprefix('res://')
            off=u64()+base;size=u64();read(16);flags=u32()
            need(safe_rel(name) and name not in records and not flags and off+size<=di,'Invalid PCK entry: '+name)
            need(not packed_build_metadata(name),'Unexpected PCK build artifact: '+name)
            records[name]=(off,size)
        for k in RAW:
            need(k in records and records[k][1]>0,'Missing packed data: '+k)
        for k in RES:
            if k in records and records[k][1]>0:continue
            remap=next((x for x in (k+'.import',k+'.remap') if x in records),None)
            need(remap,'Missing packed resource: '+k)
            off,size=records[remap];need(size<65536,'Oversized remap')
            f.seek(off);links=re.findall(rb'(?m)^path(?:\.[\w.]+)?\s*=\s*"res://([^"]+)"',read(size))
            need(links and all(link.decode() in records and records[link.decode()][1] for link in links),'Dangling resource remap: '+k)
        for key in records:
            need(not key.startswith(('config/','reports/','tests/','work/','artifacts/','.git/')),'Unexpected packed data: '+key)
        return len(records)
APP_DLLS={'Fronglet.dll','Fronglet.Core.dll','Fronglet.Props.dll','Fronglet.PropWorld.dll','GodotSharp.dll'}
APP_META={'Fronglet.deps.json','Fronglet.runtimeconfig.json'}
GODOT_BINDINGS_SHA256='2afe2686aacfefac36da6601b59aeb05e560f06e4970cd5036100acd2ca4249d'
RUNTIME_LOCK=Path(__file__).with_name('runtime-lock.json')
def load_runtime_lock():
    receipt=json.loads(RUNTIME_LOCK.read_text(encoding='utf-8-sig'))
    assets=receipt['assets']
    need(receipt['archiveSha256']==PACKS['microsoft.netcore.app.runtime.win-x64'] and
        receipt['version']=='11.0.1' and receipt['rid']=='win-x64' and len(assets)==195 and
        assets['createdump.exe']=='eab13dac937aa1f39e4516cf73032f20df5b8040159a01ec1518e4d96308236a',
        'Wrong pinned .NET runtime inventory')
    return assets
def inspect_runtime(d,deps,assets):
    # Check independently of PACKAGE.json. An accidentally incomplete publish
    # must not pass even if the package builder hashed precisely what exists.
    target=deps['runtimeTarget']['name']
    need(target=='.NETCoreApp,Version=v11.0/win-x64','Expected win-x64 managed runtime target')
    declared=set()
    for entry in deps['targets'][target].values():
        need(not entry.get('runtimeTargets'),'Unresolved runtime fallback in fixed win-x64 publish')
        for category in ('runtime','native'):
            for rel in entry.get(category,{}):
                need(safe_rel(rel),'Unsafe assembly locator in Fronglet.deps.json')
                filename=PurePosixPath(rel).name
                need(filename in assets or filename in APP_DLLS,'Unknown declared runtime dependency: '+filename)
                declared.add(filename)
    need(APP_DLLS<=declared,'Missing application dependency declaration')
    for n,h in assets.items():
        path=d/n
        need(path.is_file(),'Missing pinned runtime member: '+n)
        need(digest(path)==h,'Changed pinned runtime member: '+n)
    for name in declared:
        need((d/name).is_file() and (d/name).stat().st_size,'Missing declared dependency: '+name)
    need(digest(d/'GodotSharp.dll')==GODOT_BINDINGS_SHA256,'Changed managed GodotSharp binding')
    allowed=set(assets)|APP_DLLS|APP_META
    need(all(p.is_file() and not p.is_symlink() and p.name in allowed for p in d.iterdir()),
         'Unexpected file in managed/native runtime payload')
    return len(declared)
def shape(root):
    for rel,h in CONFIG.items(): need((root/rel).is_file() and digest(root/rel)==h,'Missing or changed public seed: '+rel)
    need(set(files(root/'config'))=={p[7:] for p in CONFIG},'Private/unexpected config sidecar')
    for n,h in NOTICES.items():need((root/'licenses'/n).is_file() and digest(root/'licenses'/n)==h,'Wrong/missing dependency notice: '+n)
    other_notices={'Reed-LICENSE.txt','THIRD_PARTY_NOTICES.md'}
    need(set(files(root/'licenses'))==set(NOTICES)|other_notices,'Missing or unexpected license sidecar')
    exe=root/'Fronglet.exe';need(exe.is_file() and digest(exe)==TEMPLATE,'Wrong/missing Windows x64 executable')
    num=indexed_pck(root/'Fronglet.pck')
    dll=list(root.glob('data_*/Fronglet.dll'));need(len(dll)==1,'Expected one external managed payload')
    d=dll[0].parent
    for name in ('Fronglet.Core.dll','Fronglet.Props.dll','Fronglet.PropWorld.dll','GodotSharp.dll','coreclr.dll',
                 'hostfxr.dll','hostpolicy.dll','System.Private.CoreLib.dll','Fronglet.deps.json','Fronglet.runtimeconfig.json'):
        need((d/name).is_file() and (d/name).stat().st_size,'Missing managed/native dependency: '+name)
    rc=json.loads((d/'Fronglet.runtimeconfig.json').read_text(encoding='utf-8-sig'))['runtimeOptions']
    deps=json.loads((d/'Fronglet.deps.json').read_text(encoding='utf-8-sig'))
    need(rc['tfm']=='net11.0' and not rc.get('framework') and not rc.get('frameworks')
        and any(k.get('name')=='Microsoft.NETCore.App' and k.get('version')=='11.0.1' for k in rc.get('includedFrameworks',[])),
        'Not a verified bundled .NET 11.0.1 runtime')
    locked=load_runtime_lock();declared=inspect_runtime(d,deps,locked)
    allowed_root={'Fronglet.exe','Fronglet.pck',d.name,'config','licenses',META}
    need(all(p.name in allowed_root for p in root.iterdir()),'Unexpected file/dir at package root')
    return {'packedEntryCount':num,'managedAssemblySha256':digest(dll[0]),'managedDir':d.name,'pinnedRuntimeFiles':len(locked),'declaredRuntimeFiles':declared}
def verify(root):
    manifest=json.loads((root/META).read_text(encoding='utf-8'))
    physical=files(root);physical.pop(META)
    need(physical==manifest['files'],'Package payload differs from manifest')
    observed=shape(root)
    need(manifest['format']==1 and manifest['version']=='0.04' and manifest['shape']==observed,'Invalid package identity')
    need(all(re.fullmatch('[0-9a-f]{40}',manifest.get('source',{}).get(k,'')) for k in ('commit','tree')) and
         manifest.get('templateArchiveSha256')==TPZ and manifest.get('offlinePackageSha256')==PACKS and
         manifest.get('sdk')=='11.0.101' and manifest.get('runtime')=='11.0.1 win-x64 (bundled)','Missing source or dependency identity')
    return manifest
def prep_build(args):
    out=args.out.resolve();need(not out.exists(),'--out must not exist')
    godot=args.godot.resolve();libs=godot.parent/'GodotSharp'/'Tools'/'nupkgs'
    need((libs/'Godot.NET.Sdk.4.7.2.nupkg').exists(),'Expected complete 4.7.2 .NET editor installation')
    need(digest(args.templates)==TPZ,'Mono templates TPZ mismatch')
    dotnet=shutil.which('dotnet');need(dotnet and sp.check_output([dotnet,'--version'],text=True).strip()=='11.0.101','Select .NET SDK 11.0.101')
    ver=sp.check_output([str(godot),'--version'],text=True).strip()
    need(ver.startswith('4.7.2.stable.mono.'),'Wrong Godot .NET build')
    commit=git('rev-parse','--verify','HEAD').decode().strip()
    ident={'commit':commit,'tree':git('rev-parse',commit+'^{tree}').decode().strip()}
    def committed(path):return git('show',commit+':'+path)
    for script in ('package.py','runtime-lock.json'):
        local=Path(__file__).with_name(script)
        # Compare universal-newline text to allow code/tools from CRLF checkout.
        need(local.read_text(encoding='utf-8-sig').splitlines()==
             committed('tools/package-windows/'+script).decode('utf-8-sig').splitlines(),
             'Package builder or runtime inventory does not match the selected source: '+script)
    out.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='fronglet-export-',dir=out.parent) as tmp:
        tmp=Path(tmp);src=tmp/'source';src.mkdir();stage(src,commit)
        (src/'Fronglet.sln').write_bytes(committed('tools/package-windows/Export.sln'))
        version=re.search(r'(?m)^config/version="([^"]+)"$',(src/'project.godot').read_text(encoding='utf-8-sig')).group(1)
        diagnostic=getattr(args,'probe',False)
        need(diagnostic or version=='0.04','Commit final v0.04 metadata before export')
        payload=tmp/'payload';payload.mkdir()
        template=tmp/'windows_release_x86_64.exe'
        with zipfile.ZipFile(args.templates) as z:
            need(z.read('templates/version.txt').strip()==b'4.7.2.stable.mono','Wrong Mono template metadata')
            with z.open('templates/windows_release_x86_64.exe') as i,template.open('wb') as o:shutil.copyfileobj(i,o)
        need(digest(template)==TEMPLATE,'Wrong release template')
        preset=src/'export_presets.cfg';preset.write_text(preset.read_text().replace('custom_template/release=""','custom_template/release='+json.dumps(template.as_posix(),ensure_ascii=False)),encoding='utf-8')
        feed=tmp/'feed';feed.mkdir()
        for k,h in PACKS.items():
            n=k+'.11.0.1.nupkg';p=args.feed/n;need(digest(p)==h,'Wrong/missing offline NuGet: '+n)
            shutil.copyfile(p,feed/n)
        # Re-derive trusted inventory from the already verified Microsoft pack.
        with zipfile.ZipFile(feed/'microsoft.netcore.app.runtime.win-x64.11.0.1.nupkg') as runtime:
            members=[f.attrib['Path'] for f in ET.fromstring(runtime.read('data/RuntimeList.xml'))]
            need(all(safe_rel(n) for n in members),'Malformed verified runtime inventory')
            need({PurePosixPath(n).name:hashlib.sha256(runtime.read(n)).hexdigest() for n in members}==load_runtime_lock(),
                 'Committed runtime inventory does not match the pinned official package')
        config=ET.Element('configuration');ps=ET.SubElement(config,'packageSources');ET.SubElement(ps,'clear')
        for k,p in [('Godot',libs),('Win64 runtime',feed)]:ET.SubElement(ps,'add',key=k,value=str(p))
        ET.ElementTree(config).write(src/'NuGet.Config',encoding='utf-8',xml_declaration=True)
        env=dict(os.environ,DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',MSBUILDDISABLENODEREUSE='1',
                 DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', NuGetAudit='false', UseSharedCompilation='false',
                 DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER='1',BuildInParallel='false',
                 NUGET_PACKAGES=str(tmp/'nuget'),DOTNET_CLI_HOME=str(tmp/'cli'),DOTNET_PROCESSOR_COUNT='2')
        # Force the plugin's own dotnet publish to use only these pinned local feeds.
        env['RestoreConfigFile']=str(src/'NuGet.Config')
        for cmd in ([dotnet,'build','Fronglet.csproj','-m:1','-nr:false','-p:BuildInParallel=false'],
                    [godot,'--headless','--path',src,'--editor','--import'],
                    [godot,'--headless','--path',src,'--export-release','Windows x64 .NET',payload/'Fronglet.exe']):
            run(cmd,cwd=src,env=env,timeout=420)
        for n in CONFIG:
            dest=payload/n;dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(committed(n))
        lic=payload/'licenses';lic.mkdir()
        for n in NOTICES:(lic/n).write_bytes(committed('tools/package-windows/licenses/'+n))
        (lic/'Reed-LICENSE.txt').write_bytes(committed('assets/gui/fonts/LICENSE.txt'))
        (lic/'THIRD_PARTY_NOTICES.md').write_bytes(committed('THIRD_PARTY_NOTICES.md'))
        reject_build_paths(payload/'Fronglet.pck',tmp)
        shape_info=shape(payload)
        manifest={'format':1,'version':version,'source':ident,'godot':ver,'editorSha256':digest(godot),'sdk':'11.0.101',
                  'runtime':'11.0.1 win-x64 (bundled)','templateArchiveSha256':TPZ,'offlinePackageSha256':PACKS,
                  'notBundled':['Windows system winsqlite3.dll','llama.cpp and its libraries','models','Bionic'],
                  'windowsAcceptance':'NOT RUN by build; separate smoke/hardware gates','shape':shape_info,'files':files(payload)}
        if diagnostic:
            out.mkdir();jsonfile(out/'export-probe.json',dict(manifest,diagnosticOnly=True));print('FRONGLET_EXPORT_PROBE_OK');return
        jsonfile(payload/META,manifest);verify(payload);payload.rename(out)
    print('FRONGLET_EXPORT_LAYOUT_OK',json.dumps(ident))
def stable_zip(root,out):
    need(not out.exists(),'ZIP destination must not exist');verify(root)
    with zipfile.ZipFile(out,'x',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        for n in sorted(files(root)):
            i=zipfile.ZipInfo(n,(2000,1,1,0,0,0));i.create_system=3;i.external_attr=0o100644<<16;i.compress_type=zipfile.ZIP_DEFLATED
            with z.open(i,'w',force_zip64=True) as d,(root/n).open('rb') as s:shutil.copyfileobj(s,d)
    print('FRONGLET_EXPORT_ZIP_OK',digest(out))
def check_frames(folder,tag):
    # Reuse the game's maintained auditor: checks all stage IDs in order, distinct
    # actual PNG hashes, IHDRs, native mock flags, CRT and Events cues.
    import importlib.util
    audit_path=ROOT/'tools/pixel-gui-acceptance/audit.py'
    spec=importlib.util.spec_from_file_location('fronglet_pixel_audit',audit_path)
    audit=importlib.util.module_from_spec(spec);spec.loader.exec_module(audit)
    proof=audit.inspect(folder)
    expected=tuple(map(int,tag.split('x')))
    need(proof['client']==expected and proof['pixels']==(expected[0],expected[0]*10//16)
         and proof['renderer']=='Godot viewport','Unexpected export client/viewport size')
    return proof
SMOKE_SCENE='res://tools/package-windows/ExportSmoke.tscn'
SMOKE_RESOURCE_OK='FRONGLET_EXPORT_RESOURCES_OK version=0.04 font=Reed icons=77 shaders=true sqlite=true pcm=true'
SMOKE_ROUTES=(
    ('resources',('--headless',),SMOKE_RESOURCE_OK),
    ('hub-offline',('--headless','--','--hub-smoke'),'FRONGLET_HUB_OK world_loaded=False'),
    ('960x640',('--resolution','960x640','--','--pixel-gui-route'),'FRONGLET_PIXEL_GUI_ROUTE_OK frames=14 full_history=true rollback=true mock=true'),
    ('1440x900',('--resolution','1440x900','--','--pixel-gui-route'),'FRONGLET_PIXEL_GUI_ROUTE_OK frames=14 full_history=true rollback=true mock=true'),
)
SMOKE_LOG_LIMIT=256*1024
WINDOWS_REPARSE_POINT=0x400

def ordinary_path(path):
    if not path.exists():return False
    info=path.lstat()
    return not path.is_symlink() and not(getattr(info,'st_file_attributes',0)&WINDOWS_REPARSE_POINT)

def smoke_override_bytes(slug,resources=False):
    need(re.fullmatch('Fronglet-v004-smoke-[0-9a-f]{32}',slug),'Invalid isolated smoke user directory')
    lines=['[application]','config/use_custom_user_dir=true','config/custom_user_dir_name="'+slug+'"']
    if resources:lines.append('run/main_scene="'+SMOKE_SCENE+'"')
    return ('\n'.join(lines)+'\n').encode('utf-8')

def check_smoke_override(path,expected):
    need(ordinary_path(path) and path.is_file() and path.read_bytes()==expected,
         'Isolated smoke settings missing or changed; no further game route started')

def set_smoke_override(path,desired,previous=None):
    if previous is None:
        need(not path.exists() and not path.is_symlink(),'Unexpected override in verified staging copy')
    else:
        check_smoke_override(path,previous)
    pending=path.with_suffix('.staging')
    with pending.open('xb') as f:f.write(desired)
    pending.replace(path)
    check_smoke_override(path,desired)

def read_smoke_log(path):
    if not ordinary_path(path) or not path.is_file():return ''
    with path.open('rb') as f:
        start=f.read(SMOKE_LOG_LIMIT+1)
        if len(start)>SMOKE_LOG_LIMIT:
            f.seek(-SMOKE_LOG_LIMIT//2,os.SEEK_END)
            start=start[:SMOKE_LOG_LIMIT//2]+b'\n[... smoke log truncated ...]\n'+f.read()
    return re.sub(r'\x1b\[[0-?]*[ -/]*[@-~]','',start.decode('utf-8','replace'))

SMOKE_SECRET=re.compile(r'(?i)\b(?:authorization|bearer|password|passwd|secret|credentials?|api[_ -]?key|access[_ -]?token)\b|\b(?:hf_|sk-)[a-zA-Z0-9_-]{8,}')
# Keep the diagnostic prefix, but never retain the tail of an unknown absolute
# filesystem path (including redirected Windows, UNC, and build-machine paths).
SMOKE_ABS_PATH=re.compile(r'(?i)(?:\b[A-Z]:[\\/]|\\{2,}|(?<![\w:/])/(?![\s/])[^\s]+)')

def shareable_smoke_log(text,private_terms):
    terms=set()
    for term in private_terms:
        if not term:continue
        views={str(term),str(term).replace('\\','/')}
        terms.update(views)
        terms.update(json.dumps(v,ensure_ascii=True)[1:-1] for v in views)
    for term in sorted(terms,key=len,reverse=True):
        text=re.sub(re.escape(term),'[smoke-local]',text,flags=re.IGNORECASE)
    lines=[]
    for line in text.splitlines():
        # Marker/status fields are explicitly path-free; receipt capture names
        # and observed render counters do not need arbitrary runtime text.
        if SMOKE_SECRET.search(line):
            lines.append('[redacted sensitive diagnostic]')
            continue
        m=SMOKE_ABS_PATH.search(line)
        if m:line=line[:m.start()]+'[redacted local path]'
        lines.append(line)
    return ''.join(line+'\n' for line in lines)

def smoke_capture_dirs(app):
    # This route writes only work/p6-interface-<uuid>/pixel-gui. Never recurse
    # through a redirected link, another app profile, or save database directories.
    work=app/'work'
    if not ordinary_path(work) or not work.is_dir():return set()
    fresh=set()
    for entry in work.iterdir():
        if not re.fullmatch(r'p6-interface-[0-9a-f]{32}',entry.name) or not ordinary_path(entry) or not entry.is_dir():
            continue
        folder=entry/'pixel-gui'
        if ordinary_path(folder) and folder.is_dir():fresh.add(folder)
    return fresh

def preserve_smoke_captures(out,tag,folders,private_terms):
    evidence=[]
    for i,folder in enumerate(sorted(folders)[:4],1):
        dest=out/tag if len(folders)==1 else out/tag/f'capture-{i}'
        for p in sorted(folder.iterdir())[:64]:
            if not ordinary_path(p) or not p.is_file():continue
            if re.fullmatch(r'[a-z0-9-]{1,60}\.png',p.name) and 24<=p.stat().st_size<=32*1024*1024:
                with p.open('rb') as f:header=f.read(24)
                if header[:8]!=b'\x89PNG\r\n\x1a\n' or header[12:16]!=b'IHDR':continue
                dest.mkdir(parents=True,exist_ok=True)
                shutil.copyfile(p,dest/p.name)
            elif p.name=='receipt.json':
                raw=read_smoke_log(p)
                try:
                    value=json.loads(raw)
                    # Preserve the standard receipt's shape for the existing
                    # auditors; redact a failed or changed receipt's arbitrary data.
                    def clean(x):
                        if isinstance(x,str):return shareable_smoke_log(x,private_terms).rstrip('\n')
                        if isinstance(x,list):return [clean(v) for v in x]
                        if isinstance(x,dict):return {clean(k):clean(v) for k,v in x.items()}
                        return x
                    dest.mkdir(parents=True,exist_ok=True)
                    jsonfile(dest/p.name,clean(value))
                except (ValueError,TypeError,RecursionError):
                    dest.mkdir(parents=True,exist_ok=True)
                    (dest/'receipt-invalid.txt').write_text(shareable_smoke_log(raw,private_terms),encoding='utf-8')
            else:continue
        if dest.is_dir():
            evidence.extend(p.relative_to(out).as_posix() for p in sorted(dest.iterdir()) if p.is_file())
    return evidence

def smoke_route(app,out,tag,args,marker,slug,settings,env,private_terms,step):
    diagnostic=tag=='resources'
    previous=smoke_capture_dirs(app)
    engine_log=app.parent/(tag+'.log')
    process_log=app.parent/(tag+'.process.log')
    step.update(route=tag,result='FAIL',exitCode=None,marker=False,
                scene='exported resource diagnostic' if diagnostic else 'packaged Main',logs=[],captures=[])
    try:
        # Refuse stale/tampered settings before any invocation. In resources
        # the compiled scene must then independently check the actual user://.
        check_smoke_override(app/'override.cfg',settings)
        argv=[app/'Fronglet.exe','--log-file',engine_log,*args]
        if diagnostic:argv+=['--','--package-user='+slug]
        with process_log.open('wb') as stdout:
            result=run(argv,cwd=app,env=env,stdout=stdout,stderr=sp.STDOUT,timeout=240)
        step['exitCode']=result.returncode
        lines=read_smoke_log(engine_log).splitlines()
        step['marker']=marker in lines
        if not step['marker']:
            step['failure']='missing-success-marker'
        elif tag[0].isdigit():
            fresh=smoke_capture_dirs(app)-previous
            try:
                need(len(fresh)==1,'Expected a new route receipt in this extraction')
                step['frameCheck']=check_frames(next(iter(fresh)),tag)
            except (OSError,ValueError,KeyError,TypeError):
                step['failure']='missing-or-invalid-native-frames'
        if 'failure' not in step:step['result']='PASS'
    except sp.CalledProcessError as e:
        step.update(exitCode=e.returncode,failure='nonzero-exit')
    except sp.TimeoutExpired:
        step['failure']='timeout'
    except KeyboardInterrupt:
        step['failure']='cancelled'
        raise
    except ValueError:
        step['failure']='unverified-override'
    except OSError:
        step['failure']='launch-or-log-io'
    finally:
        for path in (engine_log,process_log):
            if ordinary_path(path) and path.is_file():
                (out/path.name).write_text(shareable_smoke_log(read_smoke_log(path),private_terms),encoding='utf-8')
                step['logs'].append(path.name)
        if tag[0].isdigit():
            step['captures']=preserve_smoke_captures(out,tag,smoke_capture_dirs(app)-previous,private_terms)
    if step['result']!='PASS':raise ValueError('Export smoke '+tag+' failed ('+step['failure']+'); see smoke.json and saved logs')

def _smoke_routes(root,out,manifest):
    # Platform check stays in the public smoke entry point. This body is also
    # tested with an explicit release-template double; never a Windows pass.
    out=out.resolve()
    need(not out.is_relative_to(root.resolve()),'Smoke evidence output must be outside the original package')
    out.mkdir(parents=True,exist_ok=False)
    receipt={'source':manifest['source'],'packageManifestSha256':digest(root/META),
             'steps':[],'status':'IN PROGRESS','userDataVerifiedBeforeMain':False,
             'normalMainRestored':False,'realModels':'NOT RUN','hardwareAudio':'NOT RUN'}
    phase='prepare-copy'
    try:
        with tempfile.TemporaryDirectory(prefix='Fronglet Açúcar 測試 ') as tmp:
            tmp=Path(tmp);app=tmp/'Extracted game';shutil.copytree(root,app)
            need(verify(app)==manifest,'Staged package identity differs from verified input')
            # Native Known Folders on Windows may ignore APPDATA overrides.
            # Only the staged export is changed. The actual compiled resource
            # probe verifies the unique user:// basename before Main may run.
            slug='Fronglet-v004-smoke-'+uuid.uuid4().hex
            resource_settings=smoke_override_bytes(slug,resources=True)
            normal_settings=smoke_override_bytes(slug)
            override=app/'override.cfg'
            set_smoke_override(override,resource_settings)
            env={k:v for k,v in os.environ.items() if not k.upper().startswith(
                ('FRONGLET_','LLAMA_','DOTNET_','CORECLR_','COMPLUS_','COREHOST_','COR_'))}
            env.update(DOTNET_MULTILEVEL_LOOKUP='0',DOTNET_ROOT=str(tmp/'no-installed-dotnet'),
                       DOTNET_ROOT_X64=str(tmp/'no-installed-dotnet'))
            private_terms=(tmp,root,out,ROOT,slug,*[os.environ.get(k) for k in ('USERPROFILE','HOME','APPDATA','LOCALAPPDATA')])
            for tag,args,marker in SMOKE_ROUTES:
                phase=tag
                if tag!='resources':
                    need(receipt['userDataVerifiedBeforeMain'] and receipt['normalMainRestored'],
                         'Refusing to start Main before verifying the isolated user directory')
                step={};receipt['steps'].append(step)
                smoke_route(app,out,tag,args,marker,slug,resource_settings if tag=='resources' else normal_settings,
                            env,private_terms,step)
                if tag=='resources':
                    receipt['userDataVerifiedBeforeMain']=True
                    phase='restore-Main'
                    # Remove only the test scene selection. Keep the same
                    # engine-verified custom user directory for every Main run.
                    set_smoke_override(override,normal_settings,previous=resource_settings)
                    receipt['normalMainRestored']=True
                jsonfile(out/'smoke.json',receipt)
        receipt['status']='PASS'
    except (Exception,KeyboardInterrupt) as ex:
        receipt.update(status='FAIL',failedPhase=phase,errorType=type(ex).__name__)
        raise
    finally:
        jsonfile(out/'smoke.json',receipt)

def smoke(root,out):
    need(sys.platform=='win32' and struct.calcsize('P')==8,'Windows x64 host required; do not call Wine/editor a Windows pass')
    _smoke_routes(root,out,verify(root))
    print('FRONGLET_EXPORT_WINDOWS_SMOKE_OK')

def main():
    parser=argparse.ArgumentParser(description=__doc__);cmd=parser.add_subparsers(dest='action',required=True)
    b=cmd.add_parser('build');b.add_argument('--godot',required=True,type=Path);b.add_argument('--templates',required=True,type=Path)
    b.add_argument('--probe',action='store_true',help='Cross-export the current version to temporary files, discard binaries, write evidence only');b.add_argument('--feed',required=True,type=Path);b.add_argument('--out',required=True,type=Path)
    for op in ('verify','smoke','zip'):
        p=cmd.add_parser(op);p.add_argument('--package',required=True,type=Path)
        if op!='verify':p.add_argument('--out',required=True,type=Path)
        p.add_argument('--expect-commit');p.add_argument('--expect-tree')
    a=parser.parse_args()
    if a.action!='build' and (a.expect_commit or a.expect_tree):
        src=verify(a.package.resolve())['source']
        for k,t in [('commit',a.expect_commit),('tree',a.expect_tree)]:
            if t:need(src[k]==t,'Package source '+k+' differs from requested Git identity')
    if a.action=='build':prep_build(a)
    elif a.action=='smoke':smoke(a.package.resolve(),a.out)
    elif a.action=='zip':stable_zip(a.package.resolve(),a.out)
    else: print('FRONGLET_EXPORT_VERIFY_OK',json.dumps(verify(a.package.resolve())['source']))
if __name__=='__main__':
    try:main()
    except KeyboardInterrupt:
        print('Fronglet packaging interrupted; check any smoke.json evidence in the requested output directory.',file=sys.stderr)
        sys.exit(130)
    except (OSError,ValueError,KeyError,sp.SubprocessError,zipfile.BadZipFile) as ex:sys.exit('Fronglet packaging failed: '+str(ex))
