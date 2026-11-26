namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>The switches an order asks to be set on the new domain, after the domain is bought.</summary>
/// <param name="WhoisPrivacy">Whether the contact data is hidden in WHOIS.</param>
/// <param name="AutoRenew">Whether REG.RU renews the domain by itself.</param>
internal sealed record RegRuOrderSwitches(bool WhoisPrivacy, bool AutoRenew)
{
    /// <summary>Gets the switches of an order that asks for none.</summary>
    public static RegRuOrderSwitches None { get; } = new(false, false);
}
