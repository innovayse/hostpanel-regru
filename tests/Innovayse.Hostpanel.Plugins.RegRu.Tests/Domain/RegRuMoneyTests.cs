using Innovayse.Hostpanel.Plugins.RegRu.Domain;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>The currency REG.RU writes and the code the host expects for it.</summary>
public sealed class RegRuMoneyTests
{
    /// <summary>The old rouble code is the ISO rouble, no code is the rouble too, and any other code is kept in upper case.</summary>
    /// <param name="code">The code as REG.RU writes it.</param>
    /// <param name="iso">The ISO 4217 code.</param>
    [Theory]
    [InlineData("RUR", "RUB")]
    [InlineData("rur", "RUB")]
    [InlineData(null, "RUB")]
    [InlineData(" ", "RUB")]
    [InlineData("usd", "USD")]
    [InlineData("EUR", "EUR")]
    public void ToIso_NamesTheCurrencyTheWayTheHostExpectsIt(string? code, string iso)
    {
        RegRuMoney.ToIso(code).Should().Be(iso);
    }
}
