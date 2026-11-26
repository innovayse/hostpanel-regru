namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>What REG.RU takes of a list of nameservers, checked once for every operation that sends one.</summary>
public static class RegRuNameservers
{
    /// <summary>
    /// The most nameservers a domain can have at REG.RU: the API names them <c>ns0</c> to <c>ns3</c>.
    /// </summary>
    public const int MaxCount = 4;

    /// <summary>
    /// The nameservers of REG.RU itself, which an order without nameservers of its own is delegated to: its international
    /// zones refuse an order with none, and the same pair is what a domain of its panel starts with.
    /// </summary>
    public static IReadOnlyList<string> Default { get; } = ["ns1.reg.ru", "ns2.reg.ru"];

    /// <summary>Tells whether a list of nameservers can be sent.</summary>
    /// <param name="nameservers">The list the host gave, in order.</param>
    /// <returns>
    /// <see langword="true"/> when the list holds one to <see cref="MaxCount"/> names and none is blank.
    /// </returns>
    public static bool AreSendable(IReadOnlyList<string> nameservers)
    {
        return nameservers.Count is >= 1 and <= MaxCount && nameservers.All(name => !string.IsNullOrWhiteSpace(name));
    }
}
