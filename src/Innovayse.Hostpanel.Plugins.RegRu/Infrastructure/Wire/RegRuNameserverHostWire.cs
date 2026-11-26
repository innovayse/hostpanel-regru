using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>domain/register_ns</c> and <c>domain/delete_ns</c>, which name one nameserver host.</summary>
/// <param name="DomainName">The domain the host lives under, in its ASCII form.</param>
/// <param name="Ns0">The name of the host.</param>
/// <param name="Ns0Ip">The addresses of the host, separated by commas, or <see langword="null"/> when none is named.</param>
internal sealed record RegRuNameserverHostWire(
    string DomainName,
    string Ns0,
    [property: JsonPropertyName("ns0ip")] string? Ns0Ip);
