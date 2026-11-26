using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>A domain as the account of REG.RU holds it: one entry of the service list or of a service lookup.</summary>
/// <param name="Name">The domain name in the normalized form the plugin works with.</param>
/// <param name="State">The state of the service, from the state letter REG.RU gives.</param>
/// <param name="CreatedAt">
/// When the domain was registered, or <see langword="null"/> when REG.RU did not say or the date could not be read.
/// </param>
/// <param name="ExpiresAt">
/// When the registration ends, or <see langword="null"/> when REG.RU did not say or the date could not be read.
/// </param>
public sealed record RegRuDomain(string Name, RegRuServiceState State, DateTimeOffset? CreatedAt, DateTimeOffset? ExpiresAt)
{
    /// <summary>
    /// Gets a value indicating whether the registration is complete and the domain is the account's: live or suspended.
    /// An order whose state is still <see cref="RegRuServiceState.Inactive"/> is not finished.
    /// </summary>
    public bool IsHeld => State is RegRuServiceState.Active or RegRuServiceState.Suspended;
}
