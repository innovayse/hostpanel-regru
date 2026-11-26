using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// Reads the calendar days REG.RU answers with, such as <c>2027-03-15</c>. The one rule for it: the invariant culture,
/// so the language of the caller never decides how a date is read, and UTC for a date that names no offset, so the same
/// text is the same moment on every host.
/// </summary>
public static class RegRuDate
{
    /// <summary>Reads a date.</summary>
    /// <param name="raw">The text REG.RU sent; may be absent or malformed.</param>
    /// <returns>The moment, or <see langword="null"/> when the text is absent or is not a date.</returns>
    public static DateTimeOffset? Parse(string? raw)
    {
        var read = DateTimeOffset.TryParse(
            raw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var parsed);
        return read ? parsed : null;
    }
}
