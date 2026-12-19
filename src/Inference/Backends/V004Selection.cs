using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fronglet.Inference.Backends;

public enum V004BackendRoute { DirectSetupRequired, DirectMachine, DirectSidecar, Bionic }

/// <summary>Trusted launch options and this machine's selection only. World/portable setup data
/// supplies logical profiles, never the choice of a native executable. Routing has no network or
/// process side effects. A null machine is reserved for explicitly isolated development fixtures.</summary>
public sealed class V004Selection
{
    readonly string? sidecar;
    readonly bool legacy;
    V004Selection(string? path,bool bionic){sidecar=path;legacy=bionic;}
    public bool HasCliOverride=>sidecar!=null||legacy;
    public const string SetupInstruction="Set up direct llama.cpp for the selected Ground and Sun models on this computer. Choose trusted local files, prepare and review both bindings, then activate. To keep an existing Bionic installation, choose Use Bionic instead. Your saved profiles and Thinking settings will not change.";

    public static V004Selection ParseCli(IEnumerable<string> args)
    {
        const string direct="--llama-cpp-spec=",backend="--backend=";
        V004Selection? chosen=null;
        foreach(string arg in args)
        {
            if(arg=="--llama-cpp-spec"||arg=="--backend")
                throw new InvalidDataException("Use --llama-cpp-spec=<absolute local sidecar> or --backend=bionic.");
            if(!arg.StartsWith(direct,StringComparison.Ordinal)&&!arg.StartsWith(backend,StringComparison.Ordinal))continue;
            if(chosen!=null)throw new InvalidDataException("Choose one backend override; conflicting or duplicate options are not allowed.");
            if(arg.StartsWith(direct,StringComparison.Ordinal))
            {
                string path=arg[direct.Length..];
                if(!DirectBackendPreparation.LocalPath(path))throw new InvalidDataException("Use an absolute local path for --llama-cpp-spec (not a network share).");
                chosen=new(path,false);
            }
            else if(arg=="--backend=bionic")chosen=new(null,true);
            else throw new InvalidDataException("Unknown --backend value. Use --backend=bionic for compatibility, or --llama-cpp-spec=<absolute local sidecar> for pinned direct mode.");
        }
        return chosen??new(null,false);
    }

    public V004BackendRoute Route(DirectBackendSetupStore? machine)=>
        sidecar!=null?V004BackendRoute.DirectSidecar:legacy||machine==null?V004BackendRoute.Bionic:machine.Selection;

    public DirectRuntimeSetup ResolveDirect(ModelProfile[] selected,DirectBackendSetupStore? machine)
    {
        if(sidecar!=null)
        {
            // Validate at a user-initiated workload, not on launch or while browsing settings.
            using var file=new FileStream(sidecar,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(file.Length is <2 or >65536)throw new InvalidDataException("Direct backend sidecar is empty or too large.");
            var specs=JsonSerializer.Deserialize<LlamaCppLaunchSpec[]>(file,new JsonSerializerOptions{
                PropertyNameCaseInsensitive=true,AllowDuplicateProperties=false,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=12})
                ??throw new InvalidDataException("Direct backend sidecar must contain Ground and Sun bindings.");
            if(specs.Length!=2||specs.Any(s=>s==null||!DirectBackendPreparation.LocalPath(s.ModelPath)||
                (s.Mode=="owned"&&!DirectBackendPreparation.LocalPath(s.ServerPath))||
                (s.Mode=="borrowed"&&(s.ServerPath!=""||s.ServerSha256!=""))))
                throw new InvalidDataException("The selected sidecar must contain two explicit local model bindings; borrowed servers must not specify an executable.");
            var profiles=selected.Select(p=>p with{}).ToArray();
            LlamaCppFleet.Plan(profiles,specs);
            return new(profiles,specs);
        }
        if(legacy||machine==null)throw new InvalidOperationException("Bionic compatibility is selected for this run.");
        // ResolveRuntime reads one snapshot. Never convert a missing, corrupt or changed map to a fallback.
        return machine.ResolveRuntime(selected);
    }
}
