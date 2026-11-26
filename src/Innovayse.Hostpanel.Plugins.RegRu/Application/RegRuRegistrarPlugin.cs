using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// The REG.RU domain registrar plugin: the entry point named in <c>plugin.json</c>. It implements the domain operations
/// of <see cref="IRegistrarOperationsPlugin"/>, the WHOIS lookup of <see cref="IRegistrarWhoisPlugin"/>, the domain list
/// of <see cref="IRegistrarDomainListPlugin"/>, the DNSSEC records of <see cref="IRegistrarDnssecPlugin"/>, the name
/// suggestions of <see cref="IRegistrarSuggestionsPlugin"/>, the balance of <see cref="IRegistrarBalancePlugin"/> and
/// the nameserver hosts under a domain of <see cref="IRegistrarChildNameserversPlugin"/>, and reports its connection
/// state through <see cref="IPluginStatus"/>. It is the one place that composes the Infrastructure client, since the host
/// builds the plugin from its configuration and its transport.
/// </summary>
/// <remarks>
/// The plugin keeps no state. The account arrives with each call and REG.RU takes its login and password with every
/// request, so there is no session and no token to keep. A refusal, a domain the account does not hold and an operation
/// REG.RU does not have are outcomes; the plugin throws only when it does not know what happened. REG.API 2 has no call
/// that reads the authorization code of a domain, none for the registrar lock and none that prepares a transfer out, so
/// the plugin answers not supported for <see cref="GetEppCodeAsync"/>, <see cref="SetRegistrarLockAsync"/> and
/// <see cref="InitiateOutgoingTransferAsync"/>. It does not implement <see cref="IRegistrarEmailForwardingPlugin"/>,
/// <see cref="IRegistrarDnsManagementPlugin"/> or <see cref="IRegistrarRestorePlugin"/>, because the API has no e-mail
/// forwarding, no switch of DNS hosting and no restore of a deleted domain. A secret, a contact detail and the text of
/// REG.RU never reach a result, a log line or an exception message.
/// </remarks>
public sealed class RegRuRegistrarPlugin : RegistrarProviderBase,
    IRegistrarOperationsPlugin,
    IRegistrarWhoisPlugin,
    IRegistrarDomainListPlugin,
    IRegistrarDnssecPlugin,
    IRegistrarSuggestionsPlugin,
    IRegistrarBalancePlugin,
    IRegistrarChildNameserversPlugin,
    IPluginStatus
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "regru";

    /// <summary>The sales and renewal operations.</summary>
    private readonly RegRuOrderOperations _orders;

    /// <summary>The operations on a domain the account holds.</summary>
    private readonly RegRuDomainOperations _domains;

    /// <summary>The operations on the DNS zone.</summary>
    private readonly RegRuZoneOperations _zones;

    /// <summary>The reads about the offer of REG.RU.</summary>
    private readonly RegRuCatalogOperations _catalog;

    /// <summary>Stands in front of every operation and tests the account.</summary>
    private readonly RegRuCallRunner _runner;

    /// <summary>Initializes the plugin; the host builds it from its configuration and its transport.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the REG.RU client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches REG.RU.</param>
    public RegRuRegistrarPlugin(
        IConfiguration configuration,
        ILogger<RegRuRegistrarPlugin> logger,
        IPanelTransport transport)
        : this(configuration, logger, transport, RegRuLimits.ResponseDeadline, TimeProvider.System)
    {
    }

    /// <summary>Initializes the plugin with the deadline and the clock chosen by the caller.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the REG.RU client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches REG.RU.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    /// <param name="time">The clock the deadline of a call runs on.</param>
    internal RegRuRegistrarPlugin(
        IConfiguration configuration,
        ILogger<RegRuRegistrarPlugin> logger,
        IPanelTransport transport,
        TimeSpan deadline,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        var http = new RegRuHttp(transport, deadline, time);
        var api = new RegRuApiClient(http, logger);
        _runner = new RegRuCallRunner(api, logger);
        _orders = new RegRuOrderOperations(api, _runner, logger);
        _domains = new RegRuDomainOperations(api, _runner, logger);
        _zones = new RegRuZoneOperations(api, _runner);
        _catalog = new RegRuCatalogOperations(api, _runner);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        return _orders.CheckAvailabilityAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        return _orders.RegisterAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        return _orders.TransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        return _orders.RenewAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _orders.CheckDomainActiveAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <c>domain/cancel_transfer</c>, which REG.RU lists for partner accounts only; any other account is refused as
    /// <see cref="RegistrarRefusalReason.AccessDenied"/>.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> CancelTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _domains.CancelTransferAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>REG.RU documents no call that prepares a domain for a transfer out; its support or panel does it.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    /// <remarks>REG.RU documents no call that reads the authorization code of a domain.</remarks>
    public Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return Task.FromResult(ValueResult<RegistrarEppCode, RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        return _domains.SetNameserversAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _domains.SetAutoRenewAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>Only the Russian zones have the switch; every other domain answers not supported.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _domains.SetWhoisPrivacyAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>REG.RU documents no call for the registrar lock of a domain.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    /// <remarks>International zones only; <c>domain/register_ns</c>.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> CreateChildNameserverAsync(
        RegistrarChildNameserverContext context,
        CancellationToken ct)
    {
        return _domains.CreateChildNameserverAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>International zones only; <c>domain/update_nss</c> with the addresses of the host.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateChildNameserverAsync(
        RegistrarChildNameserverContext context,
        CancellationToken ct)
    {
        return _domains.UpdateChildNameserverAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>International zones only; <c>domain/delete_ns</c>.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteChildNameserverAsync(
        RegistrarChildNameserverRemovalContext context,
        CancellationToken ct)
    {
        return _domains.DeleteChildNameserverAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _domains.GetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        return _domains.SetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _zones.GetDnsRecordsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        return _zones.AddDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        return _zones.UpdateDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        return _zones.DeleteDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        return _catalog.GetTldPricingAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        return _domains.ListDomainsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        return _runner.TestConnectionAsync(context.Connection, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarWhois, RegistrarRefusalReason>> GetWhoisAsync(
        RegistrarWhoisContext context,
        CancellationToken ct)
    {
        return _domains.GetWhoisAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>> GetDnssecAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _domains.GetDnssecAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetDnssecAsync(
        RegistrarDnssecContext context,
        CancellationToken ct)
    {
        return _domains.SetDnssecAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>> GetSuggestionsAsync(
        RegistrarSuggestionsContext context,
        CancellationToken ct)
    {
        return _catalog.GetSuggestionsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarBalance, RegistrarRefusalReason>> GetBalanceAsync(
        RegistrarBalanceContext context,
        CancellationToken ct)
    {
        return _catalog.GetBalanceAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads the saved settings, because the status check has no connection to take them from, and checks the account
    /// with them. The detail never carries the login, the password or a word REG.RU wrote.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        var connection = new RegistrarConnection(
            GetConfig(RegRuConfigKeys.Username),
            GetConfig(RegRuConfigKeys.Password),
            GetConfig(RegRuConfigKeys.ApiUrl),
            null,
            false);
        var state = await _runner.CheckAsync(connection, ct);
        return RegRuStatusReports.From(state);
    }
}
