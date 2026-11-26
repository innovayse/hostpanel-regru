using Innovayse.Hostpanel.Plugins.RegRu.Domain;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// Builds the connection from what the administrator saved. The address rule lives here and not in the domain, because
/// reading an address is a transport concern.
/// </summary>
internal static class RegRuConnectionFactory
{
    /// <summary>The public address of REG.API 2, used when the administrator saved none.</summary>
    public const string DefaultApiUrl = "https://api.reg.ru/api/regru2";

    /// <summary>
    /// Builds the connection. The result is <see langword="null"/> when the account is not complete or the address is
    /// not one a password may be sent to, so nothing is ever sent for such a connection.
    /// </summary>
    /// <param name="username">The saved login of the account, or <see langword="null"/>.</param>
    /// <param name="password">The saved password, or <see langword="null"/>.</param>
    /// <param name="apiUrl">The saved address of the API, or <see langword="null"/> for the public one.</param>
    /// <returns>The connection, or <see langword="null"/> when it cannot be used.</returns>
    public static RegRuConnection? Create(string? username, string? password, string? apiUrl)
    {
        var login = username?.Trim();
        var secret = password?.Trim();
        if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(secret))
        {
            return null;
        }

        var address = string.IsNullOrWhiteSpace(apiUrl) ? DefaultApiUrl : apiUrl.Trim();

        // The password travels to this address, so only a plain https address is accepted: no http, no embedded login.
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return null;
        }

        return new RegRuConnection(login, secret, address.TrimEnd('/'));
    }
}
