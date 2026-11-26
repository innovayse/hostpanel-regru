using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// REG.RU gave no answer the plugin can act on: it limited the rate, failed, did not answer in time or could not be
/// reached. Whether the call took effect is not known, so the plugin throws and the host retries. The message is a
/// fixed phrase for the kind, with the status number when there was one; it never holds the cause of a transport
/// failure, because that text can name the address that was called.
/// </summary>
public sealed class RegRuUnavailableException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="RegRuUnavailableException"/> class.</summary>
    /// <param name="kind">Why no answer came.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when no answer arrived.</param>
    public RegRuUnavailableException(RegRuUnavailableKind kind, int? status = null)
        : base(Describe(kind, status))
    {
        Kind = kind;
        Status = status;
    }

    /// <summary>Gets why no answer came.</summary>
    public RegRuUnavailableKind Kind { get; }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when no answer arrived.</summary>
    public int? Status { get; }

    /// <summary>Writes the message.</summary>
    /// <param name="kind">Why no answer came.</param>
    /// <param name="status">The status, or <see langword="null"/>.</param>
    /// <returns>The phrase of the kind, followed by the status when there is one.</returns>
    private static string Describe(RegRuUnavailableKind kind, int? status)
    {
        var phrase = kind switch
        {
            RegRuUnavailableKind.RateLimited => "REG.RU limited the rate of the calls.",
            RegRuUnavailableKind.ServerError => "REG.RU failed to serve the call.",
            RegRuUnavailableKind.Timeout => "REG.RU did not answer in time.",
            RegRuUnavailableKind.Unreachable => "REG.RU could not be reached.",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind is not known."),
        };

        return status is { } code ? $"{phrase} HTTP {code}." : phrase;
    }
}
