using System.Text;
using System.Text.Json;

namespace Fronglet.Inference;

/// <summary>One atomic override document keeps both species' settings consistent.</summary>
public static class ModelConfigurationStore
{
    private sealed record Configuration(int Version, ModelProfile[] Profiles);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static ModelProfile[] Read(string configDirectory)
    {
        string overridePath = Path.Combine(configDirectory, "model-settings.json");
        if (!File.Exists(overridePath))
            return NormalizeAndValidate(LocalInferenceProvider.LoadProfiles(Path.Combine(configDirectory, "Models")));

        var document = JsonSerializer.Deserialize<Configuration>(File.ReadAllText(overridePath), JsonOptions)
            ?? throw new InvalidDataException("The saved model settings are empty.");
        if (document.Version != 1 || document.Profiles is null)
            throw new InvalidDataException("Unsupported model settings version.");
        return NormalizeAndValidate(document.Profiles);
    }

    public static ModelProfile[] NormalizeAndValidate(IEnumerable<ModelProfile> profiles)
    {
        var normalized = profiles.Select(profile => profile with
        {
            ApiModelId = profile.ApiModelId.Trim(),
            Endpoint = profile.Endpoint.Trim().TrimEnd('/'),
            DisplayName = profile.DisplayName.Trim(),
            BackendParallelPredictions = profile.RequestedBackendParallel
        }).OrderBy(profile => profile.RegistryId, StringComparer.Ordinal).ToArray();

        if (normalized.Length != 2 || normalized[0].RegistryId != "ground-default" || normalized[1].RegistryId != "sun-default")
            throw new InvalidDataException("Settings must contain exactly one Ground and one Sun model profile.");
        foreach (var profile in normalized) profile.Validate();
        return normalized;
    }

    public static void Save(string configDirectory, ModelProfile[] profiles)
    {
        var normalized = NormalizeAndValidate(profiles);
        Directory.CreateDirectory(configDirectory);
        string destination = Path.Combine(configDirectory, "model-settings.json");
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(JsonSerializer.Serialize(new Configuration(1, normalized), JsonOptions));
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
