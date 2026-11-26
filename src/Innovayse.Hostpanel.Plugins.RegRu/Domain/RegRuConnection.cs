using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// Where and how the plugin reaches REG.RU for one call: the login and the password of the account and the address of
/// the API. REG.RU takes both with every request, so no session or token exists to keep.
/// </summary>
/// <param name="Username">The login of the REG.RU account. It names the account, so it prints masked.</param>
/// <param name="Password">
/// The password of the account, or the separate API password the account can set. Secret.
/// </param>
/// <param name="ApiUrl">
/// The base address of the API: absolute, <c>https</c>, with no user information, query or trailing slash. The
/// application layer checks this before it builds the connection.
/// </param>
public sealed record RegRuConnection(string Username, string Password, string ApiUrl)
{
    /// <summary>
    /// Prints the record without its login and password, so the generated <c>ToString</c> never reveals them.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Username = ").Append(SecretMask.Text);
        builder.Append(", Password = ").Append(SecretMask.Text);
        builder.Append(", ApiUrl = ").Append(ApiUrl);
        return true;
    }
}
