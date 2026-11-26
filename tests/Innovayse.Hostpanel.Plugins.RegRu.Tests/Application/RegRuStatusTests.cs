using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Application;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// The connection test and the status report: what the administrator learns about the saved account, and that the
/// answer never carries the login, the password or a word REG.RU wrote.
/// </summary>
public sealed class RegRuStatusTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>An account the stand-in accepts is connected, and the check reads nothing of the account.</summary>
    [Fact]
    public async Task TestConnection_OfAnAcceptedAccount_IsConnected()
    {
        var harness = new RegRuHarness();

        var result = await harness.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(RegRuSamples.Connection()), Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.Version.Should().BeNull();
        result.AccountCount.Should().BeNull();
        harness.Server.Requests.Select(request => request.Function).Should().Equal("nop");
    }

    /// <summary>An account that is not complete is not configured, and nothing is sent.</summary>
    /// <param name="username">The login.</param>
    /// <param name="password">The password.</param>
    [Theory]
    [InlineData(null, "secret")]
    [InlineData("reseller", null)]
    [InlineData("", "")]
    public async Task TestConnection_OfAnIncompleteAccount_IsNotConfigured(string? username, string? password)
    {
        var harness = new RegRuHarness();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(RegRuSamples.Account(username, password)),
            Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.NotConfigured);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>An address that is not https is not configured, because no password is sent to it.</summary>
    [Fact]
    public async Task TestConnection_OfAnAddressThatIsNotHttps_IsNotConfigured()
    {
        var harness = new RegRuHarness();
        var account = new RegistrarConnection(StubRegRuServer.Username, StubRegRuServer.Password, "http://api.reg.ru.test", null, false);

        var result = await harness.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(account), Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.NotConfigured);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A wrong password and an address that is not allowed are both a failed authentication.</summary>
    [Fact]
    public async Task TestConnection_OfARefusedLoginOrAddress_IsAuthenticationFailed()
    {
        var wrong = new RegRuHarness();
        var denied = new RegRuHarness();
        denied.Server.AddressAllowed = false;

        var wrongResult = await wrong.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(RegRuSamples.Account(StubRegRuServer.Username, "wrong-password-3")),
            Ct);
        var deniedResult = await denied.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(RegRuSamples.Connection()), Ct);

        wrongResult.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
        deniedResult.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
    }

    /// <summary>An account REG.RU blocked, or switched its API access off for, is a failed authentication with its own status.</summary>
    /// <param name="code">The error code of the answer.</param>
    [Theory]
    [InlineData("ACCESS_DENIED")]
    [InlineData("ACCOUNT_BLOCKED")]
    public async Task TheConnectionOfABlockedAccount_IsAuthenticationFailedWithItsOwnStatus(string code)
    {
        var tested = RegRuHarness.Saved(StubRegRuServer.Username, StubRegRuServer.Password, RegRuSamples.ApiUrl);
        tested.Server.Script("nop", StubReply.Ok($$"""{"result":"error","error_code":"{{code}}"}"""));
        var reported = RegRuHarness.Saved(StubRegRuServer.Username, StubRegRuServer.Password, RegRuSamples.ApiUrl);
        reported.Server.Script("nop", StubReply.Ok($$"""{"result":"error","error_code":"{{code}}"}"""));

        var result = await tested.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(RegRuSamples.Connection()), Ct);
        var report = await reported.Plugin.GetStatusAsync(Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
        report.Health.Should().Be(PluginHealth.Unavailable);
        report.Detail.Should().Be(RegRuStatusReports.AccountNotPermitted);
    }

    /// <summary>A service that is down, rate limiting or answering nonsense is unreachable, not a thrown failure.</summary>
    /// <param name="case">The case that is arranged.</param>
    [Theory]
    [InlineData("down")]
    [InlineData("server")]
    [InlineData("rate")]
    [InlineData("html")]
    public async Task TestConnection_OfAServiceThatCannotAnswer_IsUnreachable(string @case)
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "nop",
            @case switch
            {
                "down" => StubReply.Down(),
                "server" => StubReply.Json(HttpStatusCode.InternalServerError, "{}"),
                "rate" => StubReply.Ok("""{"result":"error","error_code":"IP_EXCEEDED_ALLOWED_CONNECTION_RATE"}"""),
                _ => StubReply.Html("<html>maintenance</html>"),
            });

        var result = await harness.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(RegRuSamples.Connection()), Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
    }

    /// <summary>The status reads the saved settings and says in a locale key what it found.</summary>
    [Fact]
    public async Task GetStatus_ReadsTheSavedSettingsAndNamesWhatItFound()
    {
        var accepted = RegRuHarness.Saved(StubRegRuServer.Username, StubRegRuServer.Password, RegRuSamples.ApiUrl);
        var wrong = RegRuHarness.Saved(StubRegRuServer.Username, "wrong-password-3", null);
        var missing = RegRuHarness.Saved(null, null, null);
        var plain = RegRuHarness.Saved(StubRegRuServer.Username, StubRegRuServer.Password, "http://insecure.example.test");
        var denied = RegRuHarness.Saved(StubRegRuServer.Username, StubRegRuServer.Password, RegRuSamples.ApiUrl);
        denied.Server.AddressAllowed = false;
        var down = RegRuHarness.Saved(StubRegRuServer.Username, StubRegRuServer.Password, RegRuSamples.ApiUrl);
        down.Server.Script("nop", StubReply.Down());

        var acceptedReport = await accepted.Plugin.GetStatusAsync(Ct);
        var wrongReport = await wrong.Plugin.GetStatusAsync(Ct);
        var missingReport = await missing.Plugin.GetStatusAsync(Ct);
        var plainReport = await plain.Plugin.GetStatusAsync(Ct);
        var deniedReport = await denied.Plugin.GetStatusAsync(Ct);
        var downReport = await down.Plugin.GetStatusAsync(Ct);

        acceptedReport.Health.Should().Be(PluginHealth.Healthy);
        acceptedReport.Detail.Should().Be(RegRuStatusReports.Connected);
        wrongReport.Detail.Should().Be(RegRuStatusReports.CredentialRefused);
        missingReport.Detail.Should().Be(RegRuStatusReports.NotConfigured);
        plainReport.Detail.Should().Be(RegRuStatusReports.NotConfigured);
        deniedReport.Detail.Should().Be(RegRuStatusReports.AddressNotAllowed);
        downReport.Detail.Should().Be(RegRuStatusReports.Unreachable);
        new[] { wrongReport, missingReport, plainReport, deniedReport, downReport }
            .Should().OnlyContain(report => report.Health == PluginHealth.Unavailable);
        acceptedReport.Detail.Should().NotContain(StubRegRuServer.Password).And.NotContain(StubRegRuServer.Username);
    }

    /// <summary>Every detail of a report is a key the manifest locales define, and nothing else.</summary>
    [Fact]
    public void StatusReports_AreKeysOfTheLocalesAndCoverEveryState()
    {
        var states = Enum.GetValues<Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums.RegRuConnectionState>();

        var details = states.Select(state => RegRuStatusReports.From(state).Detail).ToList();

        details.Should().OnlyHaveUniqueItems().And.OnlyContain(detail => detail != null && detail.StartsWith("status.", StringComparison.Ordinal));
        var unknown = () => RegRuStatusReports.From((Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums.RegRuConnectionState)99);
        unknown.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }
}
