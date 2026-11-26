using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// The answer to a read that can be refused: the value, or the outcome that says why there is none. A domain the account
/// does not hold is <see cref="RegRuOutcome.NotFound"/>; a domain whose zone or keys REG.RU does not serve is any other
/// refusal.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="Outcome">Accepted when the value is read, otherwise why it is not.</param>
/// <param name="Value">The value, or <see langword="null"/> when the read was refused.</param>
public sealed record RegRuRead<T>(RegRuOutcome Outcome, T? Value)
    where T : class
{
    /// <summary>Builds the answer of a read that worked.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The answer.</returns>
    public static RegRuRead<T> Found(T value)
    {
        return new RegRuRead<T>(RegRuOutcome.Accepted, value);
    }

    /// <summary>Builds the answer of a read that was refused.</summary>
    /// <param name="outcome">Why there is no value.</param>
    /// <returns>The answer.</returns>
    public static RegRuRead<T> Refused(RegRuOutcome outcome)
    {
        return new RegRuRead<T>(outcome, null);
    }
}
