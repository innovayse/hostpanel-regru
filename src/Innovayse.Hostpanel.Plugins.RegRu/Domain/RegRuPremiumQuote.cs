namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>What REG.RU charges for a premium name, per year, as the availability check states it.</summary>
/// <param name="Currency">The ISO 4217 code of the currency of the prices.</param>
/// <param name="Register">The price of a registration.</param>
/// <param name="Renew">The price of a renewal, or <see langword="null"/> when REG.RU states none.</param>
public sealed record RegRuPremiumQuote(string Currency, decimal Register, decimal? Renew);
