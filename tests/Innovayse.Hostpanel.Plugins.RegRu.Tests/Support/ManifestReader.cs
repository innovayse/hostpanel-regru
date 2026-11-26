using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Support;

/// <summary>
/// Reads <c>plugin.json</c> the way the host does: the SDK's <see cref="PluginManifest"/> with case-insensitive names and
/// camel case enum names, which also reads the flag names of <c>operations</c> written as <c>register, transfer</c>.
/// </summary>
public static class ManifestReader
{
    /// <summary>The JSON options the host deserialises manifests with.</summary>
    private static readonly JsonSerializerOptions HostJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Reads the manifest that ships with the plugin.</summary>
    /// <returns>The parsed manifest.</returns>
    public static PluginManifest Read()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginFiles.ReadManifestText(), HostJsonOptions).Present();
    }
}
