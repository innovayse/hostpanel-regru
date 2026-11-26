using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// Turns what the connection check found into the report the admin sees on the Integrations page. The detail of a report
/// is a key of the manifest locales (<c>plugin.json</c>, in English, Russian and Armenian), not a sentence: the host
/// resolves it in the language of the admin, as it does a setting label. A detail never carries a login, a password or
/// a word REG.RU wrote.
/// </summary>
internal static class RegRuStatusReports
{
    /// <summary>The locale key of the sentence that says REG.RU accepted the login and the password.</summary>
    public const string Connected = "status.connected";

    /// <summary>
    /// The locale key of the sentence that says the login or the password is missing, or the saved address is not an
    /// https address.
    /// </summary>
    public const string NotConfigured = "status.notConfigured";

    /// <summary>The locale key of the sentence that says REG.RU refused the login or the password.</summary>
    public const string CredentialRefused = "status.credentialRefused";

    /// <summary>
    /// The locale key of the sentence that says REG.RU refused the address of the server, which is not in the API settings
    /// of the account.
    /// </summary>
    public const string AddressNotAllowed = "status.addressNotAllowed";

    /// <summary>
    /// The locale key of the sentence that says REG.RU knows the account but does not let it use the API: it is blocked or
    /// its API access is off.
    /// </summary>
    public const string AccountNotPermitted = "status.accountNotPermitted";

    /// <summary>The locale key of the sentence that says REG.RU gave no usable answer.</summary>
    public const string Unreachable = "status.unreachable";

    /// <summary>Builds the report of a connection check.</summary>
    /// <param name="state">What the check found.</param>
    /// <returns>Healthy for an account that works, otherwise unavailable; the detail is a locale key.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The state is not known.</exception>
    public static PluginStatusReport From(RegRuConnectionState state)
    {
        return state switch
        {
            RegRuConnectionState.Connected => new PluginStatusReport(PluginHealth.Healthy, Connected),
            RegRuConnectionState.NotConfigured => new PluginStatusReport(PluginHealth.Unavailable, NotConfigured),
            RegRuConnectionState.CredentialRefused =>
                new PluginStatusReport(PluginHealth.Unavailable, CredentialRefused),
            RegRuConnectionState.AddressNotAllowed =>
                new PluginStatusReport(PluginHealth.Unavailable, AddressNotAllowed),
            RegRuConnectionState.AccountNotPermitted =>
                new PluginStatusReport(PluginHealth.Unavailable, AccountNotPermitted),
            RegRuConnectionState.Unreachable => new PluginStatusReport(PluginHealth.Unavailable, Unreachable),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "The state is not known."),
        };
    }
}
