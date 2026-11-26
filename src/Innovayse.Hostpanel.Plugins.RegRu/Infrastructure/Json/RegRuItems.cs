using System.Text.Json;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// Reads the per-item results of a batch function. REG.API 2 answers a call about a list of domains or services with a
/// result for each, which says apart from the result of the call whether that domain worked. The plugin always sends
/// one domain, so the answer has one item.
/// </summary>
internal static class RegRuItems
{
    /// <summary>Takes the one item of an answer.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <param name="member">The array that holds the items: <c>domains</c> or <c>services</c>.</param>
    /// <returns>The item.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The answer holds no item.</exception>
    public static JsonElement Single(JsonElement answer, string member)
    {
        var items = RegRuJson.ReadArray(answer, member);
        if (items.Count == 0)
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
        }

        return items[0];
    }

    /// <summary>Tells how REG.RU answered for one item.</summary>
    /// <param name="item">The item.</param>
    /// <returns>
    /// Accepted for an item that worked, otherwise the outcome of its error code, or declined for an item that failed
    /// without one.
    /// </returns>
    /// <exception cref="RegRuUnexpectedReplyException">The item was refused for the account or the route.</exception>
    /// <exception cref="RegRuUnavailableException">The item failed for a reason that leaves its result unknown.</exception>
    public static RegRuOutcome OutcomeOf(JsonElement item)
    {
        var code = RegRuJson.ReadString(item, RegRuMembers.ErrorCode);
        if (!string.IsNullOrEmpty(code))
        {
            // An item can fail for a reason that leaves its result unknown, which is thrown like a failure of the call.
            RegRuErrors.ThrowIfNotSettled(code);
            return RegRuErrors.OutcomeFor(code);
        }

        // A failed item without a code carries the text of the failure as its result, so any result that is not a plain
        // success word is a failure.
        var result = RegRuJson.ReadString(item, RegRuMembers.Result);
        return result is null or RegRuMembers.Success or RegRuMembers.Available
            ? RegRuOutcome.Accepted
            : RegRuOutcome.Declined;
    }
}
