namespace Fronglet.Inference;

internal interface IModelControl
{
    Task<HashSet<string>> LoadedAsync(CancellationToken token);
    Task LoadAsync(ModelProfile profile,CancellationToken token);
    Task UnloadAsync(string identifier,CancellationToken token);
}
/// <summary>Explicit creation establishes ownership. Discovering or using a preloaded model never does.</summary>
internal sealed class ModelLeaseManager(IModelControl control)
{
    private readonly HashSet<string> _owned=new(StringComparer.Ordinal);
    private readonly object _sync=new();
    public IReadOnlyList<string> OwnedModelIds {get{lock(_sync)return _owned.Order(StringComparer.Ordinal).ToArray();}}
    public async Task<IReadOnlyList<string>> EnsureLoadedAsync(IEnumerable<ModelProfile> profiles,CancellationToken token)
    {
        var loaded=await control.LoadedAsync(token);var added=new List<string>();
        foreach(var profile in profiles.DistinctBy(p=>p.ApiModelId,StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();if(loaded.Contains(profile.ApiModelId))continue;
            await control.LoadAsync(profile,token);lock(_sync)_owned.Add(profile.ApiModelId);
            loaded=await control.LoadedAsync(token);
            if(!loaded.Contains(profile.ApiModelId))throw new InvalidOperationException("Bionic did not report the exact loaded identifier: "+profile.ApiModelId);
            added.Add(profile.ApiModelId);
        }
        return added;
    }
    public async Task<IReadOnlyList<string>> ReleaseOwnedAsync(CancellationToken token)
    {
        var owned=OwnedModelIds;if(owned.Count==0)return Array.Empty<string>();
        var loaded=await control.LoadedAsync(token);var released=new List<string>();
        foreach(string id in owned)
        {
            token.ThrowIfCancellationRequested();
            if(loaded.Contains(id))
            {
                await control.UnloadAsync(id,token);loaded=await control.LoadedAsync(token);
                if(loaded.Contains(id))throw new InvalidOperationException("Bionic still reports the game-owned model loaded: "+id);
                released.Add(id);
            }
            lock(_sync)_owned.Remove(id);
        }
        return released;
    }
}
