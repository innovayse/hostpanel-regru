namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Configuration;

/// <summary>
/// The limits the plugin applies to what it reads from REG.RU, so a service that misbehaves cannot hold a call.
/// </summary>
internal static class RegRuLimits
{
    /// <summary>
    /// The most bytes of one answer the plugin reads; a longer answer is not REG.RU's. The price list of every zone and
    /// the whole domain list of a large account are far below it.
    /// </summary>
    public const int MaxResponseBytes = 8 * 1024 * 1024;

    /// <summary>The longest a whole call may take, from the request to the last byte of the answer.</summary>
    public static readonly TimeSpan ResponseDeadline = TimeSpan.FromSeconds(30);
}
