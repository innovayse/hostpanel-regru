using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// The promises of <see cref="IRegistrarOperationsPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="RegistrarContract"/> against the stand-in REG.RU. The stand-in keeps the state a call leaves behind, so a
/// repeat meets what the first call did, as it does at the real service. The operations REG.RU does not have answer not
/// supported, which the contract allows for an unknown domain and for the reads; their repeat is not checked, because
/// nothing is ever done.
/// </summary>
public sealed class RegRuRegistrarContractTests
{
    /// <summary>How many times each contract check repeats a call.</summary>
    private const int Calls = 3;

    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>The expiry the host holds for the sample domain before a renewal.</summary>
    private static readonly DateTimeOffset HeldExpiry = new(2027, 3, 15, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Builds a harness whose account holds the sample domain with a contact and a zone.</summary>
    /// <returns>The harness.</returns>
    private static RegRuHarness HarnessWithDomain()
    {
        var harness = new RegRuHarness();
        var domain = harness.Server.AddDomain(RegRuSamples.DomainName);
        domain.Records = [new StubRecord("A", "www", "192.0.2.1", null)];
        return harness;
    }

    /// <summary>Repeating a registration answers already applied with the same reference and buys the domain once.</summary>
    [Fact]
    public async Task Register_IsIdempotent()
    {
        var harness = new RegRuHarness();

        var first = await RegistrarContract.AssertRegisterIsIdempotentAsync(harness.Plugin, RegRuSamples.Register(), Calls, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        first.Value.Present().RegistrarRef.Should().Be(RegRuSamples.DomainName);
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>Repeating a transfer answers already applied with the same reference and buys the transfer once.</summary>
    [Fact]
    public async Task Transfer_IsIdempotent()
    {
        var harness = new RegRuHarness();

        var first = await RegistrarContract.AssertTransferIsIdempotentAsync(harness.Plugin, RegRuSamples.Transfer(), Calls, Ct);

        first.Value.Present().RequiresPolling.Should().BeTrue();
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>Repeating a renewal that carries the expiry the host held renews once.</summary>
    [Fact]
    public async Task Renew_IsIdempotent()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertRenewIsIdempotentAsync(harness.Plugin, RegRuSamples.Renew(1, HeldExpiry), Calls, Ct);

        harness.Server.Purchases.Should().ContainSingle();
        harness.Server.Find(RegRuSamples.DomainName).Present().Expires.Should().Be(new DateTime(2028, 3, 15, 0, 0, 0, DateTimeKind.Utc));
    }

    /// <summary>Repeating a change of the nameservers is a success every time.</summary>
    [Fact]
    public async Task SetNameservers_IsIdempotent()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarNameserversContext(
            RegRuSamples.Connection(),
            RegRuSamples.Domain,
            ["ns1.example.test", "ns2.example.test"]);

        await RegistrarContract.AssertSetNameserversIsIdempotentAsync(harness.Plugin, context, Calls, Ct);

        harness.Server.Find(RegRuSamples.DomainName).Present().NameServers.Should().Equal("ns1.example.test", "ns2.example.test");
    }

    /// <summary>Repeating the automatic renewal switch and the WHOIS privacy switch of a Russian zone is a success every time.</summary>
    [Fact]
    public async Task Switches_AreIdempotent()
    {
        var harness = HarnessWithDomain();
        harness.Server.AddDomain(RegRuSamples.RussianDomainName);

        await RegistrarContract.AssertSetAutoRenewIsIdempotentAsync(harness.Plugin, RegRuSamples.Flag(true), Calls, Ct);
        await RegistrarContract.AssertSetWhoisPrivacyIsIdempotentAsync(
            harness.Plugin,
            RegRuSamples.Flag(true, RegRuSamples.RussianDomain),
            Calls,
            Ct);

        harness.Server.Find(RegRuSamples.DomainName).Present().AutoRenew.Should().BeTrue();
        harness.Server.Find(RegRuSamples.RussianDomainName).Present().PrivatePerson.Should().BeTrue();
    }

    /// <summary>Repeating a change of the DNSSEC records is a success every time.</summary>
    [Fact]
    public async Task Dnssec_IsIdempotent()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(RegRuSamples.DomainName).Present().UsesRegRuNameservers = false;
        var record = new RegistrarDsRecord(12345, 13, 2, "49FD46E6C4B45C55D4AC69E9");
        var context = new RegistrarDnssecContext(RegRuSamples.Connection(), RegRuSamples.Domain, [record]);

        await RegistrarContract.AssertSetDnssecIsIdempotentAsync(harness.Plugin, context, Calls, Ct);

        harness.Server.Find(RegRuSamples.DomainName).Present().DsLines.Should().ContainSingle();
    }

    /// <summary>Repeating a change of the contact is a success every time.</summary>
    [Fact]
    public async Task SetContact_IsIdempotent()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarContactContext(RegRuSamples.Connection(), RegRuSamples.Domain, RegRuSamples.Contact);

        await RegistrarContract.AssertSetContactIsIdempotentAsync(harness.Plugin, context, Calls, Ct);
    }

