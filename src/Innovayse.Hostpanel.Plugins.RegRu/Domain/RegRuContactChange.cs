using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>A change of the contacts of a domain the account holds.</summary>
/// <param name="Domain">The domain.</param>
/// <param name="Contact">The registrant contact. Personal data.</param>
/// <param name="Roles">
/// The contacts of the administrative, technical and billing roles that differ from the registrant; a role without one
/// takes the registrant. Only the international zones have these roles.
/// </param>
/// <param name="Attributes">
/// The extended attributes of the zone (the Russian details, or the registry data an international zone asks for), by the
/// names REG.RU gives them.
/// </param>
public sealed record RegRuContactChange(
    RegRuDomainName Domain,
    RegistrarContact Contact,
    RegistrarRoleContacts Roles,
    IReadOnlyDictionary<string, string> Attributes);
