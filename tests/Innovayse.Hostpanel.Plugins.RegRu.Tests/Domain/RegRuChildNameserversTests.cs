using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>
/// The rules of a nameserver host under its domain: which zones take one, a host must be under its domain, the addresses
/// are IPv4 or IPv6 in their canonical form, and two lists of addresses are compared without regard to order.
/// </summary>
public sealed class RegRuChildNameserversTests
{
    /// <summary>The domain of the tests.</summary>
    private static readonly RegRuDomainName Domain = RegRuDomainName.Parse("example.com").Present();

    /// <summary>The international zones take hosts through the API, and the Russian zones do not.</summary>
    [Fact]
    public void AreOfferedFor_IsTrueOnlyForInternationalZones()
    {
        RegRuChildNameservers.AreOfferedFor(Domain).Should().BeTrue();
        RegRuChildNameservers.AreOfferedFor(RegRuDomainName.Parse("example.ru").Present()).Should().BeFalse();
        RegRuChildNameservers.AreOfferedFor(RegRuDomainName.Parse("example.xn--p1ai").Present()).Should().BeFalse();
    }

    /// <summary>A host name is lower case and ASCII, and only a name under the domain passes.</summary>
    /// <param name="host">The name the host sent.</param>
    /// <param name="expected">The normalized name, or <see langword="null"/> when it is refused.</param>
    [Theory]
    [InlineData("NS1.Example.com", "ns1.example.com")]
    [InlineData(" ns1.example.com ", "ns1.example.com")]
    [InlineData("a.b.example.com", "a.b.example.com")]
    [InlineData("example.com", null)]
    [InlineData("ns1.other.com", null)]
    [InlineData("ns1.notexample.com", null)]
    [InlineData("bad_name.example.com", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void NormalizeHost_AcceptsOnlyANameUnderTheDomain(string? host, string? expected)
    {
        RegRuChildNameservers.NormalizeHost(Domain, host).Should().Be(expected);
    }

    /// <summary>Addresses are written canonically, without repeats and in order; an empty list or a wrong entry is none.</summary>
    [Fact]
    public void NormalizeAddresses_WritesTheCanonicalListOrNone()
    {
        RegRuChildNameservers.NormalizeAddresses(["2001:DB8:0:0:0:0:0:1", " 192.0.2.1 ", "192.0.2.1"])
            .Should().Equal("192.0.2.1", "2001:db8::1");
        RegRuChildNameservers.NormalizeAddresses([]).Should().BeNull();
        RegRuChildNameservers.NormalizeAddresses(["192.0.2.1", "nope"]).Should().BeNull();
        RegRuChildNameservers.NormalizeAddresses(["999.1.1.1"]).Should().BeNull();
    }

    /// <summary>Two lists of addresses are the same when they hold the same addresses, in any order and any spelling.</summary>
    [Fact]
    public void SameAddresses_IgnoresOrderAndSpelling()
    {
        RegRuChildNameservers.SameAddresses(["2001:DB8::1", "192.0.2.1"], ["192.0.2.1", "2001:db8::1"]).Should().BeTrue();
        RegRuChildNameservers.SameAddresses(["192.0.2.1"], ["192.0.2.1", "192.0.2.2"]).Should().BeFalse();
        RegRuChildNameservers.SameAddresses([], ["192.0.2.1"]).Should().BeFalse();
    }
}
