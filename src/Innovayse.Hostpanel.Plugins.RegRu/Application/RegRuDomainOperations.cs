using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.RegRu.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Microsoft.Extensions.Logging;
using ActionResult = Hostpanel.Sdk.Plugins.Results.OperationResult<Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// The operations on a domain the account holds: the nameservers and the nameserver hosts under the domain, the
/// switches, the contacts, the cancelling of a transfer in, the DNSSEC records, the WHOIS lookup and the domain list.
/// REG.RU has no call for the authorization code of a domain or for the registrar lock, so the plugin answers not
/// supported for those without sending anything.
/// </summary>
internal sealed class RegRuDomainOperations
{
    /// <summary>The name of the registrar a WHOIS answer states.</summary>
    private const string RegistrarName = "REG.RU";

    /// <summary>The door to the REG.RU API.</summary>
    private readonly IRegRuApi _api;

    /// <summary>Builds the connection every operation needs.</summary>
    private readonly RegRuCallRunner _runner;

    /// <summary>Structured logger; it is given no account, address, contact or domain.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="RegRuDomainOperations"/> class.</summary>
    /// <param name="api">The door to the REG.RU API.</param>
    /// <param name="runner">Builds the connection every operation needs.</param>
    /// <param name="logger">Structured logger.</param>
    public RegRuDomainOperations(IRegRuApi api, RegRuCallRunner runner, ILogger logger)
    {
        _api = api;
        _runner = runner;
        _logger = logger;
    }

