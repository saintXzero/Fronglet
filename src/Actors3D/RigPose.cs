using System.Numerics;
using M=System.Numerics.Matrix4x4;
using V=System.Numerics.Vector3;

namespace Fronglet.Actors3D;

public enum FrongPoseMode { Idle, Walk, Talk, Listen, Sit, Held, Sleep, Dead, Crushed, Stabbed }
/// <summary>Phase is the accumulated world travel phase in radians, never frame count. Time is cosmetic seconds.</summary>
public readonly record struct FrongRigPose(FrongPoseMode Mode,float Phase,float Time,bool ReducedMotion=false,bool Blink=false,bool Hurt=false);
internal sealed class RigState(FrongSculpt sculpt)
{
    internal readonly M[] Matrices=new M[11];
    internal readonly bool[] Visible=new bool[11];
    private bool ready;
    private FrongRigPose previous;
    private readonly Dictionary<FrongPoseMode,(M transform,float support)> resting=[];
    internal static bool Recumbent(FrongPoseMode m)=>m is FrongPoseMode.Sleep or FrongPoseMode.Dead or FrongPoseMode.Crushed or FrongPoseMode.Stabbed;
    internal bool Update(FrongRigPose input)
    {
        if(!float.IsFinite(input.Time)||!float.IsFinite(input.Phase)||(uint)input.Mode>(int)FrongPoseMode.Stabbed)throw new ArgumentOutOfRangeException(nameof(input));
        if(Recumbent(input.Mode))input=new(input.Mode,0,0,true,true);
        else if(input.ReducedMotion)input=input with{Time=0};
        if(input.Mode!=FrongPoseMode.Walk)input=input with{Phase=0};
        if(ready&&previous==input)return false;
        ready=true;previous=input;
        float t=input.Time, m=input.ReducedMotion?0:1, step=MathF.Sin(input.Phase);
        Span<V> a=stackalloc V[11]; Span<V> shift=stackalloc V[11];
        a.Clear();shift.Clear();
        bool asleep=Recumbent(input.Mode);
        Array.Fill(Visible,true);Visible[8]=!asleep&&!input.Blink;Visible[9]=!Visible[8];
        if(!asleep){
            a[1].X=.022f*MathF.Sin(t*2.7f)*m; shift[1].Y=.0014f*MathF.Sin(t*2.7f)*m;
            a[2].Z=.026f*MathF.Sin(t*2.7f)*m;a[3].Z=-a[2].Z;
        }
        switch(input.Mode){
            case FrongPoseMode.Walk:
                float gain=input.ReducedMotion?.5f:1;
                // Stance foot stays on the contact plane, swing foot lifts, arms counter-swing without a timer reset.
                for(int s=0;s<2;s++){
                    float stride=(s==0?1:-1)*step, lift=Math.Max(0,(s==0?1:-1)*MathF.Cos(input.Phase));
                    shift[6+s]=new(0,.009f*lift*gain,.014f*stride*gain);
                    a[6+s].X=-.10f*lift*gain; a[4+s].X=.34f*stride*gain;
                }
                shift[0].Y=.0018f*(1-step*step)*gain;a[0].Z=.032f*step*gain;a[1].X=-.045f;
                break;
            case FrongPoseMode.Talk:
                a[1].X=-.05f+.052f*MathF.Sin(t*8)*m;a[4].X=-.50f-.12f*MathF.Sin(t*6)*m;
                shift[10].Y=-.002f-.002f*(1+MathF.Sin(t*12))*m;
                break;
            case FrongPoseMode.Listen:
                a[1].Z=.102f;a[2].Z=-.18f;a[3].Z=-.07f;break;
            case FrongPoseMode.Sit:
                shift[0].Y=-.017f;
                for(int i=6;i<8;i++){a[i].X=-.7f;shift[i].Y=-.014f;shift[i].Z=.008f;}
                a[4].X=-.72f;a[5].X=-.72f;
                a[4].Z=.20f;a[5].Z=-.20f;a[1].X=.11f;
                break;
            case FrongPoseMode.Held:
                a[0].X=.09f;a[4]=new(-.40f,0,-.82f);a[5]=new(-.37f,0,.81f);
                a[6].X=.17f*m*MathF.Sin(t*5)+.1f;a[7].X=-.22f*m*MathF.Sin(t*5)+.05f;break;
            case FrongPoseMode.Sleep:
                a[2].Z=.14f;a[3].Z=-.14f;a[4].X=-.85f;a[5].X=-.8f;
                a[6].X=-.23f;a[7].X=-.3f;a[1].X=.08f;break;
            case FrongPoseMode.Dead:
                a[4].Z=-.42f;a[5].Z=.24f;a[1].Z=.1f;break;
            case FrongPoseMode.Crushed:
                a[4].Z=-.67f;a[5].Z=.63f;a[6].Z=-.20f;a[7].Z=.18f;break;
            case FrongPoseMode.Stabbed:
                a[1].Z=-.18f;a[4].X=-.65f;a[5].Z=.42f;a[6].X=-.24f;break;
        }
        if(input.Hurt&&!asleep){a[1].Z+=.11f;a[4].X-=.36f;}
        for(int i=0;i<11;i++){
            int parent=FrongSculpt.Parents[i];V pivot=(FrongSculpt.Pivots[i]-(parent<0?V.Zero:FrongSculpt.Pivots[parent]))*.001f;
            M local=M.CreateFromYawPitchRoll(a[i].Y,a[i].X,a[i].Z)*M.CreateTranslation(pivot+shift[i]);
            Matrices[i]=parent<0?local:local*Matrices[parent];
        }
        if(asleep){
            // Closed static postures get their support from the real lowest posed vertex. Cache per actual kit, not a guessed sprite height.
            if(!resting.TryGetValue(input.Mode,out var item)){
                float az=input.Mode switch {FrongPoseMode.Stabbed=>.36f,FrongPoseMode.Dead=>-.12f,_=>0};
                M p=M.CreateRotationX(-MathF.PI*.5f)*M.CreateRotationZ(az);
                p*=input.Mode==FrongPoseMode.Crushed?M.CreateScale(1.05f,.32f,.92f):M.CreateScale(.91f,1,.97f);
                var (min,max)=Extents(p); p*=M.CreateTranslation(-(min.X+max.X)/2,-min.Y,-(min.Z+max.Z)/2);
                item=(p,-min.Y);resting.Add(input.Mode,item);
            }
            for(int i=0;i<11;i++)Matrices[i]*=item.transform;
        }else if(input.Mode==FrongPoseMode.Sit){
            // Only the two feet can contact the plane in this bounded pose.
            float y=FootMinimum();var rise=M.CreateTranslation(0,-y,0);for(int i=0;i<11;i++)Matrices[i]*=rise;
        }
        return true;
    }
    private float FootMinimum()
    {
        float min=float.PositiveInfinity;
        for(int i=6;i<8;i++)foreach(var v in sculpt.Parts[i].HullSamples)min=MathF.Min(min,V.Transform(v,Matrices[i]).Y);
        return min;
    }
    internal (V Min,V Max) Extents(M after)
    {
        V min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
        for(int i=0;i<11;i++)if(Visible[i]){M world=Matrices[i]*after;foreach(var v in sculpt.Parts[i].HullSamples){
            var p=V.Transform(v,world);min=V.Min(min,p);max=V.Max(max,p);
        }}
        return(min,max);
    }
    internal V Socket(string name)
    {
        V At(int i,V worldMm)=>V.Transform((worldMm-FrongSculpt.Pivots[i])*.001f,Matrices[i]);
        return name switch{
            "foot"=>(At(6,new(-18,0,9))+At(7,new(18,0,9)))*.5f,
            "head"=>At(1,new(0,184,-4)),
            "hand.l"=>At(4,new(-39,53,13)), "hand.r"=>At(5,new(39,53,13)),
            "bed"=>V.Zero, _=>throw new ArgumentOutOfRangeException(nameof(name))
        };
    }
}
