using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// What each state of an incoming transfer at REG.RU means for the host: the transfer is still going, it needs another
/// authorization code, or it ended and will not complete.
/// </summary>
public static class RegRuTransfers
{
    /// <summary>Tells whether the transfer is going on, so the host keeps asking.</summary>
    /// <param name="state">Where the transfer stands.</param>
    /// <returns>
    /// <see langword="true"/> while the transfer waits for payment or confirmation or runs. A zone whose status REG.RU
    /// cannot tell is read as still going, because the domain shows in the account once the transfer ends.
    /// </returns>
    public static bool IsUnderway(RegRuTransferState state)
    {
        return state is RegRuTransferState.Pending
            or RegRuTransferState.PendingPayment
            or RegRuTransferState.PendingConfirmation
            or RegRuTransferState.NotAvailable;
    }

    /// <summary>Finds the reason a transfer will not complete.</summary>
    /// <param name="state">Where the transfer stands.</param>
    /// <returns>
    /// The reason when the transfer ended without the domain moving, or <see langword="null"/> for a transfer that is
    /// going on, finished or has a status the plugin does not know.
    /// </returns>
    public static RegistrarRefusalReason? FailureOf(RegRuTransferState state)
    {
        return state switch
        {
            RegRuTransferState.AuthCodeError => RegistrarRefusalReason.EppCodeInvalid,
            RegRuTransferState.ClientTransferProhibited or RegRuTransferState.TransferProhibited =>
                RegistrarRefusalReason.TransferNotAllowed,
            RegRuTransferState.TransferError => RegistrarRefusalReason.Other,
            _ => null,
        };
    }
}