    /// <summary>
    /// Replaces the nameservers of a domain. A nameserver that lives under the domain keeps the addresses REG.RU lists
    /// for it, because the registry refuses such a nameserver without them.
    /// </summary>
    /// <param name="context">The account, the domain and the complete list of nameservers.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, not found, or a refusal. A list that is empty, longer than REG.RU takes or has a blank name is refused as
    /// <see cref="RegistrarRefusalReason.NameserverInvalid"/> without a request.
    /// </returns>
    public async Task<ActionResult> SetNameserversAsync(RegistrarNameserversContext context, CancellationToken ct)
    {
        IReadOnlyList<string> nameservers = [.. context.Nameservers.Select(name => name.Trim())];
        if (!RegRuNameservers.AreSendable(nameservers))
        {
            return ActionResult.Refused(RegistrarRefusalReason.NameserverInvalid);
        }

        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var hosts = await WithListedAddressesAsync(connection, name, nameservers, ct);
                return RegRuOutcomes.ResultForChange(
                    await _api.SetNameserversAsync(connection, name, hosts, ct),
                    RegistrarRefusalReason.NameserverInvalid);
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>
    /// Cancels an incoming transfer. A domain the account holds already, and a transfer that completed, cannot be
    /// cancelled. REG.RU forgets a transfer once it is cancelled and says the same of a domain nobody ordered, so a
    /// repeat finds no transfer and answers not found: the plugin cannot tell a cancelled transfer from one that never
    /// was, and it does not answer a success it did not get.
    /// </summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, not found when REG.RU knows no transfer of the domain, a refusal as
    /// <see cref="RegistrarRefusalReason.TransferNotAllowed"/> for a domain that was transferred, or the refusal of the
    /// call, which REG.RU limits to partner accounts (<see cref="RegistrarRefusalReason.AccessDenied"/>).
    /// </returns>
    public async Task<ActionResult> CancelTransferAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var held = await _api.FindDomainAsync(connection, name, ct);
                if (held is { IsHeld: true })
                {
                    return ActionResult.Refused(RegistrarRefusalReason.TransferNotAllowed);
                }

                var transfer = await _api.GetTransferStateAsync(connection, name, ct);
                if (transfer is null && held is null)
                {
                    return ActionResult.NotFound();
                }

                if (transfer == RegRuTransferState.AlreadyTransferred)
                {
                    return ActionResult.Refused(RegistrarRefusalReason.TransferNotAllowed);
                }

                return RegRuOutcomes.ResultForChange(
                    await _api.CancelTransferAsync(connection, name, ct),
                    RegistrarRefusalReason.TransferNotAllowed);
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>
    /// Creates a nameserver host under a domain. A host the domain delegates to with exactly these addresses is already
    /// there.
    /// </summary>
    /// <param name="context">The account, the domain, the host and its addresses.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already applied, not found, not supported for a Russian zone, or a refusal; a host that is not under the
    /// domain, or an address that is not an IP address, is refused as
    /// <see cref="RegistrarRefusalReason.NameserverInvalid"/> before any change is sent.
    /// </returns>
    public async Task<ActionResult> CreateChildNameserverAsync(RegistrarChildNameserverContext context, CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                if (!RegRuChildNameservers.AreOfferedFor(name))
                {
                    return ActionResult.NotSupported();
                }

                // The domain is read first, so a domain the account does not hold is not found whatever the host looks like.
                var read = await _api.GetNameserversAsync(connection, name, ct);
                if (read.Value is not { } listed)
                {
                    return RegRuOutcomes.ResultForChange(read.Outcome, RegistrarRefusalReason.Other);
                }

                var host = RegRuChildNameservers.NormalizeHost(name, context.HostName);
                var addresses = RegRuChildNameservers.NormalizeAddresses(context.IpAddresses);
                if (host is null || addresses is null)
                {
                    return ActionResult.Refused(RegistrarRefusalReason.NameserverInvalid);
                }

                if (listed.FirstOrDefault(entry => entry.Name == host) is { } current
                    && RegRuChildNameservers.SameAddresses(current.Addresses, addresses))
                {
                    return ActionResult.AlreadyDone();
                }

                var outcome = await _api.RegisterNameserverAsync(connection, name, host, addresses, ct);

                // REG.RU lists a host only while the domain delegates to it, so a repeat of a creation cannot see the
                // host it made. The refusal of a parameter, which the name and the addresses already passed here, is
                // the registry saying the host exists, so it is the one sign that the earlier call went through.
                return outcome == RegRuOutcome.Rejected
                    ? ActionResult.AlreadyDone()
                    : RegRuOutcomes.ResultForChange(outcome, RegistrarRefusalReason.NameserverInvalid);
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>
    /// Replaces the addresses of a nameserver host. REG.RU lists the addresses of a host only while the domain delegates
    /// to it, so a host the domain does not use is not found, and the change is the replacement of the nameservers of
    /// the domain with the new addresses on the host.
    /// </summary>
    /// <param name="context">The account, the domain, the host and the addresses it should have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already applied when the host has exactly these addresses, not found for a host the domain does not use,
    /// not supported for a Russian zone, or a refusal.
    /// </returns>
    public async Task<ActionResult> UpdateChildNameserverAsync(RegistrarChildNameserverContext context, CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                if (!RegRuChildNameservers.AreOfferedFor(name))
                {
                    return ActionResult.NotSupported();
                }

                var read = await _api.GetNameserversAsync(connection, name, ct);
                if (read.Value is not { } listed)
                {
                    return RegRuOutcomes.ResultForChange(read.Outcome, RegistrarRefusalReason.Other);
                }

                var host = RegRuChildNameservers.NormalizeHost(name, context.HostName);
                var addresses = RegRuChildNameservers.NormalizeAddresses(context.IpAddresses);
                if (host is null || addresses is null)
                {
                    return ActionResult.Refused(RegistrarRefusalReason.NameserverInvalid);
                }

                var current = listed.FirstOrDefault(entry => entry.Name == host);
                if (current is null)
                {
                    return ActionResult.NotFound();
                }

                if (RegRuChildNameservers.SameAddresses(current.Addresses, addresses))
                {
                    return ActionResult.AlreadyDone();
                }

                IReadOnlyList<RegRuNameserverHost> changed =
                [
                    .. listed.Select(entry => entry.Name == host ? new RegRuNameserverHost(host, addresses) : entry),
                ];
                return RegRuOutcomes.ResultForChange(
                    await _api.SetNameserversAsync(connection, name, changed, ct),
                    RegistrarRefusalReason.NameserverInvalid);
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>
    /// Deletes a nameserver host. REG.RU deletes one address at a time and lists the addresses of a host only while the
    /// domain delegates to it, so a host the domain does not use is deleted without an address. The registry refuses to
    /// delete a host a domain still delegates to.
    /// </summary>
    /// <param name="context">The account, the domain and the host.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already applied for a host the registry does not hold, not found, not supported for a Russian zone, or a
    /// refusal as <see cref="RegistrarRefusalReason.NameserverInvalid"/> when the registry does not take the deletion.
    /// </returns>
    public async Task<ActionResult> DeleteChildNameserverAsync(
        RegistrarChildNameserverRemovalContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                if (!RegRuChildNameservers.AreOfferedFor(name))
                {
                    return ActionResult.NotSupported();
                }

                var read = await _api.GetNameserversAsync(connection, name, ct);
                if (read.Value is not { } listed)
                {
                    return RegRuOutcomes.ResultForChange(read.Outcome, RegistrarRefusalReason.Other);
                }

                var host = RegRuChildNameservers.NormalizeHost(name, context.HostName);
                if (host is null)
                {
                    return ActionResult.Refused(RegistrarRefusalReason.NameserverInvalid);
                }

                var addresses = listed.FirstOrDefault(entry => entry.Name == host)?.Addresses ?? [];
                IReadOnlyList<string?> targets = addresses.Count == 0 ? [null] : [.. addresses];
                foreach (var address in targets)
                {
                    var outcome = await _api.DeleteNameserverAsync(connection, name, host, address, ct);
                    if (outcome == RegRuOutcome.Rejected)
                    {
                        // The registry refuses the parameters of a host it does not hold, so the host is already gone.
                        return ActionResult.AlreadyDone();
                    }

                    if (outcome != RegRuOutcome.Accepted)
                    {
                        return RegRuOutcomes.ResultForChange(outcome, RegistrarRefusalReason.NameserverInvalid);
                    }
                }

                return ActionResult.Done();
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>Switches the automatic renewal of a domain at REG.RU on or off.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    public async Task<ActionResult> SetAutoRenewAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) => RegRuOutcomes.ResultForChange(
                await _api.SetAutoRenewAsync(connection, name, context.Enabled, ct),
                RegistrarRefusalReason.Other),
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>
    /// Hides or shows the contact data of a person in the WHOIS record. Only the Russian zones have the switch; for any
    /// other domain the answer is not supported, and nothing is sent.
    /// </summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, not supported for a zone without the switch, or a refusal.</returns>
    public async Task<ActionResult> SetWhoisPrivacyAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) => RegRuWhoisPrivacy.ExistsFor(name)
                ? RegRuOutcomes.ResultForChange(
                    await _api.SetWhoisPrivacyAsync(connection, name, context.Enabled, ct),
                    RegistrarRefusalReason.Other)
                : ActionResult.NotSupported(),
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>Reads the registrant contact of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The contact, or not found when the account does not hold the domain.</returns>
    public async Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var contact = await _api.GetContactAsync(connection, name, ct);
                return contact is null
                    ? ValueResult<RegistrarContact, RegistrarRefusalReason>.NotFound()
                    : ValueResult<RegistrarContact, RegistrarRefusalReason>.Done(contact);
            },
            ValueResult<RegistrarContact, RegistrarRefusalReason>.Refused,
            ValueResult<RegistrarContact, RegistrarRefusalReason>.NotFound);
    }

    /// <summary>
    /// Replaces the contacts of a domain. An incomplete contact, or an attribute REG.RU has no field for, is refused
    /// before anything is sent.
    /// </summary>
    /// <param name="context">The account, the domain and the contacts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    public async Task<ActionResult> SetContactAsync(RegistrarContactContext context, CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var check = RegRuExtendedAttributes.Check(name, context.Contact, context.ExtendedAttributes);
                if (check == RegRuAttributeCheck.Unsupported)
                {
                    _logger.LogWarning("A contact change carries extended attributes REG.RU has no field for; nothing was sent.");
                    return ActionResult.Refused(RegistrarRefusalReason.Other);
                }

                var rolesComplete = name.IsRussianZone || context.RoleContacts.AreCompleteForPurchase();
                if (check == RegRuAttributeCheck.Incomplete || !context.Contact.IsCompleteForPurchase() || !rolesComplete)
                {
                    _logger.LogWarning("A contact change is incomplete; nothing was sent.");
                    return ActionResult.Refused(RegistrarRefusalReason.ContactInvalid);
                }

                var change = new RegRuContactChange(name, context.Contact, context.RoleContacts, context.ExtendedAttributes);
                return RegRuOutcomes.ResultForChange(
                    await _api.UpdateContactsAsync(connection, change, ct),
                    RegistrarRefusalReason.ContactInvalid);
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>Reads the WHOIS facts of a domain the account holds.</summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The registrar, the registrant and the dates, or not found when the account does not hold the domain.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The domain is listed without the dates a WHOIS record needs.</exception>
    public async Task<ValueResult<RegistrarWhois, RegistrarRefusalReason>> GetWhoisAsync(
        RegistrarWhoisContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.DomainName,
            async (connection, name) =>
            {
                var domain = await _api.FindDomainAsync(connection, name, ct);
                var contact = domain is null ? null : await _api.GetContactAsync(connection, name, ct);
                if (domain is null || contact is null)
                {
                    return ValueResult<RegistrarWhois, RegistrarRefusalReason>.NotFound();
                }

                if (domain.CreatedAt is not { } created || domain.ExpiresAt is not { } expires)
                {
                    throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableWhois);
                }

                var whois = new RegistrarWhois(RegistrarName, RegistrantName(contact), created, expires);
                return ValueResult<RegistrarWhois, RegistrarRefusalReason>.Done(whois);
            },
            ValueResult<RegistrarWhois, RegistrarRefusalReason>.Refused,
            ValueResult<RegistrarWhois, RegistrarRefusalReason>.NotFound);
    }

    /// <summary>
    /// Reads the domains of the account for an import. REG.RU lists the whole account in one answer and documents no
    /// paging parameter, so the list is one page and has no next one. A service whose domain is not registered yet, or
    /// that REG.RU shows in a state the plugin does not know, is not a domain the account holds and is left out.
    /// </summary>
    /// <param name="context">The account and the cursor.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The page. A cursor is refused as <see cref="RegistrarRefusalReason.Other"/>, because the plugin never hands one
    /// out.
    /// </returns>
    public async Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        if (context.Cursor is not null)
        {
            return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        return await _runner.RunAsync(
            context.Connection,
            async connection =>
            {
                var domains = await _api.ListDomainsAsync(connection, ct);
                IReadOnlyList<RegistrarListedDomain> listed =
                [
                    .. domains.Where(domain => domain.IsHeld).Select(domain => new RegistrarListedDomain(
                        new RegistrarDomain(domain.Name, domain.Name),
                        domain.ExpiresAt)),
                ];
                return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Done(
                    new RegistrarDomainPage(listed, null));
            },
            ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Refused);
    }

    /// <summary>Reads the DNSSEC delegation signer records of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, an empty list when DNSSEC is off, or not found when the account does not hold the domain.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>> GetDnssecAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var read = await _api.GetDnssecAsync(connection, name, ct);
                if (read.Value is { } records)
                {
                    return ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.Done(records);
                }

                return read.Outcome == RegRuOutcome.NotFound
                    ? ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.NotFound()
                    : ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.Refused(
                        RegistrarRefusalReason.Other);
            },
            ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.Refused,
            ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.NotFound);
    }

    /// <summary>
    /// Replaces the DNSSEC delegation signer records of a domain; an empty set turns DNSSEC off. A domain that uses the
    /// nameservers of REG.RU has its keys managed there, so a set cannot be written to it and the request is refused as
    /// <see cref="RegistrarRefusalReason.NameserverInvalid"/>.
    /// </summary>
    /// <param name="context">The account, the domain and the complete set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, already applied when the set is already in place, not found, or a refusal.</returns>
    public async Task<ActionResult> SetDnssecAsync(RegistrarDnssecContext context, CancellationToken ct)
    {
        if (!context.Records.All(IsUsable))
        {
            return ActionResult.Refused(RegistrarRefusalReason.Other);
        }

        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var read = await _api.GetDnssecAsync(connection, name, ct);
                if (read.Value is not { } current)
                {
                    return RegRuOutcomes.ResultForChange(read.Outcome, RegistrarRefusalReason.Other);
                }

                if (SameSet(current, context.Records))
                {
                    return ActionResult.AlreadyDone();
                }

                return RegRuOutcomes.ResultForChange(
                    await _api.SetDnssecAsync(connection, name, context.Records, ct),
                    RegistrarRefusalReason.Other);
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>
    /// Pairs each wanted nameserver with the addresses REG.RU lists for it. Only a nameserver under the domain itself
    /// needs addresses, so the list is read only when the wanted list holds one.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="wanted">The names the host asks for, in order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The nameservers in order, each with the addresses REG.RU lists for it, which may be none.</returns>
    private async Task<IReadOnlyList<RegRuNameserverHost>> WithListedAddressesAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        IReadOnlyList<string> wanted,
        CancellationToken ct)
    {
        var suffix = $".{domain.Full}";
        if (!wanted.Any(name => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
        {
            return [.. wanted.Select(name => new RegRuNameserverHost(name, []))];
        }

        var listed = (await _api.GetNameserversAsync(connection, domain, ct)).Value ?? [];
        return
        [
            .. wanted.Select(name => new RegRuNameserverHost(
                name,
                listed.FirstOrDefault(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?.Addresses ?? [])),
        ];
    }

    /// <summary>Tells whether a delegation signer record has what REG.RU needs to write it.</summary>
    /// <param name="record">The record.</param>
    /// <returns><see langword="true"/> when the key tag is in range and the digest is hexadecimal.</returns>
    private static bool IsUsable(RegistrarDsRecord record)
    {
        return record.KeyTag is >= 0 and <= ushort.MaxValue
            && record.Algorithm >= 0
            && record.DigestType >= 0
            && record.Digest.Length > 0
            && record.Digest.All(Uri.IsHexDigit);
    }

    /// <summary>Tells whether two sets of delegation signer records hold the same records, in any order.</summary>
    /// <param name="current">The records the domain has.</param>
    /// <param name="wanted">The records the host asks for.</param>
    /// <returns><see langword="true"/> when nothing would change.</returns>
    private static bool SameSet(IReadOnlyList<RegistrarDsRecord> current, IReadOnlyList<RegistrarDsRecord> wanted)
    {
        static string Key(RegistrarDsRecord record)
        {
            return $"{record.KeyTag} {record.Algorithm} {record.DigestType} {record.Digest.ToUpperInvariant()}";
        }

        return current.Select(Key).Order(StringComparer.Ordinal)
            .SequenceEqual(wanted.Select(Key).Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }

    /// <summary>Writes the registrant of a WHOIS answer: the organisation, or the person.</summary>
    /// <param name="contact">The registrant contact.</param>
    /// <returns>The name; personal data, so it is never logged.</returns>
    private static string RegistrantName(RegistrarContact contact)
    {
        return RegRuExtendedAttributes.IsOrganization(contact)
            ? contact.Organization ?? string.Empty
            : $"{contact.FirstName} {contact.LastName}".Trim();
    }
}
