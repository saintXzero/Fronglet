using Godot;
using Fronglet.Simulation;
using N2=System.Numerics.Vector2;
using N3=System.Numerics.Vector3;

namespace Fronglet.World;

public partial class FrongletApp
{
    // Bounded mechanic portion of the actual mixed-world fixture. Feed production frames to a second
    // short-lived presenter; prove candidate-only transitions without mutating game truth or held state.
    private void ProveRigBindings(PixelWorld view,SimulationWorld world,Action<bool,string> check)
    {
        Node3D sandbox=new();AddChild(sandbox);
        bool originalReduced=view.ReducedMotion;
        try{
            using var rigs=new Hd2dWorldActor3D(view,sandbox);
            HashSet<Guid> keep=[];
            foreach(int n in new[]{1,2,6,40}){
                for(int i=keep.Count;i<n;i++){
                    if(!view.TryActorFrame(world.Creatures[i],out var actor))throw new InvalidOperationException("Production actor frame missing.");
                    rigs.Show(actor,N3.One);keep.Add(actor.Id);
                }
                rigs.RetireMissing(keep);
                check(rigs.Count==n&&rigs.MeshActors==n&&rigs.FallbackActors==0,"real presenter admits "+n+" without a surrogate");
            }
            if(!view.TryActorFrame(world.Creatures[1],out var initial))throw new InvalidOperationException();
            var f=initial with{Ground=new(800,500),LiftPixels=0,Held=false,Expression="",Action="wait",Facing=new(0,1),
                WalkDistance=0,Moving=false,Speaking=false,Listening=false,Processing=false,BedAnchored=false,
                Selected=false,Bleeding=false,Tool="",Bag=false};
            Hd2dActorRigState Get(){if(!rigs.TryState(f.Id,out var s))throw new InvalidOperationException("Candidate did not create an actual rig.");return s;}
            keep.Clear();keep.Add(f.Id);rigs.RetireMissing(keep);rigs.Show(f,N3.One);
            check(rigs.PartCount==Get().PartCount&&rigs.OutlineCount==0,"retirement drops every stale actor and selection shell");
            var idle=Get();
            // The very same hand/foot source becomes a talk/listen pose; no synthetic dialogue.
            rigs.Show(f with{Speaking=true},N3.One);var talk=Get();
            rigs.Show(f with{Listening=true},N3.One);var listen=Get();
            rigs.Show(f with{Processing=true},N3.One);var pending=Get();
            check(talk.Mode=="Talk"&&listen.Mode=="Listen"&&pending.Processing&&talk.LeftHand.DistanceTo(listen.LeftHand)>.001f,
                "speaker and actual listener/pending signals have distinct rigid arm positions");
            rigs.Show(f with{Expression="talk",Listening=true,Speaking=false},N3.One);
            check(Get().Mode=="Listen","expired talk art does not overrule actual current speaker ownership");
            rigs.Show(f with{Action="meditate"},N3.One);check(Get().Mode=="Sit","meditation binds sitting, not a standing billboard");
            rigs.Show(f with{Action="sleep",BedAnchored=true,LiftPixels=10},N3.One);
            var sleeper=Get();
            check(sleeper.Mode=="Sleep"&&sleeper.BedAnchored&&Math.Abs(sleeper.Yaw-Mathf.Pi/2)<.0001f &&
                Math.Abs(sleeper.Root.Y-Hd2dWorldCamera.Physical(f.Ground,10).Y)<.0001f && sleeper.Head.X<sleeper.Root.X,
                "assigned sleep lies lengthwise on unchanged mattress plane, head toward minus X");
            rigs.Show(f with{Action="sleep",BedAnchored=false},N3.One);check(!Get().BedAnchored&&Get().Yaw==0,
                "unassigned sleep never borrows a bed orientation");
            rigs.Show(f with{Moving=true,WalkDistance=3.5f},N3.One);var stride=Get();
            rigs.Show(f with{Moving=true,WalkDistance=7},N3.One);var stride2=Get();
            check(stride.Mode=="Walk"&&Math.Abs(stride.Phase-Mathf.Pi/2)<.0001f&&Math.Abs(stride2.Phase-Mathf.Pi)<.0001f &&
                stride.Hand.DistanceTo(stride2.Hand)>.0005f,"gait phase and arm displacement follow actual travelled distance");
            view.ReducedMotion=false;rigs.Show(f,N3.One);
            view._Process(.03);rigs.Show(f with{Facing=new(1,0)},N3.One);float yaw=Get().Yaw;
            check(yaw>0&&yaw<Mathf.Pi/2,"small ordinary turn crosses an intermediate yaw, not an eight-sprite swap");
            view._Process(.03);rigs.Show(f with{Facing=new(0,-1),Moving=true,WalkDistance=14},N3.One);
            check(MathF.Cos(Mathf.AngleDifference(Get().Yaw,Mathf.Pi))>.49f,"moving reversal keeps the body in its heading's forward hemisphere");
            view._Process(.03);rigs.Show(f with{Ground=f.Ground+new N2(1,0),Facing=new(-1,0),Moving=true,WalkDistance=15},N3.One);
            check(MathF.Sin(Get().Yaw)>.49f,"interpolated movement cannot walk backward behind a stale opposite heading");
            // Geometric picking: an isolated body must have some covered pixels, real holes in its
            // bounding rectangle, and multiple front depths; a billboard at a fixed plane cannot pass.
            view.ReducedMotion=true;rigs.Show(f,N3.One);
            var at=PixelWorld.ToScreen(new(f.Ground.X,f.Ground.Y));
            float low=float.PositiveInfinity,high=float.NegativeInfinity;int hits=0,misses=0;
            for(int y=-28;y<=1;y++)for(int x=-15;x<=15;x++){
                var q=at+new Vector2(x+.5f,y+.5f);
                if(!rigs.TryHit(q,out var got,out var hit)){misses++;continue;}
                if(got!=f.Id)throw new InvalidOperationException("Pick returned retired identity.");
                hits++;float depth=hit.Dot(Hd2dWorldCamera.Back);low=Math.Min(low,depth);high=Math.Max(high,depth);
                var projected=PixelWorld.ToScreen(new(hit.X*100,hit.Z*100))-new Vector2(0,hit.Y*(float)Fronglet.Props.Catalogue.Registry.H*100);
                if(projected.DistanceTo(q)>.006f)throw new InvalidOperationException("Rendered/picked projection disagrees.");
            }
            check(hits>=8&&misses>=8&&high-low>.01f,"ray hits have noncoplanar depths and true empty background at ordinary scale");
            rigs.Show(f with{Selected=true,Dead=true,Stabbed=true},N3.One);
            check(Get().Mode=="Stabbed"&&Get().Selected&&rigs.OutlineCount==Get().PartCount,"selected corpse retains an opaque depth-tested selection silhouette");
            int meshCount=rigs.MeshCount;rigs.RetireMissing(new HashSet<Guid>());check(rigs.Count==0&&rigs.PartCount==0&&rigs.MeshCount==meshCount,
                "empty population frees all live actors and retains only bounded shared kit");
        }
        finally{view.ReducedMotion=originalReduced;sandbox.Free();}
    }
}
