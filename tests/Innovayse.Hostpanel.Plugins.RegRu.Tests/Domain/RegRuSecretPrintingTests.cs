using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>
/// Every record that holds a secret or a contact detail prints without it, so a log line or an exception message that
/// includes one leaks nothing.
/// </summary>
public sealed class RegRuSecretPrintingTests
{
    /// <summary>The domain of the sample purchases.</summary>
    private static readonly RegRuDomainName SampleDomain = RegRuDomainName.Parse("example.com").Present();

    /// <summary>Builds the transfer purchase of the sample domain.</summary>
    /// <returns>The purchase.</returns>
    private static RegRuPurchase Transfer()
    {
        return new RegRuPurchase(
            RegRuPurchaseKind.Transfer,
            SampleDomain,
            1,
            RegRuSamples.Contact,
            RegistrarRoleContacts.None,
            new Dictionary<string, string>(),
            RegRuSamples.AuthCode,
            []);
    }

    /// <summary>The connection hides the login and the password and keeps the address.</summary>
    [Fact]
    public void Connection_HidesTheLoginAndThePassword()
    {
        var text = new RegRuConnection(StubRegRuServer.Username, StubRegRuServer.Password, RegRuSamples.ApiUrl).ToString();

        text.Should().NotContain(StubRegRuServer.Username).And.NotContain(StubRegRuServer.Password);
        text.Should().Contain(RegRuSamples.ApiUrl);
    }

    /// <summary>A purchase hides its authorization code and its contact.</summary>
    [Fact]
    public void Purchase_HidesTheCodeAndTheContact()
    {
        var text = Transfer().ToString();

        text.Should().NotContain(RegRuSamples.AuthCode).And.NotContain(RegRuSamples.ContactEmail).And.NotContain("Hakobyan");
    }

    /// <summary>The wire shapes of an order and of a contact change hide the contacts and the code.</summary>
    [Fact]
    public void WireShapes_HideWhatTheyCarry()
    {
        var order = RegRuWireMapper.ToOrder(Transfer()).ToString();
        var change = RegRuWireMapper.ToContacts(
            new RegRuContactChange(SampleDomain, RegRuSamples.Contact, RegistrarRoleContacts.None, new Dictionary<string, string>()))
            .ToString();

        order.Should().NotContain(RegRuSamples.AuthCode).And.NotContain(RegRuSamples.ContactEmail).And.NotContain("Hakobyan");
        change.Should().NotContain(RegRuSamples.ContactEmail).And.NotContain("Hakobyan");
    }
}
