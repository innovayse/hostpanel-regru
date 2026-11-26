using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// The operations on a domain the account holds: nameservers, switches, contacts, WHOIS, the domain list and DNSSEC, and
/// the operations REG.RU does not have, which answer not supported without a request.
/// </summary>
public sealed class RegRuDomainTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>A delegation signer record of the tests. Invented.</summary>
    private static readonly RegistrarDsRecord Ds = new(12345, 13, 2, "49FD46E6C4B45C55D4AC69E9");

    /// <summary>Builds a harness whose account holds the sample international domain.</summary>
    /// <returns>The harness.</returns>
    private static RegRuHarness HarnessWithDomain()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName);
        return harness;
    }

    /// <summary>Builds a harness whose account holds the sample Russian zone domain.</summary>
    /// <returns>The harness.</returns>
    private static RegRuHarness HarnessWithRussianDomain()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.RussianDomainName);
        return harness;
    }

    /// <summary>The nameservers are written in order under the names REG.RU gives them, and a repeat is a success.</summary>
    [Fact]
    public async Task SetNameservers_WritesTheListInOrder()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarNameserversContext(
            RegRuSamples.Connection(),
            RegRuSamples.Domain,
            [" ns1.example.test ", "ns2.example.test"]);

        var first = await harness.Plugin.SetNameserversAsync(context, Ct);
        var second = await harness.Plugin.SetNameserversAsync(context, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Find(RegRuSamples.DomainName).Present().NameServers.Should().Equal("ns1.example.test", "ns2.example.test");
    }

    /// <summary>A list that is empty, too long or has a blank name is refused without a request.</summary>
    /// <param name="count">How many nameservers the list holds.</param>
    /// <param name="blank">Whether one of them is blank.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(5, false)]
    [InlineData(2, true)]
    public async Task SetNameservers_RefusesAListREGRUCannotTake(int count, bool blank)
    {
        var harness = HarnessWithDomain();
        var servers = Enumerable.Range(1, count).Select(index => $"ns{index}.example.test").ToList();
        if (blank)
        {
            servers[1] = " ";
        }

        var result = await harness.Plugin.SetNameserversAsync(
            new RegistrarNameserversContext(RegRuSamples.Connection(), RegRuSamples.Domain, servers),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A domain the account does not hold is not found for every change that names one.</summary>
    [Fact]
    public async Task Changes_OfAnUnknownDomain_AreNotFound()
    {
        var harness = new RegRuHarness();
        var domain = new RegistrarDomain("ghost.com", "ghost.com");

        var nameservers = await harness.Plugin.SetNameserversAsync(
            new RegistrarNameserversContext(RegRuSamples.Connection(), domain, ["ns1.example.test"]),
            Ct);
        var autoRenew = await harness.Plugin.SetAutoRenewAsync(RegRuSamples.Flag(true, domain), Ct);
        var contact = await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(RegRuSamples.Connection(), domain, RegRuSamples.Contact),
            Ct);

        nameservers.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        autoRenew.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        contact.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>The automatic renewal at REG.RU is switched on and off by the flag the host sends.</summary>
    [Fact]
    public async Task SetAutoRenew_SwitchesTheFlag()
    {
        var harness = HarnessWithDomain();

        var on = await harness.Plugin.SetAutoRenewAsync(RegRuSamples.Flag(true), Ct);
        var domain = harness.Server.Find(RegRuSamples.DomainName).Present();
        var onState = domain.AutoRenew;
        await harness.Plugin.SetAutoRenewAsync(RegRuSamples.Flag(false), Ct);

        on.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        onState.Should().BeTrue();
        domain.AutoRenew.Should().BeFalse();
    }

    /// <summary>WHOIS privacy is the private person flag of a Russian zone, and it switches on and off.</summary>
    [Fact]
    public async Task SetWhoisPrivacy_ForARussianZone_SwitchesThePrivatePersonFlag()
    {
        var harness = HarnessWithRussianDomain();

        var on = await harness.Plugin.SetWhoisPrivacyAsync(RegRuSamples.Flag(true, RegRuSamples.RussianDomain), Ct);
        var domain = harness.Server.Find(RegRuSamples.RussianDomainName).Present();
        var onState = domain.PrivatePerson;
        await harness.Plugin.SetWhoisPrivacyAsync(RegRuSamples.Flag(false, RegRuSamples.RussianDomain), Ct);

        on.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        onState.Should().BeTrue();
        domain.PrivatePerson.Should().BeFalse();
    }

    /// <summary>A zone without the switch answers not supported and sends nothing.</summary>
    [Fact]
    public async Task SetWhoisPrivacy_ForAnInternationalZone_IsNotSupported()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.SetWhoisPrivacyAsync(RegRuSamples.Flag(true), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        harness.Server.Calls("domain/update_private_person_flag").Should().Be(0);
    }

    /// <summary>
    /// REG.API 2 has no call for the authorization code, the registrar lock or the preparation of a transfer out, so each
    /// answers not supported and sends nothing.
    /// </summary>
    [Fact]
    public async Task OperationsREGRUDoesNotHave_AreNotSupportedAndSendNothing()
    {
        var harness = HarnessWithDomain();
        var context = RegRuSamples.DomainContext();

        var code = await harness.Plugin.GetEppCodeAsync(context, Ct);
        var locked = await harness.Plugin.SetRegistrarLockAsync(RegRuSamples.Flag(true), Ct);
        var outgoing = await harness.Plugin.InitiateOutgoingTransferAsync(context, Ct);

        code.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        locked.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        outgoing.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The registrant of an international domain is read back, and the company written for a person reads as none.</summary>
    [Fact]
    public async Task GetContact_ReadsTheRegistrantOfAnInternationalDomain()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.GetContactAsync(RegRuSamples.DomainContext(), Ct);

        var contact = result.Value.Present();
        contact.FirstName.Should().Be("Ani");
        contact.LastName.Should().Be("Hakobyan");
        contact.Organization.Should().BeNull("Private Person is what the plugin writes for a person, not an organisation");
        contact.Email.Should().Be(RegRuSamples.ContactEmail);
        contact.Address1.Should().Be("1 Main St");
        contact.PostalCode.Should().Be("0010");
        contact.Country.Should().Be("AM");
    }

    /// <summary>The holder of a Russian zone domain is read back as a person with the first and last word of the name.</summary>
    [Fact]
    public async Task GetContact_ReadsThePersonWhoHoldsARussianDomain()
    {
        var harness = HarnessWithRussianDomain();
        harness.Server.Find(RegRuSamples.RussianDomainName).Present().Details = new System.Text.Json.Nodes.JsonObject
        {
            ["person"] = "Ani A Hakobyan",
            ["e_mail"] = RegRuSamples.ContactEmail,
            ["phone"] = "+7 495 1234567",
            ["p_addr"] = "101000, Moscow, Main St 1",
            ["country"] = "RU",
        };

        var result = await harness.Plugin.GetContactAsync(RegRuSamples.DomainContext(RegRuSamples.RussianDomainName), Ct);

        var contact = result.Value.Present();
        contact.FirstName.Should().Be("Ani");
        contact.LastName.Should().Be("Hakobyan");
        contact.Email.Should().Be(RegRuSamples.ContactEmail);
        contact.Country.Should().Be("RU");
    }

    /// <summary>Details that hold neither shape of a holder cannot be read, so the plugin throws and invents nothing.</summary>
    [Fact]
    public async Task GetContact_WithDetailsOfNeitherShape_Throws()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(RegRuSamples.DomainName).Present().Details = new System.Text.Json.Nodes.JsonObject { ["descr"] = "x" };

        var act = () => harness.Plugin.GetContactAsync(RegRuSamples.DomainContext(), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableAnswer);
    }

    /// <summary>A change of the contacts of an international domain sends the four blocks.</summary>
    [Fact]
    public async Task SetContact_SendsTheFourBlocksOfAnInternationalZone()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarContactContext(RegRuSamples.Connection(), RegRuSamples.Domain, RegRuSamples.Contact)
        {
            RoleContacts = new RegistrarRoleContacts(null, null, RegRuSamples.Contact with { LastName = "Billing" }),
        };

        var result = await harness.Plugin.SetContactAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var contacts = harness.Server.Find(RegRuSamples.DomainName).Present().Contacts;
        contacts["o_last_name"].Should().Be("Hakobyan");
        contacts["b_last_name"].Should().Be("Billing");
        contacts["a_last_name"].Should().Be("Hakobyan");
    }

    /// <summary>A change of the contacts of a Russian zone domain sends the holder with its attributes.</summary>
    [Fact]
    public async Task SetContact_SendsTheHolderOfARussianZone()
    {
        var harness = HarnessWithRussianDomain();
        var context = new RegistrarContactContext(
            RegRuSamples.Connection(),
            RegRuSamples.RussianDomain,
            RegRuSamples.Contact with { Country = "RU" })
        {
            ExtendedAttributes = RegRuSamples.PersonAttributes,
        };

        var result = await harness.Plugin.SetContactAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Find(RegRuSamples.RussianDomainName).Present().Contacts["person_r"].Should().Be("Акопян Ани Арамовна");
    }

    /// <summary>A change of the contacts that is wrong is refused before any request.</summary>
    /// <param name="case">The case that is arranged.</param>
    /// <param name="reason">The reason it is refused with.</param>
    [Theory]
    [InlineData("incomplete", RegistrarRefusalReason.ContactInvalid)]
    [InlineData("attributes", RegistrarRefusalReason.Other)]
    public async Task SetContact_RefusesWhatIsWrongBeforeAnyRequest(string @case, RegistrarRefusalReason reason)
    {
        var harness = HarnessWithDomain();
        var context = @case == "incomplete"
            ? new RegistrarContactContext(
                RegRuSamples.Connection(),
                RegRuSamples.Domain,
                RegRuSamples.Contact with { Phone = string.Empty })
            : new RegistrarContactContext(RegRuSamples.Connection(), RegRuSamples.Domain, RegRuSamples.Contact)
            {
                ExtendedAttributes = RegRuSamples.PersonAttributes,
            };

        var result = await harness.Plugin.SetContactAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(reason);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The WHOIS answer names the registrar, the registrant and the dates.</summary>
    [Fact]
    public async Task GetWhois_ReadsTheDatesAndTheRegistrant()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.GetWhoisAsync(
            new RegistrarWhoisContext(RegRuSamples.Connection(), RegRuSamples.DomainName),
            Ct);

        var whois = result.Value.Present();
        whois.Registrar.Should().Be("REG.RU");
        whois.Registrant.Should().Be("Ani Hakobyan");
        whois.CreatedAt.Should().Be(new DateTimeOffset(2024, 3, 15, 0, 0, 0, TimeSpan.Zero));
        whois.ExpiresAt.Should().Be(new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero));
    }

    /// <summary>A domain listed without an expiry cannot give a WHOIS record, so the plugin throws.</summary>
    [Fact]
    public async Task GetWhois_WithoutAnExpiry_Throws()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(RegRuSamples.DomainName).Present().Expires = null;

        var act = () => harness.Plugin.GetWhoisAsync(
            new RegistrarWhoisContext(RegRuSamples.Connection(), RegRuSamples.DomainName),
            Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableWhois);
    }

    /// <summary>The domain list is one page with the name, the expiry and no next page.</summary>
    [Fact]
    public async Task ListDomains_AnswersOnePageWithNoNextCursor()
    {
        var harness = HarnessWithDomain();
        harness.Server.AddDomain("second.ru").Expires = null;

        var result = await harness.Plugin.ListDomainsAsync(new RegistrarDomainListContext(RegRuSamples.Connection(), null), Ct);

        var page = result.Value.Present();
        page.NextCursor.Should().BeNull();
        page.Domains.Select(listed => listed.Domain.Name).Should().Equal("example.com", "second.ru");
        page.Domains.Select(listed => listed.Domain.RegistrarRef).Should().Equal("example.com", "second.ru");
        page.Domains[0].ExpiresAt.Should().Be(new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero));
        page.Domains[1].ExpiresAt.Should().BeNull();
    }

    /// <summary>
    /// A service whose domain is not registered yet, a deleted one and one that moved to another registrar are not domains
    /// the account holds, so they are left out of the list; a suspended one is held and stays.
    /// </summary>
    [Fact]
    public async Task ListDomains_LeavesOutWhatTheAccountDoesNotHold()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain("live.com");
        harness.Server.AddDomain("suspended.com").State = "S";
        harness.Server.AddDomain("waiting.com").State = "N";
        harness.Server.AddDomain("deleted.com").State = "D";
        harness.Server.AddDomain("moved.com").State = "O";

        var result = await harness.Plugin.ListDomainsAsync(new RegistrarDomainListContext(RegRuSamples.Connection(), null), Ct);

        result.Value.Present().Domains.Select(listed => listed.Domain.Name).Should().Equal("live.com", "suspended.com");
    }

    /// <summary>A cursor the plugin never handed out is refused without a request.</summary>
    [Fact]
    public async Task ListDomains_WithACursor_IsRefused()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.ListDomainsAsync(new RegistrarDomainListContext(RegRuSamples.Connection(), "2"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A name in the Cyrillic zone is listed in its ASCII form, which is how the host stores it.</summary>
    [Fact]
    public async Task ListDomains_WritesNamesInTheirAsciiForm()
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "service/get_list",
            StubReply.Ok("""{"result":"success","answer":{"services":[{"dname":"пример.рф","state":"A","expiration_date":"2027-01-01"}]}}"""));

        var result = await harness.Plugin.ListDomainsAsync(new RegistrarDomainListContext(RegRuSamples.Connection(), null), Ct);

        result.Value.Present().Domains.Single().Domain.Name.Should().Be("xn--e1afmkfd.xn--p1ai");
    }

    /// <summary>An entry with no usable name stops the list, because it would hide a domain from an import.</summary>
    [Fact]
    public async Task ListDomains_WithAnEntryThatHasNoName_Throws()
    {
        var harness = new RegRuHarness();
        harness.Server.Script("service/get_list", StubReply.Ok("""{"result":"success","answer":{"services":[{"state":"A"}]}}"""));

        var act = () => harness.Plugin.ListDomainsAsync(new RegistrarDomainListContext(RegRuSamples.Connection(), null), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableList);
    }

    /// <summary>A domain with DNSSEC off has no records, and one with it on lists its delegation signer records.</summary>
    [Fact]
    public async Task GetDnssec_ReadsTheRecordsOfADomainWhereItIsOn()
    {
        var harness = HarnessWithDomain();
        var off = await harness.Plugin.GetDnssecAsync(RegRuSamples.DomainContext(), Ct);
        var domain = harness.Server.Find(RegRuSamples.DomainName).Present();
        domain.DnssecStatus = "enabled";
        domain.DsLines.Add(". IN DS 31456 5 2 EF1EA343 AD7B49AC");

        var on = await harness.Plugin.GetDnssecAsync(RegRuSamples.DomainContext(), Ct);

        off.Value.Present().Should().BeEmpty();
        on.Value.Present().Should().Equal(new RegistrarDsRecord(31456, 5, 2, "EF1EA343AD7B49AC"));
    }

    /// <summary>Keys that are being changed give no final set, and a record that cannot be read stops the read.</summary>
    [Fact]
    public async Task GetDnssec_WhileTheKeysChangeOrWithAnUnreadableRecord_Throws()
    {
        var harness = HarnessWithDomain();
        var domain = harness.Server.Find(RegRuSamples.DomainName).Present();

        domain.DnssecStatus = "updating";
        var updating = () => harness.Plugin.GetDnssecAsync(RegRuSamples.DomainContext(), Ct);
        (await updating.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>()).Which.Kind
            .Should().Be(RegRuUnexpectedKind.DnssecInProgress);

        domain.DnssecStatus = "enabled";
        domain.DsLines.Add("not a record");
        var unreadable = () => harness.Plugin.GetDnssecAsync(RegRuSamples.DomainContext(), Ct);
        (await unreadable.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>()).Which.Kind
            .Should().Be(RegRuUnexpectedKind.UnreadableDnssec);
    }

    /// <summary>
    /// The set is passed to the parent zone of a domain that does not use the nameservers of REG.RU, and a repeat of the
    /// same set is already applied.
    /// </summary>
    [Fact]
    public async Task SetDnssec_PassesTheKeysToTheParentZoneAndARepeatIsAlreadyApplied()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(RegRuSamples.DomainName).Present().UsesRegRuNameservers = false;
        var context = new RegistrarDnssecContext(RegRuSamples.Connection(), RegRuSamples.Domain, [Ds]);

        var first = await harness.Plugin.SetDnssecAsync(context, Ct);
        var second = await harness.Plugin.SetDnssecAsync(context, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Calls("dnssec/add_keys").Should().Be(1);
        harness.Server.Find(RegRuSamples.DomainName).Present().DsLines.Should()
            .Equal("example.com. IN DS 12345 13 2 49FD46E6C4B45C55D4AC69E9");
    }

    /// <summary>An empty set turns DNSSEC off, and a domain that has it off already answers already applied.</summary>
    [Fact]
    public async Task SetDnssec_WithAnEmptySet_TurnsItOff()
    {
        var harness = HarnessWithDomain();
        var domain = harness.Server.Find(RegRuSamples.DomainName).Present();
        domain.DnssecStatus = "enabled";
        domain.DsLines.Add(". IN DS 31456 5 2 EF1EA343AD7B49AC");
        var context = new RegistrarDnssecContext(RegRuSamples.Connection(), RegRuSamples.Domain, []);

        var first = await harness.Plugin.SetDnssecAsync(context, Ct);
        var second = await harness.Plugin.SetDnssecAsync(context, Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        domain.DnssecStatus.Should().Be("disabled");
    }

    /// <summary>
    /// A domain on the nameservers of REG.RU has its keys managed there, so a set cannot be written, and a record that
    /// cannot be sent is refused without a request.
    /// </summary>
    [Fact]
    public async Task SetDnssec_RefusesWhatCannotBeWritten()
    {
        var harness = HarnessWithDomain();
        var onRegRu = new RegistrarDnssecContext(RegRuSamples.Connection(), RegRuSamples.Domain, [Ds]);
        var broken = new RegistrarDnssecContext(RegRuSamples.Connection(), RegRuSamples.Domain, [Ds with { Digest = "xyz" }]);

        var managed = await harness.Plugin.SetDnssecAsync(onRegRu, Ct);
        var requests = harness.Server.Requests.Count;
        var refused = await harness.Plugin.SetDnssecAsync(broken, Ct);

        managed.Outcome.Should().Be(PanelOperationOutcome.Refused);
        managed.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        refused.Outcome.Should().Be(PanelOperationOutcome.Refused);
        harness.Server.Requests.Should().HaveCount(requests);
    }
}
