namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>domain/update_nss</c>.</summary>
/// <param name="Domains">The domain to change.</param>
/// <param name="Nss">The nameservers by the names REG.RU gives them, <c>ns0</c> to <c>ns3</c>.</param>
internal sealed record RegRuNameserversWire(
    IReadOnlyList<RegRuDomainRefWire> Domains,
    IReadOnlyDictionary<string, string> Nss);
