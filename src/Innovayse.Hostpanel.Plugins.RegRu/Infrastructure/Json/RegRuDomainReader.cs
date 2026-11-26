using System.Text.Json;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// Reads what REG.RU says about a domain: whether a name is free, the entry of the account for a domain, the whole list
/// and the state of a transfer. A name or a date that cannot be read is absent or an error, never invented.
/// </summary>
internal static class RegRuDomainReader
{
    /// <summary>Reads the answer to <c>domain/check</c>.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <param name="domain">The name that was asked about.</param>
    /// <returns>What REG.RU says about the name.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The answer holds no item for the name.</exception>
    public static RegRuAvailability ReadAvailability(JsonElement answer, RegRuDomainName domain)
    {
        var items = RegRuJson.ReadArray(answer, RegRuMembers.Domains);
        var matching = items.Where(candidate => Names(candidate, domain)).ToList();
        var item = matching.Count == 1 ? matching[0] : Only(items);

        var code = RegRuJson.ReadString(item, RegRuMembers.ErrorCode);
        if (!string.IsNullOrEmpty(code))
        {
            return new RegRuAvailability(RegRuErrors.AvailabilityFor(code));
        }

        if (RegRuJson.ReadString(item, RegRuMembers.Result) != RegRuMembers.Available)
        {
            return new RegRuAvailability(RegRuAvailabilityState.Unavailable);
        }

        return RegRuJson.ReadFlag(item, RegRuMembers.IsPremium) == true
            ? new RegRuAvailability(RegRuAvailabilityState.Premium, ReadPremium(item))
            : new RegRuAvailability(RegRuAvailabilityState.Available);
    }

    /// <summary>Reads the answer to <c>service/get_info</c> for one domain.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>
    /// The domain, or <see langword="null"/> when the account does not hold it: REG.RU does not know it, or its service
    /// was deleted or the domain moved to another registrar.
    /// </returns>
    /// <exception cref="RegRuUnexpectedReplyException">The item fails for a reason that says nothing about holding the domain.</exception>
    public static RegRuDomain? ReadHeld(JsonElement answer)
    {
        var item = RegRuItems.Single(answer, RegRuMembers.Services);
        switch (RegRuItems.OutcomeOf(item))
        {
            case RegRuOutcome.Accepted:
                var entry = ReadEntry(item);
                return entry.State is RegRuServiceState.Deleted or RegRuServiceState.Transferred ? null : entry;
            case RegRuOutcome.NotFound or RegRuOutcome.InvalidName:
                return null;
            default:
                throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
        }
    }

    /// <summary>Reads the answer to <c>service/get_list</c>.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>
    /// Every service the list holds, in the order REG.RU lists them, whatever its state: the caller keeps the ones it
    /// wants.
    /// </returns>
    /// <exception cref="RegRuUnexpectedReplyException">An entry has no usable name.</exception>
    public static IReadOnlyList<RegRuDomain> ReadList(JsonElement answer)
    {
        return [.. RegRuJson.ReadArray(answer, RegRuMembers.Services).Select(ReadEntry)];
    }

    /// <summary>Reads the answer to <c>domain/get_transfer_status</c> for one domain.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>
    /// The state, or <see langword="null"/> when REG.RU knows no transfer of the name for the account.
    /// </returns>
    public static RegRuTransferState? ReadTransfer(JsonElement answer)
    {
        var item = RegRuItems.Single(answer, RegRuMembers.Domains);
        if (RegRuItems.OutcomeOf(item) != RegRuOutcome.Accepted)
        {
            return null;
        }

        return RegRuJson.ReadString(item, RegRuMembers.Status) switch
        {
            RegRuMembers.PendingTransfer => RegRuTransferState.Pending,
            RegRuMembers.PendingPayment => RegRuTransferState.PendingPayment,
            RegRuMembers.PendingConfirmation => RegRuTransferState.PendingConfirmation,
            RegRuMembers.AuthCodeError => RegRuTransferState.AuthCodeError,
            RegRuMembers.ClientTransferProhibited => RegRuTransferState.ClientTransferProhibited,
            RegRuMembers.TransferProhibited => RegRuTransferState.TransferProhibited,
            RegRuMembers.TransferError => RegRuTransferState.TransferError,
            RegRuMembers.AlreadyTransferred => RegRuTransferState.AlreadyTransferred,
            RegRuMembers.TransferNotAvailable => RegRuTransferState.NotAvailable,
            _ => RegRuTransferState.Other,
        };
    }

    /// <summary>Reads one entry of the services of the account.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The domain.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The entry has no usable name.</exception>
    private static RegRuDomain ReadEntry(JsonElement entry)
    {
        var name = RegRuDomainName.Normalize(RegRuJson.ReadString(entry, RegRuMembers.Dname))
            ?? throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableList);
        var state = RegRuJson.ReadString(entry, RegRuMembers.State) switch
        {
            RegRuMembers.InactiveState => RegRuServiceState.Inactive,
            RegRuMembers.ActiveState => RegRuServiceState.Active,
            RegRuMembers.SuspendedState => RegRuServiceState.Suspended,
            RegRuMembers.DeletedState => RegRuServiceState.Deleted,
            RegRuMembers.TransferredState => RegRuServiceState.Transferred,
            _ => RegRuServiceState.Unknown,
        };
        return new RegRuDomain(
            name,
            state,
            RegRuDate.Parse(RegRuJson.ReadString(entry, RegRuMembers.CreationDate)),
            RegRuDate.Parse(RegRuJson.ReadString(entry, RegRuMembers.ExpirationDate)));
    }

    /// <summary>Reads the price of a premium name from the item of the availability check.</summary>
    /// <param name="item">The item of the name.</param>
    /// <returns>The price, or <see langword="null"/> when REG.RU states none the plugin can read.</returns>
    private static RegRuPremiumQuote? ReadPremium(JsonElement item)
    {
        return RegRuJson.ReadDecimal(item, RegRuMembers.Price) is { } register && register >= decimal.Zero
            ? new RegRuPremiumQuote(
                RegRuMoney.ToIso(RegRuJson.ReadString(item, RegRuMembers.Currency)),
                register,
                RegRuJson.ReadDecimal(item, RegRuMembers.RenewPrice))
            : null;
    }

    /// <summary>Tells whether an item of a batch answers for a name.</summary>
    /// <param name="item">The item.</param>
    /// <param name="domain">The name.</param>
    /// <returns><see langword="true"/> when the item names the same domain.</returns>
    private static bool Names(JsonElement item, RegRuDomainName domain)
    {
        return RegRuDomainName.Normalize(RegRuJson.ReadString(item, RegRuMembers.Dname)) == domain.Full;
    }

    /// <summary>Takes the one item of a list that holds exactly one.</summary>
    /// <param name="items">The items.</param>
    /// <returns>The item.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The list does not hold exactly one item.</exception>
    private static JsonElement Only(IReadOnlyList<JsonElement> items)
    {
        return items.Count == 1
            ? items[0]
            : throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
    }
}
