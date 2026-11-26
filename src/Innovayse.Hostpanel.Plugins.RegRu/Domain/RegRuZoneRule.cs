namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// The contact attributes one family of zones takes besides the contact of the SDK, by the names REG.RU gives them.
/// </summary>
/// <param name="Required">The attributes that must be present and not blank.</param>
/// <param name="Optional">The attributes that may be present.</param>
public sealed record RegRuZoneRule(IReadOnlyList<string> Required, IReadOnlyList<string> Optional)
{
    /// <summary>Tells whether the zone takes an attribute.</summary>
    /// <param name="name">The name of the attribute.</param>
    /// <returns><see langword="true"/> when the attribute is required or optional for the zone.</returns>
    public bool Takes(string name)
    {
        return Required.Contains(name, StringComparer.Ordinal) || Optional.Contains(name, StringComparer.Ordinal);
    }

    /// <summary>Tells whether every required attribute is present with a value.</summary>
    /// <param name="attributes">The attributes the host sent.</param>
    /// <returns><see langword="true"/> when nothing required is missing or blank.</returns>
    public bool IsCompleteIn(IReadOnlyDictionary<string, string> attributes)
    {
        return Required.All(name => attributes.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value));
    }
}
