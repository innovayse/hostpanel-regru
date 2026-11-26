namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// The keys of the settings the administrator saves, as <c>plugin.json</c> declares them. The status check reads them
/// because it has no connection to take them from.
/// </summary>
internal static class RegRuConfigKeys
{
    /// <summary>The login of the REG.RU account; the account name of the connection.</summary>
    public const string Username = "username";

    /// <summary>The password of the account or its separate API password; the API key of the connection.</summary>
    public const string Password = "password";

    /// <summary>The address of the API; empty for the public one.</summary>
    public const string ApiUrl = "api_url";
}
