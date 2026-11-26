using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// The transfers in: how each status of REG.RU keeps the host polling or ends the transfer with a reason, the
/// replacement of a wrong authorization code, and the cancelling of a transfer that has not completed.
/// </summary>
public sealed class RegRuTransferTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>A transfer that waits for payment or confirmation, runs, or cannot be followed keeps the host polling.</summary>
    /// <param name="status">The status word of REG.RU.</param>
    [Theory]
    [InlineData("pendingTransfer")]
    [InlineData("pendingPayment")]
    [InlineData("pendingConfirmation")]
    [InlineData("notAvailable")]
    public async Task CheckDomainActive_KeepsPollingWhileTheTransferWaitsOrRuns(string status)
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer("moving.com", status);

        var result = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext("moving.com"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value.Present().RequiresPolling.Should().BeTrue();
    }

    /// <summary>A transfer that ended without the domain moving is refused for the reason its status gives.</summary>
    /// <param name="status">The status word of REG.RU.</param>
    /// <param name="reason">The reason the host is told.</param>
    [Theory]
    [InlineData("authinfoError", RegistrarRefusalReason.EppCodeInvalid)]
    [InlineData("clientTransferProhibited", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("transferProhibited", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("transferError", RegistrarRefusalReason.Other)]
    public async Task CheckDomainActive_RefusesATransferThatEndedWithoutTheDomainMoving(
        string status,
        RegistrarRefusalReason reason)
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer("moving.com", status);

        var result = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext("moving.com"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(reason);
    }

    /// <summary>
    /// A domain REG.RU says it transferred already, and the account does not list, is not found: nothing is left to poll.
    /// </summary>
    [Fact]
    public async Task CheckDomainActive_OfATransferThatIsOverAndNotListed_IsNotFound()
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer("moving.com", "alreadyTransfered");

        var result = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext("moving.com"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A service that is suspended is a domain the account holds, so a registration that reached it is complete.</summary>
    [Fact]
    public async Task CheckDomainActive_OfASuspendedService_IsLive()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName).State = "S";

        var result = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext(), Ct);

        result.Value.Present().RequiresPolling.Should().BeFalse();
    }

    /// <summary>A service that was deleted, or whose domain moved to another registrar, is not the account's any more.</summary>
    /// <param name="state">The state letter of the service.</param>
    [Theory]
    [InlineData("D")]
    [InlineData("O")]
    public async Task CheckDomainActive_OfADeletedOrMovedService_IsNotFound(string state)
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName).State = state;

        var result = await harness.Plugin.CheckDomainActiveAsync(RegRuSamples.DomainContext(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>
    /// A repeat of a transfer whose code REG.RU found wrong replaces the code, buys nothing again and keeps the transfer
    /// polling; one more repeat is already applied. The code reaches no log line.
    /// </summary>
    [Fact]
    public async Task Transfer_WithAWrongCodeUnderWay_ReplacesTheCode()
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer(RegRuSamples.DomainName, "authinfoError");

        var mended = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);
        var repeated = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);

        mended.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        mended.Value.Present().RequiresPolling.Should().BeTrue();
        repeated.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Calls("domain/set_new_authinfo").Should().Be(1);
        harness.Server.Calls("domain/transfer").Should().Be(0);
        harness.Server.Purchases.Should().BeEmpty();
        var request = harness.Server.Requests.Single(entry => entry.Function == "domain/set_new_authinfo");
        request.Input.Present().Text("authinfo").Should().Be(RegRuSamples.AuthCode);
        harness.Log.Messages.Should().NotContain(message => message.Contains(RegRuSamples.AuthCode, StringComparison.Ordinal));
    }

    /// <summary>A new code that REG.RU turns down is refused as an invalid code.</summary>
    [Fact]
    public async Task Transfer_WhenTheNewCodeIsRefused_IsRefusedAsAnInvalidCode()
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer(RegRuSamples.DomainName, "authinfoError");
        harness.Server.Script(
            "domain/set_new_authinfo",
            StubReply.Ok("""{"result":"error","error_code":"INVALID_AUTHINFO","error_text":"Inadmissible chars"}"""));

        var result = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.EppCodeInvalid);
    }

    /// <summary>An authorization code REG.RU does not accept at the order is refused as an invalid code, and nothing is bought.</summary>
    [Fact]
    public async Task Transfer_WithACodeREGRUDoesNotAccept_IsRefusedAsAnInvalidCode()
    {
        var harness = new RegRuHarness();
        harness.Server.Script(
            "domain/transfer",
            StubReply.Ok("""{"result":"error","error_code":"AUTHINFO_NOT_FOUND","error_text":"Transfer secretkey not found"}"""));

        var result = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.EppCodeInvalid);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>The blocks of a transfer at the order are told apart: a domain too young, locked, or expired.</summary>
    /// <param name="code">The error code of the answer.</param>
    [Theory]
    [InlineData("DOMAIN_TOO_YOUNG")]
    [InlineData("DOMAIN_CLIENT_TRANSFER_PROHIBITED")]
    [InlineData("DOMAIN_TRANSFER_PROHIBITED_UNKNOWN")]
    [InlineData("DOMAIN_REGISTERED_VIA_DIRECTI")]
    [InlineData("DOMAIN_EXPIRED")]
    public async Task Transfer_ThatTheRegistrarBlocks_IsRefusedAsNotAllowed(string code)
    {
        var harness = new RegRuHarness();
        harness.Server.Script("domain/transfer", StubReply.Ok($$"""{"result":"error","error_code":"{{code}}"}"""));

        var result = await harness.Plugin.TransferAsync(RegRuSamples.Transfer(), Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.TransferNotAllowed);
    }

    /// <summary>
    /// A transfer under way is cancelled. A repeat finds no transfer, which REG.RU says of a cancelled transfer and of one
    /// that never was, so it is not found and no second cancel is sent.
    /// </summary>
    [Fact]
    public async Task CancelTransfer_CancelsTheTransferAndARepeatFindsNone()
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer(RegRuSamples.DomainName);

        var first = await harness.Plugin.CancelTransferAsync(RegRuSamples.DomainContext(), Ct);
        var second = await harness.Plugin.CancelTransferAsync(RegRuSamples.DomainContext(), Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.HasTransfer(RegRuSamples.DomainName).Should().BeFalse();
        harness.Server.Calls("domain/cancel_transfer").Should().Be(1);
        harness.Server.Requests.Single(entry => entry.Function == "domain/cancel_transfer").Input.Present()
            .Text("dname").Should().Be(RegRuSamples.DomainName);
    }

    /// <summary>A transfer that is already complete cannot be cancelled, and nothing is sent to cancel it.</summary>
    [Fact]
    public async Task CancelTransfer_OfADomainTheAccountHolds_IsRefusedAsNotAllowed()
    {
        var harness = new RegRuHarness();
        harness.Server.AddDomain(RegRuSamples.DomainName);

        var result = await harness.Plugin.CancelTransferAsync(RegRuSamples.DomainContext(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.TransferNotAllowed);
        harness.Server.Calls("domain/cancel_transfer").Should().Be(0);
    }

    /// <summary>A transfer REG.RU reports as done is not cancelled either.</summary>
    [Fact]
    public async Task CancelTransfer_OfATransferThatIsDone_IsRefusedAsNotAllowed()
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer(RegRuSamples.DomainName, "alreadyTransfered");

        var result = await harness.Plugin.CancelTransferAsync(RegRuSamples.DomainContext(), Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.TransferNotAllowed);
        harness.Server.Calls("domain/cancel_transfer").Should().Be(0);
    }

    /// <summary>The function REG.RU lists for partner accounts only refuses another account, which is access denied.</summary>
    [Fact]
    public async Task CancelTransfer_ForAnAccountThatIsNotAPartner_IsRefusedAsAccessDenied()
    {
        var harness = new RegRuHarness();
        harness.Server.StartTransfer(RegRuSamples.DomainName);
        harness.Server.CancelNeedsPartner = true;

        var result = await harness.Plugin.CancelTransferAsync(RegRuSamples.DomainContext(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.HasTransfer(RegRuSamples.DomainName).Should().BeTrue();
    }
}
