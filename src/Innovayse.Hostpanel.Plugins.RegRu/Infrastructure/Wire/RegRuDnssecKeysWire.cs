namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>dnssec/add_keys</c>.</summary>
/// <param name="Domains">The domain with its keys.</param>
internal sealed record RegRuDnssecKeysWire(IReadOnlyList<RegRuDnssecDomainWire> Domains);
