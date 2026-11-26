namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>
/// Where an incoming transfer stands at REG.RU, as the status words of <c>domain/get_transfer_status</c> say it. The
/// values start at 1 and 0 is not valid.
/// </summary>
public enum RegRuTransferState
{
    /// <summary>The transfer was requested and is under way (<c>pendingTransfer</c>).</summary>
    Pending = 1,

    /// <summary>A status word the plugin does not know.</summary>
    Other = 2,

    /// <summary>The bill of the transfer waits for payment and the transfer has not started (<c>pendingPayment</c>).</summary>
    PendingPayment = 3,

    /// <summary>The transfer waits for a confirmation (<c>pendingConfirmation</c>).</summary>
    PendingConfirmation = 4,

    /// <summary>The authorization code is wrong and a right one is needed (<c>authinfoError</c>).</summary>
    AuthCodeError = 5,

    /// <summary>The current registrar blocked the transfer (<c>clientTransferProhibited</c>).</summary>
    ClientTransferProhibited = 6,

    /// <summary>The status of the domain at the registry blocks the transfer (<c>transferProhibited</c>).</summary>
    TransferProhibited = 7,

    /// <summary>The transfer failed for another reason (<c>transferError</c>).</summary>
    TransferError = 8,

    /// <summary>The domain was transferred already (<c>alreadyTransfered</c>).</summary>
    AlreadyTransferred = 9,

    /// <summary>REG.RU cannot tell the status of the zone, which is then read through WHOIS (<c>notAvailable</c>).</summary>
    NotAvailable = 10,
}
