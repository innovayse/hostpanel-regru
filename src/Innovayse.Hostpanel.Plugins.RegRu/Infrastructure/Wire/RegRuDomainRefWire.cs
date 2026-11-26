namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>One domain named in the parameters of a function of REG.RU.</summary>
/// <param name="Dname">The domain name in its ASCII form.</param>
internal sealed record RegRuDomainRefWire(string Dname);
