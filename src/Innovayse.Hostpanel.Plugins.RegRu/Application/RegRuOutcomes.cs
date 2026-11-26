using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using ActionResult = Hostpanel.Sdk.Plugins.Results.OperationResult<Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// The one place an answer of REG.RU is turned into the refusal reason or the result the host understands.
/// </summary>
internal static class RegRuOutcomes
{
    /// <summary>Picks the reason for an order that was not accepted.</summary>
    /// <param name="outcome">How REG.RU answered.</param>
    /// <param name="unavailable">The reason for a name that cannot be bought: unavailable for a registration.</param>
    /// <param name="notAllowed">
    /// The reason when the state of the domain does not allow the order, or when REG.RU does not know the domain: a transfer
    /// of a name nobody has registered is answered as not found.
    /// </param>
    /// <returns>The reason; a refusal REG.RU gave no recognised cause for is <see cref="RegistrarRefusalReason.Other"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is not a refusal of an order.</exception>
    public static RegistrarRefusalReason ReasonForPurchase(
        RegRuOutcome outcome,
        RegistrarRefusalReason unavailable,
        RegistrarRefusalReason notAllowed)
    {
        return outcome switch
        {
            RegRuOutcome.DomainUnavailable => unavailable,
            RegRuOutcome.InvalidName or RegRuOutcome.TldNotOffered => RegistrarRefusalReason.TldNotSupported,
            RegRuOutcome.ContactInvalid => RegistrarRefusalReason.ContactInvalid,
            RegRuOutcome.NameserversInvalid => RegistrarRefusalReason.NameserverInvalid,
            RegRuOutcome.InsufficientFunds => RegistrarRefusalReason.InsufficientFunds,
            RegRuOutcome.AuthCodeInvalid => RegistrarRefusalReason.EppCodeInvalid,
            RegRuOutcome.NotPermitted => RegistrarRefusalReason.AccessDenied,
            RegRuOutcome.NotAllowed or RegRuOutcome.NotFound => notAllowed,
            RegRuOutcome.Rejected or RegRuOutcome.UsesRegRuNameservers or RegRuOutcome.Declined =>
                RegistrarRefusalReason.Other,
            RegRuOutcome.Accepted => throw new ArgumentOutOfRangeException(
                nameof(outcome),
                outcome,
                "An order that was accepted has no refusal reason."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "The outcome is not known."),
        };
    }

    /// <summary>Builds the result of a change of a domain.</summary>
    /// <param name="outcome">How REG.RU answered.</param>
    /// <param name="declined">The reason when REG.RU turned the change down: the one that fits the thing changed.</param>
    /// <returns>Done, not found or a refusal.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is not known.</exception>
    public static ActionResult ResultForChange(RegRuOutcome outcome, RegistrarRefusalReason declined)
    {
        return outcome switch
        {
            RegRuOutcome.Accepted => ActionResult.Done(),
            RegRuOutcome.NotFound => ActionResult.NotFound(),
            RegRuOutcome.ContactInvalid => ActionResult.Refused(RegistrarRefusalReason.ContactInvalid),
            RegRuOutcome.UsesRegRuNameservers or RegRuOutcome.NameserversInvalid =>
                ActionResult.Refused(RegistrarRefusalReason.NameserverInvalid),
            RegRuOutcome.InsufficientFunds => ActionResult.Refused(RegistrarRefusalReason.InsufficientFunds),
            RegRuOutcome.AuthCodeInvalid => ActionResult.Refused(RegistrarRefusalReason.EppCodeInvalid),
            RegRuOutcome.NotPermitted => ActionResult.Refused(RegistrarRefusalReason.AccessDenied),
            RegRuOutcome.TldNotOffered => ActionResult.Refused(RegistrarRefusalReason.TldNotSupported),
            RegRuOutcome.DomainUnavailable
                or RegRuOutcome.InvalidName
                or RegRuOutcome.Rejected
                or RegRuOutcome.NotAllowed
                or RegRuOutcome.Declined => ActionResult.Refused(declined),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "The outcome is not known."),
        };
    }
}
