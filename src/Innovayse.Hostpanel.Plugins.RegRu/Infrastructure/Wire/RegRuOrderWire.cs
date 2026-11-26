using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>
/// The parameters of <c>domain/create</c> and <c>domain/transfer</c>. The contacts are personal data and the
/// authorization code is a secret, so the generated <c>ToString</c> prints neither.
/// </summary>
/// <param name="DomainName">The domain name in its ASCII form.</param>
/// <param name="Period">The term in years.</param>
/// <param name="Contacts">The contacts by the field names REG.RU gives them.</param>
/// <param name="Nss">The nameservers by the names REG.RU gives them, or <see langword="null"/> for its own.</param>
/// <param name="Authinfo">The authorization code of a transfer, or <see langword="null"/> for a registration.</param>
internal sealed record RegRuOrderWire(
    string DomainName,
    int Period,
    IReadOnlyDictionary<string, string> Contacts,
    IReadOnlyDictionary<string, string>? Nss,
    string? Authinfo)
{
    /// <summary>
    /// Prints the record without its contacts and its code, so the generated <c>ToString</c> never reveals them.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Period = ").Append(Period);
        builder.Append(", Contacts = ").Append(SecretMask.Text);
        builder.Append(", Authinfo = ").Append(Authinfo is null ? "null" : SecretMask.Text);
        return true;
    }
}
