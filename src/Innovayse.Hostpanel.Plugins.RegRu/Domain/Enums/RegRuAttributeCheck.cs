namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>
/// What the check of the extended attributes of a contact found. The values start at 1 and 0 is not valid.
/// </summary>
public enum RegRuAttributeCheck
{
    /// <summary>The attributes are what REG.RU takes for the zone, and nothing it needs is missing.</summary>
    Accepted = 1,

    /// <summary>The attributes hold a name REG.RU has no field for, or the zone takes none.</summary>
    Unsupported = 2,

    /// <summary>A required attribute of a Russian zone is missing or blank.</summary>
    Incomplete = 3,
}
