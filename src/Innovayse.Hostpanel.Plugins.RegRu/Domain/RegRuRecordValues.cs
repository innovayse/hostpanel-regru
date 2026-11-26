using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// Reads the value of a record whose parts REG.RU takes as separate fields. The host has one text for a value, so an SRV
/// record is written as <c>weight port target</c> and a CAA record as <c>flags tag value</c>, the order their DNS
/// presentation uses.
/// </summary>
public static class RegRuRecordValues
{
    /// <summary>Splits the value of an SRV record.</summary>
    /// <param name="value">The value, <c>weight port target</c>.</param>
    /// <param name="weight">The weight.</param>
    /// <param name="port">The port.</param>
    /// <param name="target">The target host.</param>
    /// <returns><see langword="true"/> when the value has the three parts and the first two are whole numbers.</returns>
    public static bool TryReadSrv(string value, out int weight, out int port, out string target)
    {
        weight = 0;
        port = 0;
        target = string.Empty;
        var parts = value.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 3)
        {
            return false;
        }

        target = parts[2];
        return int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out weight)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out port);
    }

    /// <summary>Splits the value of a CAA record.</summary>
    /// <param name="value">The value, <c>flags tag value</c>; the last part may hold spaces and quotes.</param>
    /// <param name="flags">The flags, zero or 128.</param>
    /// <param name="tag">The tag, for example <c>issue</c>.</param>
    /// <param name="authority">The value of the record, without the quotes around it.</param>
    /// <returns><see langword="true"/> when the value has the three parts and the flags are a whole number.</returns>
    public static bool TryReadCaa(string value, out int flags, out string tag, out string authority)
    {
        flags = 0;
        tag = string.Empty;
        authority = string.Empty;
        var parts = value.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 3)
        {
            return false;
        }

        tag = parts[1];
        authority = parts[2].Trim('"');
        return int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out flags);
    }
}
