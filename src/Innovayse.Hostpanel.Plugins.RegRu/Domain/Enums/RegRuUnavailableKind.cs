namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>
/// Why REG.RU gave no answer the plugin can act on, so whether the call took effect is not known. The values start at 1
/// and 0 is not valid.
/// </summary>
public enum RegRuUnavailableKind
{
    /// <summary>REG.RU limited the rate of the calls (HTTP 429 or one of its rate limit error codes).</summary>
    RateLimited = 1,

    /// <summary>REG.RU failed to serve the call (5xx, or its internal error code).</summary>
    ServerError = 2,

    /// <summary>REG.RU did not answer before the deadline, or answered a request timeout (408).</summary>
    Timeout = 3,

    /// <summary>The transport could not reach REG.RU, or the answer broke off.</summary>
    Unreachable = 4,
}
