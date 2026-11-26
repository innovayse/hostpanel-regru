namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// The one place the currency of REG.RU is named. REG.RU states every amount in Russian roubles and calls the currency
/// <c>RUR</c>, the old code, while the host expects ISO 4217.
/// </summary>
public static class RegRuMoney
{
    /// <summary>The code REG.RU uses in its requests and answers.</summary>
    public const string ApiCurrency = "RUR";

    /// <summary>The ISO 4217 code of the same currency, which the host is given.</summary>
    public const string IsoCurrency = "RUB";

    /// <summary>Turns the code of a currency in an answer of REG.RU into its ISO 4217 code.</summary>
    /// <param name="code">The code as REG.RU writes it, or <see langword="null"/> when the answer names none.</param>
    /// <returns>
    /// <see cref="IsoCurrency"/> for the old rouble code and for an answer with no code, because REG.RU states amounts in
    /// roubles unless a currency is asked for; any other code in upper case.
    /// </returns>
    public static string ToIso(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || string.Equals(code.Trim(), ApiCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return IsoCurrency;
        }

        return code.Trim().ToUpperInvariant();
    }
}
