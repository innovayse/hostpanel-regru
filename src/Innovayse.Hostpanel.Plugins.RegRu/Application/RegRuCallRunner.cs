using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// Stands in front of every operation: it builds the connection from the account the host sent and answers access
/// denied, without any request, for an account that is not complete. An account or an address that REG.RU refuses on the
/// way is the same answer, because a purchase or a change is never answered as done without REG.RU doing it.
/// </summary>
internal sealed class RegRuCallRunner
{
    /// <summary>The door to the REG.RU API.</summary>
    private readonly IRegRuApi _api;

    /// <summary>Structured logger; it is given no account, address or domain.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="RegRuCallRunner"/> class.</summary>
    /// <param name="api">The door to the REG.RU API.</param>
    /// <param name="logger">Structured logger.</param>
    public RegRuCallRunner(IRegRuApi api, ILogger logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>Runs the requests of one operation with the account the host sent.</summary>
    /// <typeparam name="TResult">The result type of the operation.</typeparam>
    /// <param name="registrar">The account the host sent with the operation.</param>
    /// <param name="work">The requests of the operation, run only with a usable account.</param>
    /// <param name="refuse">Builds the result of a refusal from its reason.</param>
    /// <returns>
    /// The result of <paramref name="work"/>, or the refusal built by <paramref name="refuse"/> with
    /// <see cref="RegistrarRefusalReason.AccessDenied"/> when the account is incomplete or REG.RU rejects it or its
    /// address, at the start or on a read in the middle of the operation.
    /// </returns>
    public async Task<TResult> RunAsync<TResult>(
        RegistrarConnection registrar,
        Func<RegRuConnection, Task<TResult>> work,
        Func<RegistrarRefusalReason, TResult> refuse)
    {
        var connection = Connect(registrar);
        if (connection is null)
        {
            _logger.LogWarning("The REG.RU account is not configured; nothing was sent.");
            return refuse(RegistrarRefusalReason.AccessDenied);
        }

        try
        {
            return await work(connection);
        }
        catch (RegRuUnexpectedReplyException ex) when (ex.Kind is RegRuUnexpectedKind.AccessRefused
            or RegRuUnexpectedKind.AddressNotAllowed
            or RegRuUnexpectedKind.NotPermitted)
        {
            // The same answer whether the login was refused, the server is not on the allow list or the account may not use
            // the call: nothing was done.
            _logger.LogWarning("REG.RU refused the account or its address ({Kind}).", ex.Kind);
            return refuse(RegistrarRefusalReason.AccessDenied);
        }
    }

    /// <summary>
    /// Runs the requests of one operation on a domain the host names. The name is normalized first, once, so every
    /// request of the operation uses the one form REG.RU is given and its lists are compared with.
    /// </summary>
    /// <typeparam name="TResult">The result type of the operation.</typeparam>
    /// <param name="registrar">The account the host sent with the operation.</param>
    /// <param name="domainName">The domain name as the host stores it.</param>
    /// <param name="work">The requests of the operation, run only with a usable account and a valid name.</param>
    /// <param name="refuse">Builds the result of a refusal from its reason.</param>
    /// <param name="notFound">Builds the result for a name that is not a domain name.</param>
    /// <returns>
    /// The result of <paramref name="work"/>, <paramref name="notFound"/> without a request for a name that is not valid,
    /// or the refusal of <see cref="RunAsync{TResult}"/> for an account that is incomplete or rejected.
    /// </returns>
    public Task<TResult> RunOnDomainAsync<TResult>(
        RegistrarConnection registrar,
        string domainName,
        Func<RegRuConnection, RegRuDomainName, Task<TResult>> work,
        Func<RegistrarRefusalReason, TResult> refuse,
        Func<TResult> notFound)
    {
        var name = RegRuDomainName.Parse(domainName);
        if (name is null)
        {
            return Task.FromResult(notFound());
        }

        return RunAsync(registrar, connection => work(connection, name), refuse);
    }

    /// <summary>
    /// Checks that the host can use the saved account. Unlike every other operation it answers instead of throwing when
    /// REG.RU cannot be reached.
    /// </summary>
    /// <param name="registrar">The account to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the check found.</returns>
    public async Task<RegRuConnectionState> CheckAsync(RegistrarConnection registrar, CancellationToken ct)
    {
        var connection = Connect(registrar);
        if (connection is null)
        {
            return RegRuConnectionState.NotConfigured;
        }

        try
        {
            await _api.CheckAccountAsync(connection, ct);
            return RegRuConnectionState.Connected;
        }
        catch (RegRuUnexpectedReplyException ex) when (ex.Kind == RegRuUnexpectedKind.AccessRefused)
        {
            _logger.LogWarning("REG.RU rejected the login or the password in the connection test.");
            return RegRuConnectionState.CredentialRefused;
        }
        catch (RegRuUnexpectedReplyException ex) when (ex.Kind == RegRuUnexpectedKind.AddressNotAllowed)
        {
            _logger.LogWarning("REG.RU rejected the address of the server in the connection test.");
            return RegRuConnectionState.AddressNotAllowed;
        }
        catch (RegRuUnexpectedReplyException ex) when (ex.Kind == RegRuUnexpectedKind.NotPermitted)
        {
            _logger.LogWarning("REG.RU does not let the account use the API in the connection test.");
            return RegRuConnectionState.AccountNotPermitted;
        }
        catch (Exception ex) when (ex is RegRuUnavailableException or RegRuUnexpectedReplyException)
        {
            // Only the typed failures of REG.RU read as unreachable, so a bug of the plugin is not hidden behind them.
            // The type is logged and never the text.
            _logger.LogWarning("The REG.RU connection test failed ({ErrorType}).", ex.GetType().Name);
            return RegRuConnectionState.Unreachable;
        }
    }

    /// <summary>Answers the connection test of the host.</summary>
    /// <param name="registrar">The account to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome of the test; REG.RU states no version and no count, so the result has neither.</returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(RegistrarConnection registrar, CancellationToken ct)
    {
        var state = await CheckAsync(registrar, ct);
        return state switch
        {
            RegRuConnectionState.Connected => PanelConnectionTestResult.Connected(null, null),
            RegRuConnectionState.NotConfigured => PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured),
            RegRuConnectionState.CredentialRefused
                or RegRuConnectionState.AddressNotAllowed
                or RegRuConnectionState.AccountNotPermitted =>
                PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed),
            RegRuConnectionState.Unreachable => PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "The state is not known."),
        };
    }

    /// <summary>Builds the connection from the account of the host.</summary>
    /// <param name="registrar">The account the host sent: the login, the password and the address.</param>
    /// <returns>
    /// The connection, or <see langword="null"/> when the account is not complete or its address is not an https
    /// address.
    /// </returns>
    private static RegRuConnection? Connect(RegistrarConnection registrar)
    {
        return RegRuConnectionFactory.Create(registrar.AccountName, registrar.ApiKey, registrar.ApiUrl);
    }
}