    /// <summary>
    /// Repeating an add, an update and a delete of a DNS record is a success every time and leaves the other records
    /// alone.
    /// </summary>
    [Fact]
    public async Task DnsRecords_AreIdempotent()
    {
        var harness = HarnessWithDomain();
        var connection = RegRuSamples.Connection();
        var added = RegRuSamples.Record(RegistrarDnsRecordType.Txt, "@", "v=spf1 -all");
        var current = RegRuSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var updated = current with { Value = "192.0.2.9" };

        await RegistrarContract.AssertAddDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordContext(connection, RegRuSamples.Domain, added),
            Calls,
            Ct);
        await RegistrarContract.AssertUpdateDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordUpdateContext(connection, RegRuSamples.Domain, current, updated),
            Calls,
            Ct);
        await RegistrarContract.AssertDeleteDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordRemovalContext(connection, RegRuSamples.Domain, added),
            Calls,
            Ct);

        var records = harness.Server.Find(RegRuSamples.DomainName).Present().Records.Present();
        records.Should().Equal(new StubRecord("A", "www", "192.0.2.9", null));
    }

    /// <summary>Every read of a domain the account holds answers a value, or not supported where the interface allows it.</summary>
    [Fact]
    public async Task Reads_AnswerValues()
    {
        var harness = HarnessWithDomain();
        var whois = new RegistrarWhoisContext(RegRuSamples.Connection(), RegRuSamples.DomainName);

        await RegistrarContract.AssertReadsAnswerValuesAsync(harness.Plugin, RegRuSamples.DomainContext(), Ct);
        await RegistrarContract.AssertWhoisAnswersAsync(harness.Plugin, whois, Ct);
    }

    /// <summary>The optional reads the plugin implements answer values: the DNSSEC records, the list, the suggestions and the balance.</summary>
    [Fact]
    public async Task OptionalReads_AnswerValues()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertOptionalReadsAnswerValuesAsync(harness.Plugin, RegRuSamples.DomainContext(), Ct);
    }

    /// <summary>
    /// A domain the account does not hold is not found for every operation that can say so, and nothing throws.
    /// </summary>
    [Fact]
    public async Task UnknownDomain_IsNotFound()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertUnknownDomainIsNotFoundAsync(harness.Plugin, RegRuSamples.DomainContext("ghost.com"), Ct);
    }

    /// <summary>The connection test answers a connected result for an account REG.RU accepts.</summary>
    [Fact]
    public async Task TestConnection_Answers()
    {
        var harness = new RegRuHarness();
        var context = new RegistrarTestConnectionContext(RegRuSamples.Connection());

        var result = await RegistrarContract.AssertTestConnectionAnswersAsync(harness.Plugin, context, Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
    }
}
