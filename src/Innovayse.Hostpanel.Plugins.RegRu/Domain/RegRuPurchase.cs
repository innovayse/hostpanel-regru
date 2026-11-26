using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>An order at REG.RU: a registration or an incoming transfer of a domain.</summary>
/// <param name="Kind">What is bought.</param>
/// <param name="Domain">The domain.</param>
/// <param name="Years">The term in years, at least 1.</param>
/// <param name="Contact">The registrant contact. Personal data.</param>
/// <param name="Roles">
/// The contacts of the administrative, technical and billing roles that differ from the registrant; a role without one
/// takes the registrant. Only the international zones have these roles.
/// </param>
/// <param name="Attributes">
/// The extended attributes of the zone (the Russian details, or the registry data an international zone asks for), by the
/// names REG.RU gives them.
/// </param>
/// <param name="AuthCode">The authorization code of a transfer, or <see langword="null"/> for a registration. Secret.</param>
/// <param name="Nameservers">The nameservers of the order, or an empty list for the defaults of REG.RU.</param>
public sealed record RegRuPurchase(
    RegRuPurchaseKind Kind,
    RegRuDomainName Domain,
    int Years,
    RegistrarContact Contact,
    RegistrarRoleContacts Roles,
    IReadOnlyDictionary<string, string> Attributes,
    string? AuthCode,
    IReadOnlyList<string> Nameservers)
{
    /// <summary>
    /// Prints the record without its authorization code, so the generated <c>ToString</c> never reveals it. The contact
    /// and the attributes print as a count or masked.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Kind = ").Append(Kind);
        builder.Append(", Domain = ").Append(Domain);
        builder.Append(", Years = ").Append(Years);
        builder.Append(", Contact = ").Append(Contact);
        builder.Append(", Attributes = ").Append(Attributes.Count);
        builder.Append(", AuthCode = ").Append(AuthCode is null ? "null" : SecretMask.Text);
        builder.Append(", Nameservers = ").Append(Nameservers.Count);
        return true;
    }
}
