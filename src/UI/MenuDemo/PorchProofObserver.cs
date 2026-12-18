using System.Diagnostics.Tracing;
using System.Reflection;
using Fronglet.World;
using Godot;
namespace Fronglet.UI;

/// <summary>Instantiated ONLY by tools/pixel-menu-proof/Porch.tscn, before
/// the actual main scene enters. No listener or reflection in the game.</summary>
public partial class PorchProofObserver : Node
{
    private sealed class NetCounts:EventListener
    {
        internal int Http,Connect,Dns;
        protected override void OnEventSourceCreated(EventSource s)
        {if(s.Name is "System.Net.Http" or "System.Net.Sockets" or "System.Net.NameResolution")EnableEvents(s,EventLevel.Informational);}
        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if(e.EventSource.Name=="System.Net.Http"&&e.EventName=="RequestStart")Interlocked.Increment(ref Http);
            if(e.EventSource.Name=="System.Net.Sockets"&&e.EventName=="ConnectStart")Interlocked.Increment(ref Connect);
            if(e.EventSource.Name=="System.Net.NameResolution"&&e.EventName=="ResolutionStart")Interlocked.Increment(ref Dns);
        }
    }
    private static readonly string[] NullNames=["_world","_entry","_worldBackendLock","_directLlamaFleet","_cognition","_provider"];
    private readonly FieldInfo[] _nullFields=NullNames.Select(n=>typeof(FrongletApp).GetField(n,BindingFlags.NonPublic|BindingFlags.Instance)??throw new InvalidOperationException("Proof field missing: "+n)).ToArray();
    private readonly FieldInfo _ready=typeof(FrongletApp).GetField("_modelReady",BindingFlags.NonPublic|BindingFlags.Instance)!;
    private NetCounts? _counts;private int _samples,_bad;
    public override void _EnterTree(){_counts=new NetCounts();}
    public override void _Process(double delta)
    {
        var app=GetNodeOrNull<FrongletApp>("../Fronglet");
        if(app!=null){_samples++;if(_nullFields.Any(f=>f.GetValue(app)!=null)||_ready.GetValue(app) is true)_bad++;}
        SetMeta("http",_counts!.Http);SetMeta("socket",_counts.Connect);SetMeta("dns",_counts.Dns);SetMeta("samples",_samples);SetMeta("non_lazy",_bad);
    }
    public override void _ExitTree(){_counts?.Dispose();_counts=null;}
}
