using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>
/// The parameters of <c>domain/update_contacts</c>. The contacts are personal data, so the generated <c>ToString</c>
/// prints them masked.
/// </summary>
/// <param name="Domains">The domain to change.</param>
/// <param name="Contacts">The contacts by the field names REG.RU gives them.</param>
internal sealed record RegRuContactsWire(
    IReadOnlyList<RegRuDomainRefWire> Domains,
    IReadOnlyDictionary<string, string> Contacts)
{
    /// <summary>Prints the record without its contacts, so the generated <c>ToString</c> never reveals them.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Contacts = ").Append(SecretMask.Text);
        return true;
    }
}
