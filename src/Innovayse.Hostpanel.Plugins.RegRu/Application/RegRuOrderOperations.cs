using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.RegRu.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// The operations that sell and renew domains: the availability check, a registration, an incoming transfer, a renewal
/// and the check on a domain that is not live yet. A purchase is repeated by the host after a lost answer, so each one
/// first asks REG.RU whether the account already holds the domain and never buys twice.
/// </summary>
/// <remarks>
/// The registration call of REG.RU takes no switch for WHOIS privacy or for the automatic renewal, so a registration
/// that asks for either buys the domain first and then sets the switch on it. When that change is not accepted the
/// operation throws, because the domain is bought but the host creates no row for a refusal: the host repeats the call,
/// which finds the domain, buys nothing and sets the switch again. Every order is paid from the prepaid balance of the
/// account; the plugin never asks REG.RU to open a bill for the account to pay later, so a balance that is too small is
/// a refusal for insufficient funds. A premium name is never ordered: the host has no way to confirm its price.
/// </remarks>
internal sealed class RegRuOrderOperations
{
    /// <summary>The door to the REG.RU API.</summary>
    private readonly IRegRuApi _api;

    /// <summary>Builds the connection every operation needs.</summary>
    private readonly RegRuCallRunner _runner;

    /// <summary>Structured logger; it is given no account, address, contact or domain.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="RegRuOrderOperations"/> class.</summary>
    /// <param name="api">The door to the REG.RU API.</param>
    /// <param name="runner">Builds the connection every operation needs.</param>
    /// <param name="logger">Structured logger.</param>
    public RegRuOrderOperations(IRegRuApi api, RegRuCallRunner runner, ILogger logger)
    {
        _api = api;
        _runner = runner;
        _logger = logger;
    }

