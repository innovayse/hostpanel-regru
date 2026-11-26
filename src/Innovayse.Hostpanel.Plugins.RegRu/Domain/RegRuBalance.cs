namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>What the account of REG.RU can still spend on orders.</summary>
/// <param name="Currency">
/// The ISO 4217 code of the currency; REG.RU says <c>RUR</c> and the plugin writes <c>RUB</c>.
/// </param>
/// <param name="Amount">The prepaid amount; zero or more.</param>
public sealed record RegRuBalance(string Currency, decimal Amount);
