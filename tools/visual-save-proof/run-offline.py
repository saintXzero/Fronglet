from pathlib import Path
import tempfile, subprocess, os, json
import argparse
from tempfile import TemporaryDirectory
parser=argparse.ArgumentParser(description="Offline, pinned SDK Roslyn check when full MSBuild restore is unavailable. Use dotnet run on normal Windows installations.")
parser.add_argument("--dotnet-root",required=True,type=Path)
parser.add_argument("--sqlite-dir",type=Path,help="Existing directory with Linux system SQLite compatibility alias; no download or installation.")
parser.add_argument("--require-wiring",action="store_true")
args=parser.parse_args()
root=Path(__file__).resolve().parents[2];sdk=args.dotnet_root.resolve()
d=sdk/("dotnet.exe" if os.name=="nt" else "dotnet")
c=sdk/"sdk/11.0.101/Roslyn/bincore/csc.dll"
refs=sorted((sdk/"packs/Microsoft.NETCore.App.Ref/11.0.1/ref/net11.0").glob("*.dll"))
if not c.is_file() or not refs:parser.error("This offline recipe requires SDK 11.0.101 and its net11.0 reference pack.")
scratch=TemporaryDirectory(prefix="fronglet-visual-proof-build-")
tmp=Path(scratch.name)
globalus=tmp/"Implicit.cs";globalus.write_text("".join(f"global using {x};\n" for x in ["System","System.Collections.Generic","System.IO","System.Linq","System.Net.Http","System.Threading","System.Threading.Tasks"]))
env={"HOME":str(tmp),"PATH":str(sdk)+os.pathsep+os.defpath,"DOTNET_ROOT":str(sdk),"DOTNET_CLI_TELEMETRY_OPTOUT":"1","LANG":"C.UTF-8"}
if os.name=="nt":
 for key in ["SystemRoot","TEMP","TMP"]:
  if key in os.environ:env[key]=os.environ[key]
if args.sqlite_dir:env["LD_LIBRARY_PATH"]=str(args.sqlite_dir.resolve())
def paths(s):return sorted(p for p in (root/s).rglob('*.cs') if not any(k in ('bin','obj') for k in p.parts))
def build(name, files, deps=[], exe=False):
 cmd=[str(d),str(c),'-nologo','-parallel-','-noconfig','-nostdlib+','-target:'+('exe' if exe else 'library'),'-nullable:enable','-langversion:preview','-out:'+str(tmp/(name+'.dll')),'-optimize+']+['-r:'+str(p) for p in refs]+['-r:'+str(tmp/(p+'.dll')) for p in deps]+[str(globalus)]+list(map(str,files))
 subprocess.run(cmd,check=True,env=env,cwd=root)
 print('PASS build',name,flush=True)
build('Fronglet.Core',paths('src/Simulation')+paths('src/Inference')+paths('src/Persistence')+list((root/'src/Audio').glob('*Synth.cs')))
build('Fronglet.Props',paths('src/Props'))
build('Fronglet.PropWorld',paths('src/PropWorld'),['Fronglet.Core','Fronglet.Props'])
build('VisualSaveProof',paths('tools/visual-save-proof'),['Fronglet.Core','Fronglet.Props','Fronglet.PropWorld'],exe=True)
(tmp/'VisualSaveProof.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net11.0','framework':{'name':'Microsoft.NETCore.App','version':'11.0.1'}}}))
print('PASS compile_sdk=11.0.101 runtime_target=11.0.1 sqlite_compatibility_dir='+str(bool(args.sqlite_dir))+'; no model/GPU',flush=True)
subprocess.run([str(d),str(tmp/'VisualSaveProof.dll'),*( ['--require-wiring'] if args.require_wiring else [] )],env=env,cwd=root,check=True)
scratch.cleanup()