    /// <summary>Checks whether a domain name can be registered.</summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The availability, with the reason REG.RU states for a name it does not accept, one it reserves, one of a zone it
    /// does not sell or one that is premium (with its price when REG.RU states it), or a refusal for a name that has no
    /// top level domain.
    /// </returns>
    public async Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        var name = RegRuDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.TldNotSupported);
        }

        return await _runner.RunAsync(
            context.Connection,
            async connection =>
            {
                var availability = await _api.CheckAvailabilityAsync(connection, name, ct);
                return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(ToRegistrar(availability));
            },
            ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused);
    }

    /// <summary>
    /// Registers a domain, or answers the one the account already holds. The contacts of the administrative, technical
    /// and billing roles are sent as the host gives them, for the zones that have those roles; a Russian zone takes the
    /// registrant only, with the attributes the host carries in <c>ExtendedAttributes</c>. WHOIS privacy and the
    /// automatic renewal at REG.RU are set after the purchase when they are asked for.
    /// </summary>
    /// <param name="context">
    /// The account, the name, the term, the choices, the nameservers and the contacts. A registration with no nameservers
    /// is delegated to the nameservers of REG.RU, because its international zones refuse an order with none.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, already applied for a domain the account holds, or a refusal. The reason is
    /// <see cref="RegistrarRefusalReason.Other"/> when an attribute has no field or WHOIS privacy is asked for a domain
    /// that cannot have it, <see cref="RegistrarRefusalReason.ContactInvalid"/> when a contact or an attribute is
    /// incomplete and <see cref="RegistrarRefusalReason.NameserverInvalid"/> when the nameservers cannot be sent.
    /// </returns>
    /// <exception cref="RegRuUnexpectedReplyException">
    /// The domain is bought or held but REG.RU did not take a switch, so the order is not known to be complete; the host
    /// repeats the call.
    /// </exception>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        var name = RegRuDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.TldNotSupported);
        }

        var refusal = RefusalForOrder(
            name,
            context.Contact,
            context.RoleContacts,
            context.ExtendedAttributes,
            context.WhoisPrivacy);
        if (refusal is { } reason)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
        }

        if (context.Years < 1)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        IReadOnlyList<string> nameservers = context.Nameservers.Count == 0
            ? RegRuNameservers.Default
            : [.. context.Nameservers];
        if (!RegRuNameservers.AreSendable(nameservers))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.NameserverInvalid);
        }

        var purchase = new RegRuPurchase(
            RegRuPurchaseKind.Registration,
            name,
            context.Years,
            context.Contact,
            context.RoleContacts,
            context.ExtendedAttributes,
            null,
            nameservers);
        var switches = new RegRuOrderSwitches(context.WhoisPrivacy, context.AutoRenew);

        return await _runner.RunAsync(
            context.Connection,
            connection => PlaceAsync(connection, purchase, RegistrarRefusalReason.DomainUnavailable, switches, ct),
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused);
    }

    /// <summary>
    /// Starts an incoming transfer, or answers the one the account already holds or has under way. WHOIS privacy is
    /// refused, not dropped: a transfer takes days, and while it runs the domain is not yet one the account can change,
    /// so the switch cannot be set after the purchase, and a domain moved without the privacy the customer paid for would
    /// expose the registrant.
    /// </summary>
    /// <param name="context">The account, the name, the authorization code, the choice and the contacts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, still polling, already applied for a domain the account holds or is moving, or a refusal; the reason
    /// is <see cref="RegistrarRefusalReason.EppCodeInvalid"/> for a blank code and otherwise as for a registration.
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        var name = RegRuDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.TldNotSupported);
        }

        if (string.IsNullOrWhiteSpace(context.EppCode))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.EppCodeInvalid);
        }

        if (context.WhoisPrivacy)
        {
            _logger.LogWarning("A transfer asks for WHOIS privacy; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var refusal = RefusalForOrder(name, context.Contact, context.RoleContacts, context.ExtendedAttributes, false);
        if (refusal is { } reason)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
        }

        if (context.Years < 1)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var purchase = new RegRuPurchase(
            RegRuPurchaseKind.Transfer,
            name,
            context.Years,
            context.Contact,
            context.RoleContacts,
            context.ExtendedAttributes,
            context.EppCode,
            []);

        // A transfer takes days at the registrars, so the host always polls for it.
        return await _runner.RunAsync(
            context.Connection,
            async connection => await ReplaceRefusedAuthCodeAsync(connection, purchase, ct)
                ?? await PlaceAsync(
                    connection,
                    purchase,
                    RegistrarRefusalReason.TransferNotAllowed,
                    RegRuOrderSwitches.None,
                    ct),
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused);
    }

    /// <summary>
    /// Renews a domain. The answer of REG.RU carries no expiry, so a repeat after a lost answer is told apart by the
    /// expiry the account lists against the one the host held before the first call. The two are compared as calendar
    /// days, because REG.RU lists days and the host may hold a moment. When the host holds an expiry and REG.RU lists the
    /// domain without one, the two cannot be compared: nothing is bought and the renewal is refused as
    /// <see cref="RegistrarRefusalReason.Other"/>, so the host reports it instead of retrying for ever.
    /// </summary>
    /// <remarks>
    /// The SDK lets the host call without the expiry it held (<see cref="RegistrarRenewContext.CurrentExpiresAt"/> is
    /// <see langword="null"/>). There is then nothing to compare, so the domain is renewed at once, and a repeat of that
    /// call after an answer that was lost renews and charges again. Only a host that sends the expiry it held gets the
    /// protection against a repeated charge.
    /// </remarks>
    /// <param name="context">The account, the domain, the years and the expiry the host held.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, already applied for a domain that was renewed, not found for a domain the account does not hold, or a
    /// refusal.
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        if (context.Years < 1)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var domain = await _api.FindDomainAsync(connection, name, ct);
                if (domain is null)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
                }

                if (HoldsExpiryTheListLacks(context, domain))
                {
                    _logger.LogWarning("A renewal cannot be checked against a domain with no expiry; nothing was bought.");
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
                }

                if (IsAlreadyRenewed(context, domain))
                {
                    return AlreadyRenewed(name.Full, domain);
                }

                var outcome = await _api.RenewAsync(connection, name, context.Years, ct);
                if (outcome == RegRuOutcome.Accepted)
                {
                    // The answer carries no expiry: reporting none lets the host extend the one it holds, where now
                    // plus the years would cost an early renewal its remaining days.
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                        new RegistrarOrder(name.Full, null, false));
                }

                if (outcome == RegRuOutcome.NotFound)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
                }

                // A refusal can be an earlier attempt of the same renewal whose answer was lost, so the account is read
                // again before the renewal is refused.
                var listed = await _api.FindDomainAsync(connection, name, ct);
                if (listed is not null && IsAlreadyRenewed(context, listed))
                {
                    _logger.LogWarning("REG.RU refused a renewal but the listed expiry shows it went through; it is done.");
                    return AlreadyRenewed(name.Full, listed);
                }

                // Holding the domain says nothing about whether it was renewed, so a refusal is never turned into a
                // success without the expiry showing it.
                var reason = RegRuOutcomes.ReasonForPurchase(
                    outcome,
                    RegistrarRefusalReason.DomainUnavailable,
                    RegistrarRefusalReason.Other);
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
            },
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused,
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound);
    }

    /// <summary>
    /// Asks whether a registration or a transfer that was accepted is live now. A domain the account lists is live when
    /// REG.RU says its service is active or suspended. Any other order is asked about its transfer, which REG.RU
    /// answers separately: a transfer that waits or runs keeps polling, and one that ended without the domain moving
    /// is refused for the reason its status gives.
    /// </summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, still polling until REG.RU reports the service live or the transfer ends, a refusal for a transfer that
    /// failed (<see cref="RegistrarRefusalReason.EppCodeInvalid"/> for a wrong authorization code,
    /// <see cref="RegistrarRefusalReason.TransferNotAllowed"/> for a block and <see cref="RegistrarRefusalReason.Other"/>
    /// for another failure), or not found while the account neither lists the domain nor has a transfer of it.
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var domain = await _api.FindDomainAsync(connection, name, ct);
                if (domain is { IsHeld: true })
                {
                    var live = new RegistrarOrder(name.Full, domain.ExpiresAt, false);
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(live);
                }

                var transfer = await _api.GetTransferStateAsync(connection, name, ct);
                if (transfer is { } state && RegRuTransfers.FailureOf(state) is { } failure)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(failure);
                }

                // A listed order that is not live yet, or a transfer that waits or runs, keeps the host polling.
                var pending = domain is not null || (transfer is { } known && RegRuTransfers.IsUnderway(known));
                return pending
                    ? ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                        new RegistrarOrder(name.Full, domain?.ExpiresAt, true))
                    : ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
            },
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused,
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound);
    }

    /// <summary>Converts what the availability check says about a name to the shape of the host.</summary>
    /// <param name="availability">What REG.RU said.</param>
    /// <returns>
    /// The availability. A premium name is reported as not available, with the reason premium and the price REG.RU
    /// states for it: the plugin never orders a premium name, because REG.RU registers one only when the order
    /// confirms the price, which the host cannot do.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The state is not known.</exception>
    private static RegistrarAvailability ToRegistrar(RegRuAvailability availability)
    {
        return availability.State switch
        {
            RegRuAvailabilityState.Available => new RegistrarAvailability(true),
            RegRuAvailabilityState.Registered => new RegistrarAvailability(false)
            {
                Reason = RegistrarAvailabilityReason.Registered,
            },
            RegRuAvailabilityState.InvalidName => new RegistrarAvailability(false)
            {
                Reason = RegistrarAvailabilityReason.InvalidName,
            },
            RegRuAvailabilityState.Premium => new RegistrarAvailability(false)
            {
                Reason = RegistrarAvailabilityReason.Premium,
                PremiumPrice = availability.Premium is { } quote
                    ? new RegistrarPremiumPrice(quote.Currency, quote.Register, quote.Renew)
                    : null,
            },
            RegRuAvailabilityState.Reserved => new RegistrarAvailability(false)
            {
                Reason = RegistrarAvailabilityReason.Reserved,
            },
            RegRuAvailabilityState.TldNotSupported => new RegistrarAvailability(false)
            {
                Reason = RegistrarAvailabilityReason.TldNotSupported,
            },
            RegRuAvailabilityState.Unavailable => new RegistrarAvailability(false)
            {
                Reason = RegistrarAvailabilityReason.Other,
            },
            _ => throw new ArgumentOutOfRangeException(nameof(availability), availability.State, "The state is not known."),
        };
    }

    /// <summary>
    /// Checks everything of a registration or a transfer that can be judged without a request: the extended attributes,
    /// the contacts and, for a registration, the choice of WHOIS privacy.
    /// </summary>
    /// <param name="name">The domain.</param>
    /// <param name="contact">The registrant contact.</param>
    /// <param name="roles">The contacts of the other roles.</param>
    /// <param name="attributes">The extended attributes the host sent.</param>
    /// <param name="whoisPrivacy">Whether the order asks for WHOIS privacy.</param>
    /// <returns>The reason to refuse before anything is sent, or <see langword="null"/> when the order may go on.</returns>
    private RegistrarRefusalReason? RefusalForOrder(
        RegRuDomainName name,
        RegistrarContact contact,
        RegistrarRoleContacts roles,
        IReadOnlyDictionary<string, string> attributes,
        bool whoisPrivacy)
    {
        switch (RegRuExtendedAttributes.Check(name, contact, attributes))
        {
            case RegRuAttributeCheck.Unsupported:
                _logger.LogWarning("An order carries extended attributes REG.RU has no field for; nothing was ordered.");
                return RegistrarRefusalReason.Other;
            case RegRuAttributeCheck.Incomplete:
                _logger.LogWarning("An order lacks the attributes a Russian zone needs; nothing was ordered.");
                return RegistrarRefusalReason.ContactInvalid;
        }

        var rolesComplete = name.IsRussianZone || roles.AreCompleteForPurchase();
        if (!contact.IsCompleteForPurchase() || !rolesComplete)
        {
            _logger.LogWarning("A contact of an order is incomplete; nothing was ordered.");
            return RegistrarRefusalReason.ContactInvalid;
        }

        if (whoisPrivacy && !RegRuWhoisPrivacy.IsOfferedFor(name, contact))
        {
            _logger.LogWarning("An order asks for WHOIS privacy the domain cannot have; nothing was ordered.");
            return RegistrarRefusalReason.Other;
        }

        return null;
    }

    /// <summary>
    /// Buys a registration or a transfer unless the account already holds the domain or has the transfer under way, then
    /// sets the switches that were asked for. A refusal can be an earlier attempt of the same order whose answer was
    /// lost, so after one the account is read again before the order is refused. The host polls until the domain is
    /// active for every order placed here, because REG.RU answers a purchase before the domain is live.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="purchase">The order.</param>
    /// <param name="unavailable">The reason for a name that cannot be bought.</param>
    /// <param name="switches">The switches to set once the domain is bought or found held.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order or the refusal.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The switches were asked for and REG.RU did not take them.</exception>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> PlaceAsync(
        RegRuConnection connection,
        RegRuPurchase purchase,
        RegistrarRefusalReason unavailable,
        RegRuOrderSwitches switches,
        CancellationToken ct)
    {
        var existing = await FindExistingAsync(connection, purchase, ct);
        if (existing is not null)
        {
            return await ApplySwitchesAsync(
                connection,
                purchase.Domain,
                switches,
                ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(existing),
                ct);
        }

        var outcome = await _api.PurchaseAsync(connection, purchase, ct);
        if (outcome == RegRuOutcome.Accepted)
        {
            // The answer carries no expiry; the check on the pending order reports it once the domain is live.
            var order = new RegistrarOrder(purchase.Domain.Full, null, true);
            return await ApplySwitchesAsync(
                connection,
                purchase.Domain,
                switches,
                ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(order),
                ct);
        }

        existing = await FindExistingAsync(connection, purchase, ct);
        if (existing is not null)
        {
            _logger.LogWarning("REG.RU refused an order but the account already holds the domain; it counts as placed.");
            return await ApplySwitchesAsync(
                connection,
                purchase.Domain,
                switches,
                ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(existing),
                ct);
        }

        var notAllowed = purchase.Kind == RegRuPurchaseKind.Transfer
            ? RegistrarRefusalReason.TransferNotAllowed
            : RegistrarRefusalReason.Other;
        var reason = RegRuOutcomes.ReasonForPurchase(outcome, unavailable, notAllowed);
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Looks for the order an earlier attempt placed: the domain in the account, or for a transfer also a transfer under
    /// way.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="purchase">The order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order as it stands, or <see langword="null"/> when no earlier attempt is found.</returns>
    private async Task<RegistrarOrder?> FindExistingAsync(
        RegRuConnection connection,
        RegRuPurchase purchase,
        CancellationToken ct)
    {
        var held = await _api.FindDomainAsync(connection, purchase.Domain, ct);
        if (held is not null)
        {
            return new RegistrarOrder(purchase.Domain.Full, held.ExpiresAt, !held.IsHeld);
        }

        if (purchase.Kind != RegRuPurchaseKind.Transfer)
        {
            return null;
        }

        var transfer = await _api.GetTransferStateAsync(connection, purchase.Domain, ct);
        return transfer is { } state && RegRuTransfers.IsUnderway(state)
            ? new RegistrarOrder(purchase.Domain.Full, null, true)
            : null;
    }

    /// <summary>
    /// Replaces the authorization code of a transfer that REG.RU found wrong, so a repeat of the transfer with the right
    /// code mends it instead of waiting for ever. REG.RU takes the new code only before it has asked the registry.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="purchase">The transfer, with the code the host sends now.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, still polling, when the code was replaced; a refusal when REG.RU did not take it; or
    /// <see langword="null"/> when no transfer of the account waits for a code.
    /// </returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>?> ReplaceRefusedAuthCodeAsync(
        RegRuConnection connection,
        RegRuPurchase purchase,
        CancellationToken ct)
    {
        var transfer = await _api.GetTransferStateAsync(connection, purchase.Domain, ct);
        if (transfer != RegRuTransferState.AuthCodeError || purchase.AuthCode is not { } authCode)
        {
            return null;
        }

        var outcome = await _api.SetTransferAuthCodeAsync(connection, purchase.Domain, authCode, ct);
        if (outcome == RegRuOutcome.Accepted)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                new RegistrarOrder(purchase.Domain.Full, null, true));
        }

        var reason = RegRuOutcomes.ReasonForPurchase(
            outcome,
            RegistrarRefusalReason.TransferNotAllowed,
            RegistrarRefusalReason.TransferNotAllowed);
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Sets the switches an order asked for on the domain it placed. REG.RU takes each in a call of its own, so a repeat
    /// of the order ends in the same state. When REG.RU does not take a change, for example while a new domain is still
    /// being registered, the call throws and does not refuse: the domain is bought, and the host creates no row for a
    /// refusal, so the repeat that finds the domain and sets the switch is the only way the order can end complete.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The domain that was bought or is held.</param>
    /// <param name="switches">The switches to set.</param>
    /// <param name="placed">The answer of the order when the switches are set, or when there are none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><paramref name="placed"/> when the switches are set or none was asked for.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">
    /// REG.RU did not take a change, so the order is not reported as done while the privacy the customer paid for is off.
    /// </exception>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> ApplySwitchesAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        RegRuOrderSwitches switches,
        ValueResult<RegistrarOrder, RegistrarRefusalReason> placed,
        CancellationToken ct)
    {
        if (switches.WhoisPrivacy)
        {
            RequireAccepted(await _api.SetWhoisPrivacyAsync(connection, domain, true, ct));
        }

        if (switches.AutoRenew)
        {
            RequireAccepted(await _api.SetAutoRenewAsync(connection, domain, true, ct));
        }

        return placed;
    }

    /// <summary>Throws unless REG.RU took a change that came with an order.</summary>
    /// <param name="outcome">How REG.RU answered the change.</param>
    /// <exception cref="RegRuUnexpectedReplyException">REG.RU did not accept the change.</exception>
    private void RequireAccepted(RegRuOutcome outcome)
    {
        if (outcome == RegRuOutcome.Accepted)
        {
            return;
        }

        _logger.LogWarning("REG.RU took the order but not the switches that came with it; the host repeats the call.");
        throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.SettingsNotApplied);
    }

    /// <summary>
    /// Tells whether the host holds an expiry that the account cannot be compared with, because it lists the domain
    /// without one. Renewing blind could charge twice, so such a renewal is not bought.
    /// </summary>
    /// <param name="context">The renewal.</param>
    /// <param name="domain">The domain as the account lists it.</param>
    /// <returns><see langword="true"/> when the host holds an expiry and the account shows none.</returns>
    private static bool HoldsExpiryTheListLacks(RegistrarRenewContext context, RegRuDomain domain)
    {
        return context.CurrentExpiresAt is not null && domain.ExpiresAt is null;
    }

    /// <summary>
    /// Tells whether the listed expiry already covers the years of a renewal on top of the expiry the host held, as
    /// calendar days.
    /// </summary>
    /// <param name="context">The renewal.</param>
    /// <param name="domain">The domain as the account lists it.</param>
    /// <returns>
    /// <see langword="true"/> when an earlier call of this renewal evidently went through; <see langword="false"/> when
    /// it did not, and also when the host held no expiry or the account shows none, because then there is nothing to
    /// compare.
    /// </returns>
    private static bool IsAlreadyRenewed(RegistrarRenewContext context, RegRuDomain domain)
    {
        return context.CurrentExpiresAt is { } before
            && domain.ExpiresAt is { } listed
            && listed.UtcDateTime.Date >= before.UtcDateTime.AddYears(context.Years).Date;
    }

    /// <summary>Builds the order for a domain whose renewal already went through.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="domain">The domain as the account lists it.</param>
    /// <returns>The order, already applied, with the expiry the account lists.</returns>
    private static ValueResult<RegistrarOrder, RegistrarRefusalReason> AlreadyRenewed(string name, RegRuDomain domain)
    {
        var renewed = new RegistrarOrder(name, domain.ExpiresAt, false);
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(renewed);
    }
}
