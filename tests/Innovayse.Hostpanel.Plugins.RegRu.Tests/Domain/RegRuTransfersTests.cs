using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>What each state of an incoming transfer at REG.RU means for the host.</summary>
public sealed class RegRuTransfersTests
{
    /// <summary>A transfer that waits or runs is underway, and a transfer that ended is not.</summary>
    /// <param name="state">Where the transfer stands.</param>
    /// <param name="underway">Whether the host keeps asking.</param>
    [Theory]
    [InlineData(RegRuTransferState.Pending, true)]
    [InlineData(RegRuTransferState.PendingPayment, true)]
    [InlineData(RegRuTransferState.PendingConfirmation, true)]
    [InlineData(RegRuTransferState.NotAvailable, true)]
    [InlineData(RegRuTransferState.AuthCodeError, false)]
    [InlineData(RegRuTransferState.ClientTransferProhibited, false)]
    [InlineData(RegRuTransferState.TransferProhibited, false)]
    [InlineData(RegRuTransferState.TransferError, false)]
    [InlineData(RegRuTransferState.AlreadyTransferred, false)]
    [InlineData(RegRuTransferState.Other, false)]
    public void IsUnderway_TellsAGoingTransferFromAnEndedOne(RegRuTransferState state, bool underway)
    {
        RegRuTransfers.IsUnderway(state).Should().Be(underway);
    }

    /// <summary>A transfer that failed has the reason its status gives; one that goes on or is over has none.</summary>
    /// <param name="state">Where the transfer stands.</param>
    /// <param name="reason">The reason, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(RegRuTransferState.AuthCodeError, RegistrarRefusalReason.EppCodeInvalid)]
    [InlineData(RegRuTransferState.ClientTransferProhibited, RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData(RegRuTransferState.TransferProhibited, RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData(RegRuTransferState.TransferError, RegistrarRefusalReason.Other)]
    [InlineData(RegRuTransferState.Pending, null)]
    [InlineData(RegRuTransferState.AlreadyTransferred, null)]
    [InlineData(RegRuTransferState.Other, null)]
    public void FailureOf_NamesTheReasonATransferFailed(RegRuTransferState state, RegistrarRefusalReason? reason)
    {
        RegRuTransfers.FailureOf(state).Should().Be(reason);
    }
}
