using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// How an operation meets the account and the service: a refused login or address is an access denied refusal, an
/// account that is not complete sends nothing, and a failure whose result is not known is thrown so the host retries.
/// </summary>
public sealed class RegRuAccessTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>A wrong password is an access denied refusal for a purchase and for a read, and nothing was bought.</summary>
    [Fact]
    public async Task AWrongPassword_IsRefusedAsAccessDenied()
    {
        var harness = new RegRuHarness();
        var account = RegRuSamples.Account(StubRegRuServer.Username, "wrong-password-3");
        var register = RegRuSamples.Register() with { Connection = account };

        var registered = await harness.Plugin.RegisterAsync(register, CancellationToken.None);
        var availability = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(account, RegRuSamples.DomainName),
            Ct);

        registered.Outcome.Should().Be(PanelOperationOutcome.Refused);
        registered.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        availability.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>An address that is not on the allow list of the account is an access denied refusal.</summary>
    [Fact]
    public async Task AnAddressThatIsNotAllowed_IsRefusedAsAccessDenied()
    {
        var harness = new RegRuHarness();
        harness.Server.AddressAllowed = false;

        var result = await harness.Plugin.GetDnsRecordsAsync(RegRuSamples.DomainContext(), Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>
    /// An account REG.RU knows but does not let use the call (blocked, purchases off, a partner call, identification
    /// missing) is refused as access denied, and nothing is bought.
    /// </summary>
    /// <param name="code">The error code of the answer.</param>
    [Theory]
    [InlineData("ACCESS_DENIED")]
    [InlineData("ACCOUNT_BLOCKED")]
    [InlineData("PURCHASES_DISABLED")]
    [InlineData("RESELLER_AUTH_FAILED")]
    [InlineData("ESIA_IDENTIFICATION_REQUIRED")]
    public async Task AnAccountThatMayNotUseTheCall_IsRefusedAsAccessDenied(string code)
    {
        var harness = new RegRuHarness();
        harness.Server.Script("domain/create", StubReply.Ok($$"""{"result":"error","error_code":"{{code}}"}"""));

        var result = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>
    /// A call REG.RU cannot take for now (another operation on the domain is not finished, or a billing connection is
    /// open) is thrown, so the host repeats it.
    /// </summary>
    /// <param name="code">The error code of the answer.</param>
    [Theory]
    [InlineData("DOMAIN_ORDER_LOCKED")]
    [InlineData("BILLING_LOCK")]
    [InlineData("SERVICE_UNAVAILABLE")]
    public async Task ACallThatCannotBeTakenForNow_IsThrown(string code)
    {
        var harness = new RegRuHarness();
        harness.Server.Script("domain/create", StubReply.Ok($$"""{"result":"error","error_code":"{{code}}"}"""));

        var act = () => harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        await act.Should().ThrowExactlyAsync<RegRuUnavailableException>();
    }

    /// <summary>An item of a batch that fails for a reason that leaves its result unknown is thrown, like a failed call.</summary>
    [Fact]
    public async Task AnItemThatCannotBeTakenForNow_IsThrown()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName);
        harness.Server.Script(
            "domain/update_nss",
            StubReply.Ok("""{"result":"success","answer":{"domains":[{"dname":"example.com","result":"error","error_code":"DOMAIN_ORDER_LOCKED"}]}}"""));
        var context = new RegistrarNameserversContext(
            RegRuSamples.Connection(),
            RegRuSamples.Domain,
            ["ns1.example.test", "ns2.example.test"]);

        var act = () => harness.Plugin.SetNameserversAsync(context, Ct);

        await act.Should().ThrowExactlyAsync<RegRuUnavailableException>();
    }

    /// <summary>An account with no login or password, or with an address that is not https, sends nothing.</summary>
    [Fact]
    public async Task AnIncompleteAccount_SendsNothing()
    {
        var harness = new RegRuHarness();
        var noLogin = RegRuSamples.Account(null, StubRegRuServer.Password);
        var plain = new RegistrarConnection(StubRegRuServer.Username, StubRegRuServer.Password, "http://api.example.test", null, false);

        var first = await harness.Plugin.SetAutoRenewAsync(new RegistrarFlagContext(noLogin, RegRuSamples.Domain, true), Ct);
        var second = await harness.Plugin.RenewAsync(new RegistrarRenewContext(plain, RegRuSamples.Domain, 1, null), Ct);

        first.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        second.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
        harness.Log.Messages.Should().NotBeEmpty();
    }

    /// <summary>A rate limit, by its code or by its status, is thrown so the host retries.</summary>
    /// <param name="case">The case that is arranged.</param>
    [Theory]
    [InlineData("ip")]
    [InlineData("account")]
    [InlineData("status")]
    public async Task ARateLimit_IsThrown(string @case)
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "domain/check",
            @case switch
            {
                "ip" => StubReply.Ok("""{"result":"error","error_code":"IP_EXCEEDED_ALLOWED_CONNECTION_RATE"}"""),
                "account" => StubReply.Ok("""{"result":"error","error_code":"ACCOUNT_EXCEEDED_ALLOWED_CONNECTION_RATE"}"""),
                _ => StubReply.Json(HttpStatusCode.TooManyRequests, "{}"),
            });

        var act = () => harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(RegRuSamples.Connection(), RegRuSamples.DomainName),
            Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnavailableException>();
        thrown.Which.Kind.Should().Be(RegRuUnavailableKind.RateLimited);
    }

    /// <summary>An internal error, by its code or its status, is thrown, because whether the call took effect is not known.</summary>
    /// <param name="case">The case that is arranged.</param>
    [Theory]
    [InlineData("code")]
    [InlineData("status")]
    public async Task AnInternalError_IsThrown(string @case)
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "domain/create",
            @case == "code"
                ? StubReply.Ok("""{"result":"error","error_code":"INTERNAL_API_ERROR","error_text":"Внутренняя ошибка example.com"}""")
                : StubReply.Json(HttpStatusCode.BadGateway, "{}"));

        var act = () => harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnavailableException>();
        thrown.Which.Kind.Should().Be(RegRuUnavailableKind.ServerError);
        thrown.Which.Message.Should().NotContain("example.com");
    }

    /// <summary>A service that is down, or answers a page that is not the API, is thrown, never read as a refusal.</summary>
    [Fact]
    public async Task ADownServiceOrAMaintenancePage_IsThrown()
    {
        var down = new RegRuHarness();
        down.Server.Script("service/renew", StubReply.Down());
        var page = new RegRuHarness();
        page.Server.AddDomain(RegRuSamples.DomainName);
        page.Server.Script("service/get_info", StubReply.Html("<html>maintenance</html>"));

        var unreachable = () => down.Plugin.RenewAsync(RegRuSamples.Renew(1, null), Ct);
        var notApi = () => page.Plugin.RenewAsync(RegRuSamples.Renew(1, null), Ct);

        down.Server.AddDomain(RegRuSamples.DomainName);
        (await unreachable.Should().ThrowExactlyAsync<RegRuUnavailableException>()).Which.Kind
            .Should().Be(RegRuUnavailableKind.Unreachable);
        (await notApi.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>()).Which.Kind
            .Should().Be(RegRuUnexpectedKind.NotApi);
    }

    /// <summary>
    /// The password never appears in a result, an exception message or a log line, nor does the text REG.RU writes about
    /// a domain or a contact, nor the authorization code or a contact detail.
    /// </summary>
    [Fact]
    public async Task Secrets_NeverAppearInAResultAnExceptionOrTheLog()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName);
        harness.Server.Script("service/renew", StubReply.Json(HttpStatusCode.InternalServerError, "{}"));
        var wrong = RegRuSamples.Account(StubRegRuServer.Username, "wrong-password-3");

        var registered = await harness.Plugin.RegisterAsync(RegRuSamples.Register(), Ct);
        var transferred = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);
        var read = await harness.Plugin.GetContactAsync(RegRuSamples.DomainContext(), Ct);
        var refused = await harness.Plugin.CheckAvailabilityAsync(new RegistrarAvailabilityContext(wrong, RegRuSamples.DomainName), Ct);
        var failed = await Record.ExceptionAsync(() => harness.Plugin.RenewAsync(RegRuSamples.Renew(1, null), Ct));
        harness.Server.Script("domain/create", StubReply.Ok("""{"result":"error","error_code":"DOMAIN_ALREADY_EXISTS","error_text":"Problem with example.am for stub@example.test"}"""));
        var declined = await harness.Plugin.RegisterAsync(RegRuSamples.Register() with { DomainName = "other.com" }, Ct);

        string?[] secrets =
        [
            StubRegRuServer.Password,
            StubRegRuServer.Username,
            "wrong-password-3",
            RegRuSamples.AuthCode,
            RegRuSamples.ContactEmail,
        ];
        object[] printed = [RegRuSamples.Register(), RegRuSamples.Transfer(), registered, transferred, read, refused, declined];
        foreach (var value in printed)
        {
            RegistrarContract.AssertHidesSecrets(value, secrets);
        }

        failed.Should().BeOfType<RegRuUnavailableException>();
        RegistrarContract.AssertHidesSecrets(failed.Present(), secrets);
        harness.Log.Messages.Should().NotBeEmpty();
        harness.Log.Messages.Should().NotContain(message => secrets.Any(secret => Contains(message, secret)));
        harness.Log.Messages.Should().NotContain(message => Contains(message, RegRuSamples.DomainName));
        harness.Log.Messages.Should().NotContain(message => Contains(message, "example.am") || Contains(message, "stub@example.test"));
    }

    /// <summary>Tells whether a log line contains a value.</summary>
    /// <param name="message">The log line.</param>
    /// <param name="value">The value to look for, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the line contains the value.</returns>
    private static bool Contains(string message, string? value)
    {
        return value is not null && message.Contains(value, StringComparison.Ordinal);
    }
}
