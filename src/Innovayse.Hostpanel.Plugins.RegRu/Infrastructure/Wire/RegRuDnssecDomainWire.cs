namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>One domain of <c>dnssec/add_keys</c> with the keys to pass to its parent zone.</summary>
/// <param name="Dname">The domain name in its ASCII form.</param>
/// <param name="Records">The delegation signer lines.</param>
internal sealed record RegRuDnssecDomainWire(string Dname, IReadOnlyList<string> Records);
