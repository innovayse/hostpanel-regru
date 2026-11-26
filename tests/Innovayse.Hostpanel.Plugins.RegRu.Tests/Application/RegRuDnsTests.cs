using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// The DNS operations. REG.RU has a call for one record, so a change reads the zone first, sends its steps in one
/// request and a repeat ends in the same state.
/// </summary>
public sealed class RegRuDnsTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>Builds a harness whose account holds the sample domain with one A record on <c>www</c>.</summary>
    /// <returns>The harness.</returns>
    private static RegRuHarness HarnessWithZone()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName).Records = [new StubRecord("A", "www", "192.0.2.1", null)];
        return harness;
    }

    /// <summary>Reads the records the stand-in holds for the sample domain.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The records.</returns>
    private static List<StubRecord> Zone(RegRuHarness harness)
    {
        return harness.Server.Find(RegRuSamples.DomainName).Present().Records.Present();
    }

    /// <summary>The zone is read with the time to live of the whole zone, which every record shares.</summary>
    [Fact]
    public async Task GetDnsRecords_ListsTheRecordsWithTheTtlOfTheZone()
    {
        var harness = HarnessWithZone();
        var zone = harness.Server.Find(RegRuSamples.DomainName).Present();
        zone.Records = [new StubRecord("A", "www", "192.0.2.1", null), new StubRecord("MX", "@", "mail.example.test", 10),
            new StubRecord("SPF", "@", "v=spf1", null)];

        var result = await harness.Plugin.GetDnsRecordsAsync(RegRuSamples.DomainContext(), Ct);

        var records = result.Value.Present();
        records.Should().HaveCount(2, "a type the host has no value for is not listed");
        records[0].Should().Be(new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 86400, null));
        records[1].Priority.Should().Be(10);
        records[1].Type.Should().Be(RegistrarDnsRecordType.Mx);
    }

    /// <summary>A domain the account does not hold is not found for every DNS operation.</summary>
    [Fact]
    public async Task EveryOperation_OnAnUnknownDomain_IsNotFound()
    {
        var harness = new RegRuHarness();
        var domain = new RegistrarDomain("ghost.com", "ghost.com");
        var record = RegRuSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");

        var read = await harness.Plugin.GetDnsRecordsAsync(new RegistrarDomainContext(RegRuSamples.Connection(), domain), Ct);
        var add = await harness.Plugin.AddDnsRecordAsync(new RegistrarDnsRecordContext(RegRuSamples.Connection(), domain, record), Ct);
        var update = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(RegRuSamples.Connection(), domain, record, record with { Value = "192.0.2.2" }),
            Ct);
        var delete = await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(RegRuSamples.Connection(), domain, record),
            Ct);

        read.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        add.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        update.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        delete.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>Every type the host knows is added with the step REG.RU names for it and read back the same.</summary>
    [Fact]
    public async Task AddDnsRecord_EveryTypeIsAddedWithItsOwnStep()
    {
        var harness = HarnessWithZone();
        var records = new[]
        {
            RegRuSamples.Record(RegistrarDnsRecordType.Aaaa, "www", "2001:db8::1"),
            RegRuSamples.Record(RegistrarDnsRecordType.Cname, "blog", "www.example.com."),
            RegRuSamples.Record(RegistrarDnsRecordType.Mx, "@", "mail.example.test", 10),
            RegRuSamples.Record(RegistrarDnsRecordType.Txt, "@", "v=spf1 -all"),
            RegRuSamples.Record(RegistrarDnsRecordType.Ns, "sub", "ns.example.test"),
            RegRuSamples.Record(RegistrarDnsRecordType.Srv, "_sip._udp", "5 5060 sip.example.test", 10),
            RegRuSamples.Record(RegistrarDnsRecordType.Caa, "@", "0 issue \"letsencrypt.org\""),
        };

        foreach (var record in records)
        {
            var result = await harness.Plugin.AddDnsRecordAsync(
                new RegistrarDnsRecordContext(RegRuSamples.Connection(), RegRuSamples.Domain, record),
                Ct);
            result.Outcome.Should().Be(PanelOperationOutcome.Succeeded, record.Type.ToString());
        }

        var actions = harness.Server.Requests
            .Where(request => request.Function == "zone/update_records")
            .Select(request => request.Input.Present()["action_list"].Present()[0].Text("action"))
            .ToList();
        actions.Should().Equal("add_aaaa", "add_cname", "add_mx", "add_txt", "add_ns", "add_srv", "add_caa");
        var read = await harness.Plugin.GetDnsRecordsAsync(RegRuSamples.DomainContext(), Ct);
        read.Value.Present().Select(record => record.Type).Should().Contain(
            [RegistrarDnsRecordType.Srv, RegistrarDnsRecordType.Caa, RegistrarDnsRecordType.Mx]);
        var step = harness.Server.Requests
            .Where(request => request.Function == "zone/update_records")
            .Select(request => request.Input.Present()["action_list"].Present()[0].Present())
            .Single(candidate => candidate.Text("action") == "add_srv");
        step.Text("service").Should().Be("_sip._udp");
        step.Number("weight").Should().Be(5);
        step.Number("port").Should().Be(5060);
        step.Text("target").Should().Be("sip.example.test");
        step.Number("priority").Should().Be(10);
    }

    /// <summary>A record the zone already holds is already applied, and nothing is sent to change it.</summary>
    [Fact]
    public async Task AddDnsRecord_OfARecordThatIsThere_IsAlreadyApplied()
    {
        var harness = HarnessWithZone();
        var record = RegRuSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1") with { Ttl = 600 };

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(RegRuSamples.Connection(), RegRuSamples.Domain, record),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Calls("zone/update_records").Should().Be(0);
    }

    /// <summary>A record that is not complete is refused without a request.</summary>
    /// <param name="type">The type.</param>
    /// <param name="value">The value.</param>
    /// <param name="priority">The priority.</param>
    [Theory]
    [InlineData(RegistrarDnsRecordType.A, "", null)]
    [InlineData(RegistrarDnsRecordType.Mx, "mail.example.test", null)]
    [InlineData(RegistrarDnsRecordType.Srv, "sip.example.test", 10)]
    [InlineData(RegistrarDnsRecordType.Caa, "issue letsencrypt.org", null)]
    public async Task AddDnsRecord_OfAnIncompleteRecord_IsRefused(RegistrarDnsRecordType type, string value, int? priority)
    {
        var harness = HarnessWithZone();

        var result = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(RegRuSamples.Connection(), RegRuSamples.Domain, RegRuSamples.Record(type, "@", value, priority)),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.DnsRecordInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A change removes the current record and adds the updated one in a single request, and a repeat is applied.</summary>
    [Fact]
    public async Task UpdateDnsRecord_RemovesAndAddsInOneRequestAndARepeatIsAlreadyApplied()
    {
        var harness = HarnessWithZone();
        var current = RegRuSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var updated = current with { Value = "192.0.2.9" };
        var context = new RegistrarDnsRecordUpdateContext(RegRuSamples.Connection(), RegRuSamples.Domain, current, updated);

        var first = await harness.Plugin.UpdateDnsRecordAsync(context, Ct);
        var second = await harness.Plugin.UpdateDnsRecordAsync(context, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Calls("zone/update_records").Should().Be(1);
        var steps = harness.Server.Requests.Single(request => request.Function == "zone/update_records").Input.Present()["action_list"].Present();
        steps[0].Text("action").Should().Be("remove_record");
        steps[0].Text("content").Should().Be("192.0.2.1");
        steps[0].Text("record_type").Should().Be("A");
        steps[1].Text("action").Should().Be("add_alias");
        Zone(harness).Should().Equal(new StubRecord("A", "www", "192.0.2.9", null));
    }

    /// <summary>A change of only the time to live changes nothing, because REG.RU keeps one value for the zone.</summary>
    [Fact]
    public async Task UpdateDnsRecord_OfOnlyTheTtl_IsAlreadyApplied()
    {
        var harness = HarnessWithZone();
        var current = RegRuSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(RegRuSamples.Connection(), RegRuSamples.Domain, current, current with { Ttl = 600 }),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Calls("zone/update_records").Should().Be(0);
    }

    /// <summary>A record that is in the zone neither as the current nor as the updated record is not found.</summary>
    [Fact]
    public async Task UpdateDnsRecord_OfARecordThatIsNotThere_IsNotFound()
    {
        var harness = HarnessWithZone();
        var current = RegRuSamples.Record(RegistrarDnsRecordType.A, "mail", "192.0.2.5");

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(RegRuSamples.Connection(), RegRuSamples.Domain, current, current with { Value = "192.0.2.6" }),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A removal names the record by its type and content, and a repeat finds it gone.</summary>
    [Fact]
    public async Task DeleteDnsRecord_RemovesTheRecordAndARepeatIsAlreadyApplied()
    {
        var harness = HarnessWithZone();
        var context = new RegistrarDnsRecordRemovalContext(
            RegRuSamples.Connection(),
            RegRuSamples.Domain,
            RegRuSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"));

        var first = await harness.Plugin.DeleteDnsRecordAsync(context, Ct);
        var second = await harness.Plugin.DeleteDnsRecordAsync(context, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        Zone(harness).Should().BeEmpty();
    }

    /// <summary>A removal of a record with a priority sends the priority, so the right MX record goes.</summary>
    [Fact]
    public async Task DeleteDnsRecord_OfAnMxRecord_SendsThePriority()
    {
        var harness = HarnessWithZone();
        Zone(harness).AddRange([new StubRecord("MX", "@", "mail.example.test", 10), new StubRecord("MX", "@", "mail.example.test", 20)]);

        await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(
                RegRuSamples.Connection(),
                RegRuSamples.Domain,
                RegRuSamples.Record(RegistrarDnsRecordType.Mx, "@", "mail.example.test", 20)),
            Ct);

        Zone(harness).Should().Contain(new StubRecord("MX", "@", "mail.example.test", 10));
        Zone(harness).Should().NotContain(new StubRecord("MX", "@", "mail.example.test", 20));
    }

    /// <summary>A domain whose zone REG.RU does not host is a refusal, not a pretence that the zone is empty.</summary>
    [Fact]
    public async Task Operations_OnADomainWithoutAHostedZone_AreRefused()
    {
        var harness = HarnessWithZone();
        harness.Server.Find(RegRuSamples.DomainName).Present().Records = null;

        var read = await harness.Plugin.GetDnsRecordsAsync(RegRuSamples.DomainContext(), Ct);
        var add = await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(
                RegRuSamples.Connection(),
                RegRuSamples.Domain,
                RegRuSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1")),
            Ct);

        read.Outcome.Should().Be(PanelOperationOutcome.Refused);
        add.Outcome.Should().Be(PanelOperationOutcome.Refused);
    }

    /// <summary>A record of a known type that cannot be read stops the read, because a change would not know what is there.</summary>
    [Fact]
    public async Task GetDnsRecords_WithAnUnreadableRecord_Throws()
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "zone/get_resource_records",
            StubReply.Ok("""{"result":"success","answer":{"domains":[{"dname":"example.com","result":"success","rrs":[{"rectype":"MX","subname":"@","content":"mail.example.test"}]}]}}"""));

        var act = () => harness.Plugin.GetDnsRecordsAsync(RegRuSamples.DomainContext(), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableZone);
    }
}
