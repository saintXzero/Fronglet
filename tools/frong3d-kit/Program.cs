using System.Numerics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Fronglet.Actors3D;

CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
if(args is ["self-test"]) {AssetChecks.Run();return;}
if(args is ["export",var species,var variant,var mode,var target]){
    var s=FrongSculpt.Make(species,int.Parse(variant));var state=new RigState(s);
    state.Update(new(Enum.Parse<FrongPoseMode>(mode,true),.8f,.25f));
    Directory.CreateDirectory(target);
    using var obj=new StreamWriter(new FileStream(Path.Combine(target,"mesh.obj"),FileMode.CreateNew));
    using var mtl=new StreamWriter(new FileStream(Path.Combine(target,"pigments.mtl"),FileMode.CreateNew));
    obj.WriteLine($"# Original {RigIdentity.Revision} {species}/{variant} {mode}; metres, Y up, face +Z");
    obj.WriteLine("mtllib pigments.mtl");
    for(int j=0;j<s.Rgb.Length;j++){uint n=s.Rgb[j];mtl.WriteLine($"newmtl {(Dye)j}\nKd {(n>>16&255)/255f:R} {(n>>8&255)/255f:R} {(n&255)/255f:R}\nd 1\nillum 1\n");}
    int index=0,triangles=0;
    for(int i=0;i<s.Parts.Length;i++)if(state.Visible[i]){
        obj.WriteLine($"o {s.Parts[i].Joint}");
        foreach(var f in s.Parts[i].Faces){
            foreach(var p in new[]{f.A,f.B,f.C}){var v=Vector3.Transform(p,state.Matrices[i]);obj.WriteLine($"v {v.X:R} {v.Y:R} {v.Z:R}");}
            obj.WriteLine($"usemtl {f.Dye}\nf {index+1} {index+2} {index+3}");index+=3;triangles++;
        }
    }
    Console.WriteLine($"MOSSBUD_OBJ_EXPORTED triangles={triangles}");return;
}
Console.Error.WriteLine("self-test | export <ground|sun> <0..3> <pose> <new directory>");Environment.ExitCode=2;
