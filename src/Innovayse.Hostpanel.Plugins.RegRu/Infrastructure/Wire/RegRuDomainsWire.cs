namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>
/// The parameters of a function that only names domains: the availability check, a service lookup, the state of a
/// transfer, the zone and DNSSEC reads and the DNSSEC switch. The plugin always names one domain.
/// </summary>
/// <param name="Domains">The domains the function is about.</param>
internal sealed record RegRuDomainsWire(IReadOnlyList<RegRuDomainRefWire> Domains);
