namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>What the price list of REG.RU states for one zone, per year.</summary>
/// <param name="Tld">The zone without a leading dot, in lower case and in its ASCII form.</param>
/// <param name="Register">The price of a registration for one year.</param>
/// <param name="Renew">The price of a renewal for one year.</param>
public sealed record RegRuTldPrice(string Tld, decimal Register, decimal Renew);
