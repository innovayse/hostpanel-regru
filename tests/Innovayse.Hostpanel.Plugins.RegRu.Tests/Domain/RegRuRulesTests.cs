using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>
/// The small rules of REG.RU kept in the domain: how many nameservers a domain takes, where WHOIS privacy exists, the
/// one date format and the one currency.
/// </summary>
public sealed class RegRuRulesTests
{
    /// <summary>One to four nameservers, none blank, can be sent.</summary>
    [Fact]
    public void Nameservers_AreSendableWhenOneToFourAndNoneIsBlank()
    {
        RegRuNameservers.AreSendable(["ns1.example.test"]).Should().BeTrue();
        RegRuNameservers.AreSendable(["a.example.test", "b.example.test", "c.example.test", "d.example.test"])
            .Should().BeTrue();
        RegRuNameservers.AreSendable([]).Should().BeFalse();
        RegRuNameservers.AreSendable(["a", "b", "c", "d", "e"]).Should().BeFalse();
        RegRuNameservers.AreSendable(["a.example.test", " "]).Should().BeFalse();
    }

    /// <summary>WHOIS privacy exists for the Russian zones, and only a person can use it.</summary>
    [Fact]
    public void WhoisPrivacy_ExistsForRussianZonesAndForPersonsOnly()
    {
        var russian = RegRuDomainName.Parse("example.ru").Present();
        var international = RegRuDomainName.Parse("example.com").Present();
        var organisation = RegRuSamples.Contact with { Organization = "Example LLC" };

        RegRuWhoisPrivacy.ExistsFor(russian).Should().BeTrue();
        RegRuWhoisPrivacy.ExistsFor(international).Should().BeFalse();
        RegRuWhoisPrivacy.IsOfferedFor(russian, RegRuSamples.Contact).Should().BeTrue();
        RegRuWhoisPrivacy.IsOfferedFor(russian, organisation).Should().BeFalse();
        RegRuWhoisPrivacy.IsOfferedFor(international, RegRuSamples.Contact).Should().BeFalse();
    }

    /// <summary>A date is read as a calendar day in UTC, whatever the culture of the caller.</summary>
    [Fact]
    public void Date_IsReadAsAUtcDay()
    {
        RegRuDate.Parse("2027-03-15").Should().Be(new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero));
        RegRuDate.Parse("not a date").Should().BeNull();
        RegRuDate.Parse(null).Should().BeNull();
    }

    /// <summary>REG.RU states roubles as RUR, and the host is given the ISO code.</summary>
    [Fact]
    public void Money_NamesTheApiAndTheIsoCurrency()
    {
        RegRuMoney.ApiCurrency.Should().Be("RUR");
        RegRuMoney.IsoCurrency.Should().Be("RUB");
    }
}
