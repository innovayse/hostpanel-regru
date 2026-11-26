namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>domain/update_private_person_flag</c>.</summary>
/// <param name="Domains">The domain to change.</param>
/// <param name="PrivatePersonFlag">One to hide the contact data of a person in WHOIS, zero to show it.</param>
internal sealed record RegRuPrivacyWire(IReadOnlyList<RegRuDomainRefWire> Domains, int PrivatePersonFlag);
