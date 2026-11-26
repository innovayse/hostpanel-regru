namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>A nameserver of a domain, with the addresses REG.RU lists for a nameserver that lives under the domain.</summary>
/// <param name="Name">The host name in lower case.</param>
/// <param name="Addresses">The addresses of the host, or an empty list for a nameserver that is not under the domain.</param>
public sealed record RegRuNameserverHost(string Name, IReadOnlyList<string> Addresses);
