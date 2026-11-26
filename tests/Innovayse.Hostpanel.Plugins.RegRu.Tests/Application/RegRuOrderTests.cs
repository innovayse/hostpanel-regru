using System.Net;
using System.Net.Mime;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// The operations that sell domains: availability, registration, transfer, renewal and the check on a domain that is
/// not live yet. Each runs the real plugin against the stand-in REG.RU, which keeps the state a call leaves.
/// </summary>
public sealed class RegRuOrderTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>The expiry the host holds for the sample domain before a renewal.</summary>
    private static readonly DateTimeOffset HeldExpiry = new(2027, 3, 15, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The answer of <c>service/get_info</c> for a domain the account does not hold.</summary>
    private const string NotHeld =
        """{"result":"success","answer":{"services":[{"dname":"example.com","result":"error","error_code":"DOMAIN_NOT_FOUND"}]}}""";

    /// <summary>The answer of <c>service/get_info</c> for a domain the account holds.</summary>
    private const string Held =
        """{"result":"success","answer":{"services":[{"dname":"example.com","result":"success","state":"A","creation_date":"2024-03-15","expiration_date":"2027-03-15"}]}}""";

    /// <summary>Builds a harness whose account holds the sample domain.</summary>
    /// <returns>The harness.</returns>
    private static RegRuHarness HarnessWithDomain()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName);
        return harness;
    }

    /// <summary>Finds the last request of a function.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="function">The function.</param>
    /// <returns>The request.</returns>
    private static RecordedRequest Last(RegRuHarness harness, string function)
    {
        return harness.Server.Requests.Last(request => request.Function == function);
    }

    /// <summary>A name that is free is available, and one that is taken says it is registered.</summary>
    [Fact]
    public async Task CheckAvailability_ReportsFreeAndRegisteredNames()
    {
        var harness = HarnessWithDomain();

        var free = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), "fresh-name.com"),
            Ct);
        var taken = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), RegRuSamples.DomainName),
            Ct);

        free.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        free.Value.Present().IsAvailable.Should().BeTrue();
        taken.Value.Present().IsAvailable.Should().BeFalse();
        taken.Value.Present().Reason.Should().Be(RegistrarAvailabilityReason.Registered);
    }

    /// <summary>
    /// A premium name is reported as not available with the reason premium and the price REG.RU states in roubles, written
    /// to the host as <c>RUB</c>, because the plugin never orders one.
    /// </summary>
    [Fact]
    public async Task CheckAvailability_ReportsAPremiumNameWithItsPrice()
    {
        var harness = new RegRuHarness();

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), "premium.com"),
            Ct);

        result.Value.Present().IsAvailable.Should().BeFalse();
        result.Value.Present().Reason.Should().Be(RegistrarAvailabilityReason.Premium);
        result.Value.Present().PremiumPrice.Should().Be(new RegistrarPremiumPrice("RUB", 60000m, 600m));
    }

    /// <summary>A premium name whose price REG.RU does not state is reported as premium with no price.</summary>
    [Fact]
    public async Task CheckAvailability_ReportsAPremiumNameWithNoPriceWhenNoneIsStated()
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "domain/check",
            StubReply.Ok("""{"result":"success","answer":{"domains":[{"dname":"premium.com","result":"Available","is_premium":"1"}]}}"""));

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), "premium.com"),
            Ct);

        result.Value.Present().Reason.Should().Be(RegistrarAvailabilityReason.Premium);
        result.Value.Present().PremiumPrice.Should().BeNull();
    }

    /// <summary>
    /// The codes of an availability check tell apart a reserved name, a zone REG.RU does not sell and a name that breaks
    /// the rules of its zone.
    /// </summary>
    /// <param name="name">The name the stand-in answers for.</param>
    /// <param name="reason">The reason the host is told.</param>
    [Theory]
    [InlineData("reserved.com", RegistrarAvailabilityReason.Reserved)]
    [InlineData("anything.zzz", RegistrarAvailabilityReason.TldNotSupported)]
    [InlineData("short.com", RegistrarAvailabilityReason.InvalidName)]
    public async Task CheckAvailability_TellsReservedFromUnsoldFromInvalid(string name, RegistrarAvailabilityReason reason)
    {
        var harness = new RegRuHarness();

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), name),
            Ct);

        result.Value.Present().IsAvailable.Should().BeFalse();
        result.Value.Present().Reason.Should().Be(reason);
    }

    /// <summary>
    /// A check that REG.RU could not run (the registry cannot be reached, or REG.RU is busy) throws, so the host never
    /// reads an unknown name as taken.
    /// </summary>
    [Fact]
    public async Task CheckAvailability_WhenTheRegistryCannotBeReached_Throws()
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "domain/check",
            StubReply.Ok("""{"result":"success","answer":{"domains":[{"dname":"fresh.com","result":"error","error_code":"CONNECTION_FAILED"}]}}"""));

        var act = () => harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), "fresh.com"),
            Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnavailableException>();
        thrown.Which.Kind.Should().Be(RegRuUnavailableKind.ServerError);
    }

    /// <summary>A name REG.RU does not accept says so, and a text that is no name is refused without a request.</summary>
    [Fact]
    public async Task CheckAvailability_ReportsAnInvalidNameAndRefusesNonsense()
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "domain/check",
            StubReply.Ok("""{"result":"success","answer":{"domains":[{"dname":"fresh.zzz","result":"error","error_code":"INVALID_DOMAIN_NAME"}]}}"""));

        var invalid = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), "fresh.zzz"),
            Ct);
        var nonsense = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), "nodots"),
            Ct);

        invalid.Value.Present().Reason.Should().Be(RegistrarAvailabilityReason.InvalidName);
        nonsense.Outcome.Should().Be(PanelOperationOutcome.Refused);
        nonsense.Reason.Should().Be(RegistrarRefusalReason.TldNotSupported);
        harness.Server.Calls("domain/check").Should().Be(1);
    }

    /// <summary>
    /// The registry data of a zone that asks for it travels in the contacts of the order, next to the four roles, and a
    /// registration that lacks it is refused as an incomplete contact before anything is sent.
    /// </summary>
    [Fact]
    public async Task Register_ForAZoneWithRegistryData_SendsItInTheContacts()
    {
        var harness = new RegRuHarness();
        var context = RegRuSamples.Register() with { DomainName = "fresh.us" };
        var complete = context with
        {
            ExtendedAttributes = new Dictionary<string, string>
            {
                ["RselnexusAppPurpose"] = "P3",
                ["RselnexusCategory"] = "C11",
            },
        };

        var incomplete = await harness.Plugin.RegisterAsync(context with { ExtendedAttributes = new Dictionary<string, string> { ["RselnexusAppPurpose"] = "P3" } }, Ct);
        var registered = await harness.Plugin.RegisterAsync(complete, Ct);

        incomplete.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        registered.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var input = Last(harness, "domain/create").Input.Present();
        input.Text("contacts", "RselnexusAppPurpose").Should().Be("P3");
        input.Text("contacts", "RselnexusCategory").Should().Be("C11");
        input.Text("contacts", "o_first_name").Should().Be("Ani");
        harness.Server.Calls("domain/create").Should().Be(1);
    }

    /// <summary>
    /// A registration sends the form REG.RU documents: the login and the password, the formats, the term, the nameservers
    /// and the four contact blocks of an international zone, with a company for a person.
    /// </summary>
    [Fact]
    public async Task Register_SendsTheDocumentedForm()
    {
        var harness = new RegRuHarness();

        var result = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value.Present().RegistrarRef.Should().Be(RegRuSamples.DomainName);
        result.Value.Present().RequiresPolling.Should().BeTrue();
        result.Value.Present().ExpiresAt.Should().BeNull();
        var request = Last(harness, "domain/create");
        request.Method.Should().Be("POST");
        request.ContentType.Should().Be(MediaTypeNames.Application.FormUrlEncoded);
        request.Form["username"].Should().Be(StubRegRuServer.Username);
        request.Form["password"].Should().Be(StubRegRuServer.Password);
        request.Form["input_format"].Should().Be("json");
        request.Form["output_format"].Should().Be("json");
        var input = request.Input.Present();
        input.Text("domain_name").Should().Be("example.com");
        input.Number("period").Should().Be(1);
        input.Text("nss", "ns0").Should().Be("ns1.example.test");
        input.Text("nss", "ns1").Should().Be("ns2.example.test");
        foreach (var prefix in new[] { "o", "a", "t", "b" })
        {
            input.Text("contacts", $"{prefix}_company").Should().Be("Private Person");
            input.Text("contacts", $"{prefix}_first_name").Should().Be("Ani");
            input.Text("contacts", $"{prefix}_country_code").Should().Be("AM");
        }

        input.Text("contacts", "o_addr").Should().Be("1 Main St");
        input.Has("pay_type").Should().BeFalse("the plugin never asks REG.RU to open a bill for later");
        input.Has("ok_if_no_money").Should().BeFalse();
    }

    /// <summary>
    /// A registration with no nameservers is delegated to the nameservers of REG.RU, which its international zones need,
    /// and nameservers the host names are sent as they are.
    /// </summary>
    [Fact]
    public async Task Register_WithoutNameservers_UsesThoseOfRegRu()
    {
        var harness = new RegRuHarness();

        await harness.Plugin.RegisterAsync(RegRuSamples.Register() with { Nameservers = [] }, Ct);

        var input = Last(harness, "domain/create").Input.Present();
        input.Text("nss", "ns0").Should().Be("ns1.reg.ru");
        input.Text("nss", "ns1").Should().Be("ns2.reg.ru");
    }

    /// <summary>The contacts of the other roles are sent in their own blocks, and an organisation is its own company.</summary>
    [Fact]
    public async Task Register_SendsTheContactsOfTheOtherRoles()
    {
        var harness = new RegRuHarness();
        var context = RegRuSamples.Register() with
        {
            Contact = RegRuSamples.Contact with { Organization = "Example LLC" },
            RoleContacts = new RegistrarRoleContacts(null, RegRuSamples.Contact with { FirstName = "Tech" }, null),
        };

        await harness.Plugin.RegisterAsync(context, Ct);

        var contacts = Last(harness, "domain/create").Input.Present()["contacts"].Present();
        contacts.Text("o_company").Should().Be("Example LLC");
        contacts.Text("t_first_name").Should().Be("Tech");
        contacts.Text("a_first_name").Should().Be("Ani", "a role without a contact takes the registrant");
    }

    /// <summary>Repeating a registration answers already applied with the same reference and buys the domain once.</summary>
    [Fact]
    public async Task Register_Repeated_AnswersAlreadyAppliedAndBuysOnce()
    {
        var harness = new RegRuHarness();

        var first = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);
        var second = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        second.Value.Present().RegistrarRef.Should().Be(first.Value.Present().RegistrarRef);
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>A domain that is registered but not live yet keeps the order polling.</summary>
    [Fact]
    public async Task Register_Repeated_WhileTheDomainIsNotLive_KeepsPolling()
    {
        var harness = new RegRuHarness();
        harness.Server.NewDomainState = "N";

        await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);
        var second = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        second.Value.Present().RequiresPolling.Should().BeTrue();
    }

    /// <summary>Everything that can be judged without a request is refused before any is sent.</summary>
    /// <param name="case">The case that is arranged.</param>
    /// <param name="reason">The reason the registration is refused with.</param>
    [Theory]
    [InlineData("years", RegistrarRefusalReason.Other)]
    [InlineData("attributes", RegistrarRefusalReason.Other)]
    [InlineData("privacy", RegistrarRefusalReason.Other)]
    [InlineData("contact", RegistrarRefusalReason.ContactInvalid)]
    [InlineData("roles", RegistrarRefusalReason.ContactInvalid)]
    [InlineData("nameservers", RegistrarRefusalReason.NameserverInvalid)]
    [InlineData("name", RegistrarRefusalReason.TldNotSupported)]
    public async Task Register_RefusesWhatIsWrongBeforeAnyRequest(string @case, RegistrarRefusalReason reason)
    {
        var harness = new RegRuHarness();
        var valid = RegRuSamples.Register();
        var context = @case switch
        {
            "years" => valid with { Years = 0 },
            "attributes" => valid with { ExtendedAttributes = RegRuSamples.PersonAttributes },
            "privacy" => RegRuSamples.Register(privacy: true),
            "contact" => valid with { Contact = RegRuSamples.Contact with { Email = " " } },
            "roles" => valid with { RoleContacts = new RegistrarRoleContacts(RegRuSamples.Contact with { Phone = string.Empty }, null, null) },
            "nameservers" => valid with { Nameservers = ["a.test", "b.test", "c.test", "d.test", "e.test"] },
            _ => valid with { DomainName = "nodots" },
        };

        var result = await harness.Plugin.RegisterAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(reason);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The answers of REG.RU that settle a refusal are told apart, and none of them is a success.</summary>
    /// <param name="code">The error code of the answer.</param>
    /// <param name="reason">The reason the plugin gives.</param>
    [Theory]
    [InlineData("INVALID_CONTACTS", RegistrarRefusalReason.ContactInvalid)]
    [InlineData("INVALID_DOMAIN_NAME", RegistrarRefusalReason.TldNotSupported)]
    [InlineData("DOMAIN_ALREADY_EXISTS", RegistrarRefusalReason.DomainUnavailable)]
    [InlineData("INVALID_NSS", RegistrarRefusalReason.NameserverInvalid)]
    [InlineData("PARAMETER_INCORRECT", RegistrarRefusalReason.Other)]
    [InlineData("SOME_NEW_CODE", RegistrarRefusalReason.Other)]
    [InlineData("NOT_ENOUGH_MONEY", RegistrarRefusalReason.InsufficientFunds)]
    [InlineData("DOMAIN_BAD_NAME", RegistrarRefusalReason.DomainUnavailable)]
    [InlineData("DOMAIN_STOP_LIST", RegistrarRefusalReason.DomainUnavailable)]
    [InlineData("DOMAIN_INVALID_LENGTH", RegistrarRefusalReason.DomainUnavailable)]
    [InlineData("HAVE_MIXED_CODETABLES", RegistrarRefusalReason.DomainUnavailable)]
    [InlineData("TLD_DISABLED", RegistrarRefusalReason.TldNotSupported)]
    [InlineData("DOMAIN_BAD_TLD", RegistrarRefusalReason.TldNotSupported)]
    [InlineData("UNAVAILABLE_DOMAIN_ZONE", RegistrarRefusalReason.TldNotSupported)]
    [InlineData("PERSON_IS_NOT_COUNTRY_RESIDENT", RegistrarRefusalReason.ContactInvalid)]
    [InlineData("DOMAIN_PROTECTION", RegistrarRefusalReason.AccessDenied)]
    [InlineData("NOT_ALLOWED_ORDER_BY_API", RegistrarRefusalReason.AccessDenied)]
    [InlineData("DOMAIN_IS_NOT_VERIFIED", RegistrarRefusalReason.AccessDenied)]
    public async Task Register_Refused_GivesTheReasonOfTheCode(string code, RegistrarRefusalReason reason)
    {
        var harness = new RegRuHarness();
        harness.Server.Script("domain/create", StubReply.Ok($$"""{"result":"error","error_code":"{{code}}","error_text":"example.com"}"""));

        var result = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(reason);
    }

    /// <summary>
    /// A refusal can be an earlier attempt of the same order whose answer was lost, so the account is read again: when
    /// it holds the domain the order counts as placed.
    /// </summary>
    [Fact]
    public async Task Register_RefusedButHeldAfterwards_CountsAsPlaced()
    {
        var harness = new RegRuHarness();
        harness.Server.Script("service/get_info", StubReply.Ok(NotHeld), StubReply.Ok(Held));
        harness.Server.Script(
            "domain/create",
            StubReply.Ok("""{"result":"error","error_code":"DOMAIN_ALREADY_EXISTS"}"""));

        var result = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value.Present().ExpiresAt.Should().Be(HeldExpiry);
        result.Value.Present().RequiresPolling.Should().BeFalse();
        harness.Server.Calls("service/get_info").Should().Be(2);
    }

    /// <summary>An answer to a registration that names no bill proves nothing, so the plugin throws and the host retries.</summary>
    [Fact]
    public async Task Register_WithAnAnswerThatProvesNoPurchase_Throws()
    {
        var harness = new RegRuHarness();
        harness.Server.Script("domain/create", StubReply.Ok("""{"result":"success","answer":{"dname":"example.com"}}"""));

        var act = () => harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.NoProofOfPurchase);
    }

    /// <summary>A person registering a domain of a Russian zone sends the Russian holder fields with the attributes.</summary>
    [Fact]
    public async Task RegisterRussian_SendsTheHolderOfARussianZone()
    {
        var harness = new RegRuHarness();

        var result = await harness.Plugin.RegisterAsync(RegRuSamples.RegisterRussian(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var contacts = Last(harness, "domain/create").Input.Present()["contacts"].Present();
        contacts.Text("person").Should().Be("Ani Hakobyan");
        contacts.Text("person_r").Should().Be("Акопян Ани Арамовна");
        contacts.Text("passport").Should().NotBeNullOrEmpty();
        contacts.Text("birth_date").Should().Be("07.11.1980");
        contacts.Text("p_addr").Should().Be("0010, Yerevan, 1 Main St");
        contacts.Text("p_addr_city").Should().Be("Yerevan");
        contacts.Text("e_mail").Should().Be(RegRuSamples.ContactEmail);
        contacts.Text("country").Should().Be("RU");
        contacts.Has("o_company").Should().BeFalse("a Russian zone has no ICANN roles");
    }

    /// <summary>A Russian zone without the details of its holder is refused as an incomplete contact, before any request.</summary>
    [Fact]
    public async Task RegisterRussian_WithoutTheAttributes_IsRefusedAsAnIncompleteContact()
    {
        var harness = new RegRuHarness();
        var context = RegRuSamples.RegisterRussian() with { ExtendedAttributes = new Dictionary<string, string>() };

        var result = await harness.Plugin.RegisterAsync(context, Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>WHOIS privacy on a Russian zone is set after the purchase, and a repeat finds the domain and keeps it.</summary>
    [Fact]
    public async Task RegisterRussian_WithPrivacy_SetsThePrivatePersonFlagAfterThePurchase()
    {
        var harness = new RegRuHarness();

        await harness.Plugin.RegisterAsync(RegRuSamples.RegisterRussian(privacy: true), Ct);
        var again = await harness.Plugin.RegisterAsync(RegRuSamples.RegisterRussian(privacy: true), Ct);

        harness.Server.Find("example.ru").Present().PrivatePerson.Should().BeTrue();
        again.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Purchases.Should().ContainSingle();
        Last(harness, "domain/update_private_person_flag").Input.Present().Number("private_person_flag").Should().Be(1);
    }

    /// <summary>The automatic renewal at REG.RU is switched on only when the registration asks for it.</summary>
    [Fact]
    public async Task Register_SwitchesTheAutomaticRenewalOnOnlyWhenAsked()
    {
        var plain = new RegRuHarness();
        var asked = new RegRuHarness();

        await plain.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);
        await asked.Plugin.RegisterAsync(RegRuSamples.Register(autoRenew: true), Ct);

        plain.Server.Calls("service/set_autorenew_flag").Should().Be(0);
        asked.Server.Find(RegRuSamples.DomainName).Present().AutoRenew.Should().BeTrue();
    }

    /// <summary>
    /// A switch that REG.RU does not take throws, so the host repeats the call, and the repeat finds the domain, buys
    /// nothing and sets the switch.
    /// </summary>
    [Fact]
    public async Task Register_WhenASwitchIsNotTaken_ThrowsAndTheRepeatCompletesIt()
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "service/set_autorenew_flag",
            StubReply.Ok("""{"result":"error","error_code":"DOMAIN_NOT_FOUND"}"""));

        var act = () => harness.Plugin.RegisterAsync(RegRuSamples.Register(autoRenew: true), Ct);
        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        var repeat = await harness.Plugin.RegisterAsync(RegRuSamples.Register(autoRenew: true), Ct);

        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.SettingsNotApplied);
        repeat.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Purchases.Should().ContainSingle();
        harness.Server.Find(RegRuSamples.DomainName).Present().AutoRenew.Should().BeTrue();
    }

    /// <summary>A transfer sends the authorization code and keeps polling; a repeat finds the transfer under way.</summary>
    [Fact]
    public async Task Transfer_SendsTheCodeAndARepeatFindsTheTransferUnderWay()
    {
        var harness = new RegRuHarness();

        var first = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);
        var second = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        first.Value.Present().RequiresPolling.Should().BeTrue();
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        second.Value.Present().RequiresPolling.Should().BeTrue();
        second.Value.Present().RegistrarRef.Should().Be(first.Value.Present().RegistrarRef);
        harness.Server.Purchases.Should().ContainSingle();
        Last(harness, "domain/transfer").Input.Present().Text("authinfo").Should().Be(RegRuSamples.AuthCode);
    }

    /// <summary>A transfer that is refused for what is wrong with it never reaches REG.RU.</summary>
    /// <param name="case">The case that is arranged.</param>
    /// <param name="reason">The reason the transfer is refused with.</param>
    [Theory]
    [InlineData("code", RegistrarRefusalReason.EppCodeInvalid)]
    [InlineData("privacy", RegistrarRefusalReason.Other)]
    [InlineData("contact", RegistrarRefusalReason.ContactInvalid)]
    [InlineData("years", RegistrarRefusalReason.Other)]
    public async Task Transfer_RefusesWhatIsWrongBeforeAnyRequest(string @case, RegistrarRefusalReason reason)
    {
        var harness = new RegRuHarness();
        var valid = RegRuSamples.Transfer();
        var context = @case switch
        {
            "code" => valid with { EppCode = " " },
            "privacy" => valid with { WhoisPrivacy = true },
            "contact" => valid with { Contact = RegRuSamples.Contact with { City = string.Empty } },
            _ => valid with { Years = 0 },
        };

        var result = await harness.Plugin.TransferAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(reason);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A transfer REG.RU does not allow for the state of the domain is refused as not allowed.</summary>
    [Fact]
    public async Task Transfer_RefusedByTheStateOfTheDomain_IsRefusedAsNotAllowed()
    {
        var harness = new RegRuHarness();
        harness.Server.Script("domain/transfer", StubReply.Ok("""{"result":"error","error_code":"NOT_TRANSFERED_DOMAIN_STATUS"}"""));

        var result = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.TransferNotAllowed);
    }

    /// <summary>
    /// A transfer of a name that REG.RU knows nowhere is answered as not found, which is a transfer that is not allowed, and
    /// the same answer to a registration is a refusal nobody named.
    /// </summary>
    [Fact]
    public async Task Order_AnsweredAsNotFound_IsRefused()
    {
        var harness = new RegRuHarness();
        harness.Server.Script("domain/transfer", StubReply.Ok("""{"result":"error","error_code":"DOMAIN_NOT_FOUND"}"""));
        harness.Server.Script("domain/create", StubReply.Ok("""{"result":"error","error_code":"DOMAIN_NOT_FOUND"}"""));

        var transfer = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);
        var register = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        transfer.Outcome.Should().Be(PanelOperationOutcome.Refused);
        transfer.Reason.Should().Be(RegistrarRefusalReason.TransferNotAllowed);
        register.Outcome.Should().Be(PanelOperationOutcome.Refused);
        register.Reason.Should().Be(RegistrarRefusalReason.Other);
    }

    /// <summary>A renewal moves the expiry once, and a repeat that carries the expiry the host held is already applied.</summary>
    [Fact]
    public async Task Renew_RenewsOnceAndARepeatIsAlreadyApplied()
    {
        var harness = HarnessWithDomain();

        var first = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, HeldExpiry), Ct);
        var second = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, HeldExpiry), Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        first.Value.Present().ExpiresAt.Should().BeNull("the answer states no expiry, so the host extends the one it holds");
        first.Value.Present().RequiresPolling.Should().BeFalse();
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        second.Value.Present().ExpiresAt.Should().Be(new DateTimeOffset(2028, 3, 15, 0, 0, 0, TimeSpan.Zero));
        harness.Server.Purchases.Should().ContainSingle();
        harness.Server.Find(RegRuSamples.DomainName).Present().Expires.Should().Be(new DateTime(2028, 3, 15, 0, 0, 0, DateTimeKind.Utc));
        Last(harness, "service/renew").Input.Present().Number("period").Should().Be(1);
    }

    /// <summary>
    /// The expiry the host held is compared as a calendar day, because REG.RU lists days: a host that holds a moment later
    /// that day still recognises the renewal.
    /// </summary>
    [Fact]
    public async Task Renew_ComparesTheExpiryAsCalendarDays()
    {
        var harness = HarnessWithDomain();
        var held = new DateTimeOffset(2027, 3, 15, 13, 45, 0, TimeSpan.Zero);

        await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, held), Ct);
        var repeat = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, held), Ct);

        repeat.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>A domain the account does not hold is not found, and a term below one year is refused.</summary>
    [Fact]
    public async Task Renew_AnUnknownDomainIsNotFoundAndATermBelowOneIsRefused()
    {
        var harness = new RegRuHarness();

        var unknown = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, null), Ct);
        var term = await harness.Plugin.RenewAsync(RegRuSamples.Renew(0, null), Ct);

        unknown.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        term.Outcome.Should().Be(PanelOperationOutcome.Refused);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>
    /// When the host holds an expiry and the account lists the domain without one, the two cannot be compared, so nothing
    /// is bought.
    /// </summary>
    [Fact]
    public async Task Renew_WhenTheListHasNoExpiry_BuysNothing()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(RegRuSamples.DomainName).Present().Expires = null;

        var result = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, HeldExpiry), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>A renewal that REG.RU only opened a bill for, because the balance is too small, is a refusal for funds.</summary>
    [Fact]
    public async Task Renew_WithAnUnpaidBill_IsRefusedForInsufficientFunds()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(
            "service/renew",
            StubReply.Ok("""{"result":"success","answer":{"status":"only_bill_created","services":[{"dname":"example.com","result":"success"}]}}"""));

        var result = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, HeldExpiry), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.InsufficientFunds);
    }

    /// <summary>A renewal with a status that proves nothing, neither paid nor a bill, throws.</summary>
    [Fact]
    public async Task Renew_WithAStatusThatProvesNothing_Throws()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(
            "service/renew",
            StubReply.Ok("""{"result":"success","answer":{"status":"something_else","services":[{"dname":"example.com","result":"success"}]}}"""));

        var act = () => harness.Plugin.RenewAsync(RegRuSamples.Renew(1, HeldExpiry), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.NoProofOfPurchase);
    }

    /// <summary>A balance that is too small is a refusal for funds on a registration, a transfer and a renewal, and nothing is bought.</summary>
    [Fact]
    public async Task AnOrderTheBalanceCannotPay_IsRefusedForInsufficientFunds()
    {
        var harness = HarnessWithDomain();
        harness.Server.Balance = 0m;

        var registered = await harness.Plugin.RegisterAsync(RegRuSamples.Register() with { DomainName = "fresh.com" }, Ct);
        var transferred = await harness.Plugin.TransferAsync(RegRuSamples.Transfer() with { DomainName = "moving.com" }, Ct);
        var renewed = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, HeldExpiry), Ct);

        registered.Reason.Should().Be(RegistrarRefusalReason.InsufficientFunds);
        transferred.Reason.Should().Be(RegistrarRefusalReason.InsufficientFunds);
        renewed.Reason.Should().Be(RegistrarRefusalReason.InsufficientFunds);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>A refusal of a renewal that the expiry shows went through is the earlier attempt, so it is done.</summary>
    [Fact]
    public async Task Renew_RefusedButTheExpiryMoved_IsAlreadyApplied()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script("service/get_info", StubReply.Ok(Held), StubReply.Ok(Held.Replace("2027-03-15", "2028-03-15")));
        harness.Server.Script("service/renew", StubReply.Ok("""{"result":"error","error_code":"SOME_NEW_CODE"}"""));

        var result = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, HeldExpiry), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>A refusal of a renewal that left the expiry alone is a refusal.</summary>
    [Fact]
    public async Task Renew_RefusedAndTheExpiryUnchanged_IsRefused()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script("service/renew", StubReply.Ok("""{"result":"error","error_code":"SOME_NEW_CODE"}"""));

        var result = await harness.Plugin.RenewAsync(RegRuSamples.Renew(1, HeldExpiry), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
    }

    /// <summary>A domain that is listed and active is live; one in another state keeps the order polling.</summary>
    [Fact]
    public async Task CheckDomainActive_ReadsTheStateOfTheService()
    {
        var harness = HarnessWithDomain();
        var live = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext(), Ct);
        harness.Server.Find(RegRuSamples.DomainName).Present().State = "N";

        var pending = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext(), Ct);

        live.Value.Present().RequiresPolling.Should().BeFalse();
        live.Value.Present().ExpiresAt.Should().Be(HeldExpiry);
        pending.Value.Present().RequiresPolling.Should().BeTrue();
    }

    /// <summary>A transfer that is under way is polled, and a name nobody holds or moves is not found.</summary>
    [Fact]
    public async Task CheckDomainActive_FollowsATransferUnderWayAndKnowsNothingOfOtherNames()
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer("moving.com");

        var moving = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext("moving.com"), Ct);
        var ghost = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext("ghost.com"), Ct);

        moving.Value.Present().RequiresPolling.Should().BeTrue();
        ghost.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A transport that answers a status other than 200 settles nothing, so the plugin throws.</summary>
    [Fact]
    public async Task Register_WhenTheServiceAnswersAnUnknownStatus_Throws()
    {
        var harness = RegRuHarness.Over(ScriptedHandler.Always(HttpStatusCode.NotFound, "{}"));

        var act = () => harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.UnexpectedStatus);
    }
}
