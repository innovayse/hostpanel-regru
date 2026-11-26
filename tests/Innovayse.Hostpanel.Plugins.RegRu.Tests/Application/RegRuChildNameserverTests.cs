using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// The nameserver hosts under a domain: created with <c>domain/register_ns</c>, deleted with <c>domain/delete_ns</c> and
/// changed through the nameservers of the domain, which is the one place REG.RU lists their addresses. Each runs the real
/// plugin against the stand-in REG.RU.
/// </summary>
public sealed class RegRuChildNameserverTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>The nameserver host of the tests, under the sample domain.</summary>
    private const string Host = "ns1.example.com";

    /// <summary>Builds a harness whose account holds the sample international domain.</summary>
    /// <returns>The harness.</returns>
    private static RegRuHarness HarnessWithDomain()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName);
        return harness;
    }

    /// <summary>Makes the sample domain delegate to the host, with the addresses REG.RU lists for it.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="addresses">The addresses of the host.</param>
    private static void Delegate(RegRuHarness harness, params string[] addresses)
    {
        var domain = harness.Server.Find(RegRuSamples.DomainName).Present();
        domain.NameServers.Clear();
        domain.NameServers.AddRange([Host, "ns2.example.test"]);
        domain.NameServerAddresses[Host] = [.. addresses];
    }

    /// <summary>Builds the context that creates or changes the host.</summary>
    /// <param name="name">The name of the host.</param>
    /// <param name="domain">The domain; the sample international domain when omitted.</param>
    /// <param name="addresses">The addresses of the host.</param>
    /// <returns>The context.</returns>
    private static RegistrarChildNameserverContext Context(string name, RegistrarDomain? domain, params string[] addresses)
    {
        return new RegistrarChildNameserverContext(RegRuSamples.Connection(), domain ?? RegRuSamples.Domain, name, addresses);
    }

    /// <summary>A host is registered with its addresses in the canonical form, and a repeat is already applied.</summary>
    [Fact]
    public async Task Create_RegistersTheHostWithItsAddressesAndARepeatIsAlreadyApplied()
    {
        var harness = HarnessWithDomain();
        var context = Context(" NS1.Example.COM ", null, "2001:DB8:0:0:0:0:0:1", "192.0.2.1", "192.0.2.1");

        var first = await harness.Plugin.CreateChildNameserverAsync(context, Ct);
        var second = await harness.Plugin.CreateChildNameserverAsync(context, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        var input = harness.Server.Requests.First(entry => entry.Function == "domain/register_ns").Input.Present();
        input.Text("domain_name").Should().Be(RegRuSamples.DomainName);
        input.Text("ns0").Should().Be(Host);
        input.Text("ns0ip").Should().Be("192.0.2.1,2001:db8::1");
        harness.Server.Find(RegRuSamples.DomainName).Present().Hosts.Should().ContainKey(Host);
    }

    /// <summary>A host the domain already delegates to with exactly these addresses is already there and nothing is sent.</summary>
    [Fact]
    public async Task Create_OfAHostThatIsListedWithTheSameAddresses_IsAlreadyApplied()
    {
        var harness = HarnessWithDomain();
        Delegate(harness, "192.0.2.1");

        var result = await harness.Plugin.CreateChildNameserverAsync(Context(Host, null, "192.0.2.1"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Calls("domain/register_ns").Should().Be(0);
    }

    /// <summary>A name that is not under the domain and an address that is no IP address are refused before any change is sent.</summary>
    /// <param name="host">The name of the host.</param>
    /// <param name="address">The address.</param>
    [Theory]
    [InlineData("ns1.other.test", "192.0.2.1")]
    [InlineData("example.com", "192.0.2.1")]
    [InlineData("ns1.example.com", "not-an-address")]
    [InlineData("ns1.example.com", "")]
    public async Task Create_WithAHostOrAnAddressThatIsNotValid_IsRefusedBeforeAnyChange(string host, string address)
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.CreateChildNameserverAsync(Context(host, null, address), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        harness.Server.Calls("domain/register_ns").Should().Be(0);
    }

    /// <summary>A list with no address at all is refused.</summary>
    [Fact]
    public async Task Create_WithNoAddress_IsRefused()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.CreateChildNameserverAsync(Context(Host, null), Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        harness.Server.Calls("domain/register_ns").Should().Be(0);
    }

    /// <summary>REG.RU takes hosts through the API only for the international zones, so a Russian zone is not supported.</summary>
    [Fact]
    public async Task EveryOperation_ForARussianZone_IsNotSupportedAndSendsNothing()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.RussianDomainName);
        var context = Context("ns1.example.ru", RegRuSamples.RussianDomain, "192.0.2.1");

        var created = await harness.Plugin.CreateChildNameserverAsync(context, Ct);
        var updated = await harness.Plugin.UpdateChildNameserverAsync(context, Ct);
        var deleted = await harness.Plugin.DeleteChildNameserverAsync(
            new RegistrarChildNameserverRemovalContext(RegRuSamples.Connection(), RegRuSamples.RussianDomain, "ns1.example.ru"),
            Ct);

        created.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        updated.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        deleted.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A domain the account does not hold is not found, for a creation, a change and a deletion.</summary>
    [Fact]
    public async Task EveryOperation_ForADomainTheAccountDoesNotHold_IsNotFound()
    {
        var harness = new RegRuHarness();
        var ghost = new RegistrarDomain("ghost.com", "ghost.com");

        var created = await harness.Plugin.CreateChildNameserverAsync(Context("ns1.ghost.com", ghost, "192.0.2.1"), Ct);
        var updated = await harness.Plugin.UpdateChildNameserverAsync(Context("ns1.ghost.com", ghost, "192.0.2.1"), Ct);
        var deleted = await harness.Plugin.DeleteChildNameserverAsync(
            new RegistrarChildNameserverRemovalContext(RegRuSamples.Connection(), ghost, "ns1.ghost.com"),
            Ct);

        created.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        updated.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        deleted.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>The registry turning a host down for another reason is a refusal of the nameserver.</summary>
    [Fact]
    public async Task Create_RefusedByTheRegistry_IsRefusedAsNameserverInvalid()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(
            "domain/register_ns",
            StubReply.Ok("""{"result":"success","answer":{"resp":{"status":"error"}}}"""));

        var result = await harness.Plugin.CreateChildNameserverAsync(Context(Host, null, "192.0.2.1"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
    }

    /// <summary>An answer with no status of the registry proves nothing, so the plugin throws.</summary>
    [Fact]
    public async Task Create_WithAnAnswerThatNamesNoStatus_Throws()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script("domain/register_ns", StubReply.Ok("""{"result":"success","answer":{"user":"x"}}"""));

        var act = () => harness.Plugin.CreateChildNameserverAsync(Context(Host, null, "192.0.2.1"), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableAnswer);
    }

    /// <summary>
    /// The addresses of a host the domain uses are replaced through the nameservers of the domain: the same list in the
    /// same order, with the new addresses on the host and none on the other nameserver. A repeat is already applied.
    /// </summary>
    [Fact]
    public async Task Update_ReplacesTheAddressesThroughTheNameserversOfTheDomain()
    {
        var harness = HarnessWithDomain();
        Delegate(harness, "192.0.2.1");
        var context = Context(Host, null, "192.0.2.7", "192.0.2.8");

        var first = await harness.Plugin.UpdateChildNameserverAsync(context, Ct);
        var second = await harness.Plugin.UpdateChildNameserverAsync(context, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        var nss = harness.Server.Requests.Single(entry => entry.Function == "domain/update_nss").Input.Present();
        nss.Text("nss", "ns0").Should().Be(Host);
        nss.Text("nss", "ns0ip").Should().Be("192.0.2.7,192.0.2.8");
        nss.Text("nss", "ns1").Should().Be("ns2.example.test");
        nss.Has("nss", "ns1ip").Should().BeFalse();
        harness.Server.Find(RegRuSamples.DomainName).Present().NameServerAddresses[Host].Should().Equal("192.0.2.7", "192.0.2.8");
    }

    /// <summary>A host the domain does not use cannot be read at REG.RU, so a change of it is not found.</summary>
    [Fact]
    public async Task Update_OfAHostTheDomainDoesNotUse_IsNotFound()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.UpdateChildNameserverAsync(Context(Host, null, "192.0.2.1"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.Calls("domain/update_nss").Should().Be(0);
    }

    /// <summary>A host the domain does not use is deleted without an address, and a repeat finds it gone.</summary>
    [Fact]
    public async Task Delete_OfAHostTheDomainDoesNotUse_DeletesItWithoutAnAddressAndARepeatIsAlreadyApplied()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(RegRuSamples.DomainName).Present().Hosts[Host] = ["192.0.2.1"];
        var context = new RegistrarChildNameserverRemovalContext(RegRuSamples.Connection(), RegRuSamples.Domain, Host);

        var first = await harness.Plugin.DeleteChildNameserverAsync(context, Ct);
        var second = await harness.Plugin.DeleteChildNameserverAsync(context, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Requests.First(entry => entry.Function == "domain/delete_ns").Input.Present().Has("ns0ip").Should().BeFalse();
        harness.Server.Find(RegRuSamples.DomainName).Present().Hosts.Should().BeEmpty();
    }

    /// <summary>A host the domain uses is deleted address by address, with the addresses REG.RU lists for it.</summary>
    [Fact]
    public async Task Delete_OfAHostTheDomainUses_DeletesEachListedAddress()
    {
        var harness = HarnessWithDomain();
        Delegate(harness, "192.0.2.1", "192.0.2.2");
        harness.Server.Find(RegRuSamples.DomainName).Present().Hosts[Host] = ["192.0.2.1", "192.0.2.2"];
        var context = new RegistrarChildNameserverRemovalContext(RegRuSamples.Connection(), RegRuSamples.Domain, Host);

        var result = await harness.Plugin.DeleteChildNameserverAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Where(entry => entry.Function == "domain/delete_ns")
            .Select(entry => entry.Input.Present().Text("ns0ip"))
            .Should().Equal("192.0.2.1", "192.0.2.2");
        harness.Server.Find(RegRuSamples.DomainName).Present().Hosts.Should().BeEmpty();
    }

    /// <summary>A name that is not under the domain is refused without a deletion.</summary>
    [Fact]
    public async Task Delete_OfANameNotUnderTheDomain_IsRefused()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarChildNameserverRemovalContext(RegRuSamples.Connection(), RegRuSamples.Domain, "ns1.other.test");

        var result = await harness.Plugin.DeleteChildNameserverAsync(context, Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        harness.Server.Calls("domain/delete_ns").Should().Be(0);
    }

    /// <summary>The SDK contract holds for the creation, the change and the deletion of a host: every repeat is a success.</summary>
    [Fact]
    public async Task Operations_AreIdempotent()
    {
        var harness = HarnessWithDomain();
        Delegate(harness, "192.0.2.1");
        var removal = new RegistrarChildNameserverRemovalContext(
            RegRuSamples.Connection(),
            RegRuSamples.Domain,
            "ns9.example.com");
        harness.Server.Find(RegRuSamples.DomainName).Present().Hosts["ns9.example.com"] = ["192.0.2.9"];

        await RegistrarContract.AssertCreateChildNameserverIsIdempotentAsync(
            harness.Plugin,
            Context("ns8.example.com", null, "192.0.2.8"),
            3,
            Ct);
        await RegistrarContract.AssertUpdateChildNameserverIsIdempotentAsync(
            harness.Plugin,
            Context(Host, null, "192.0.2.5"),
            3,
            Ct);
        await RegistrarContract.AssertDeleteChildNameserverIsIdempotentAsync(harness.Plugin, removal, 3, Ct);
    }

    /// <summary>
    /// A change of the nameservers of a domain keeps the addresses REG.RU lists for a nameserver under the domain, because
    /// the registry refuses such a nameserver without them; a nameserver elsewhere is sent by name alone.
    /// </summary>
    [Fact]
    public async Task SetNameservers_KeepsTheAddressesOfAHostUnderTheDomain()
    {
        var harness = HarnessWithDomain();
        Delegate(harness, "192.0.2.1");
        var context = new RegistrarNameserversContext(
            RegRuSamples.Connection(),
            RegRuSamples.Domain,
            ["ns2.example.test", Host]);

        var result = await harness.Plugin.SetNameserversAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var nss = harness.Server.Requests.Single(entry => entry.Function == "domain/update_nss").Input.Present();
        nss.Text("nss", "ns0").Should().Be("ns2.example.test");
        nss.Has("nss", "ns0ip").Should().BeFalse();
        nss.Text("nss", "ns1").Should().Be(Host);
        nss.Text("nss", "ns1ip").Should().Be("192.0.2.1");
    }

    /// <summary>A list of nameservers none of which is under the domain is sent without reading the current ones.</summary>
    [Fact]
    public async Task SetNameservers_OutsideTheDomain_ReadsNothing()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarNameserversContext(
            RegRuSamples.Connection(),
            RegRuSamples.Domain,
            ["ns1.example.test", "ns2.example.test"]);

        await harness.Plugin.SetNameserversAsync(context, Ct);

        harness.Server.Calls("domain/get_nss").Should().Be(0);
    }
}
