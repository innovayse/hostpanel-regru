using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>
/// The two typed failures of REG.RU: each kind has its own fixed phrase, the status number is the only detail, and a
/// kind that does not exist is a fault.
/// </summary>
public sealed class RegRuFailureExceptionTests
{
    /// <summary>Every kind of unavailable failure has a fixed phrase, and a status is appended as a number.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="status">The status, or <see langword="null"/>.</param>
    /// <param name="expected">The expected message.</param>
    [Theory]
    [InlineData(RegRuUnavailableKind.RateLimited, 429, "REG.RU limited the rate of the calls. HTTP 429.")]
    [InlineData(RegRuUnavailableKind.ServerError, 502, "REG.RU failed to serve the call. HTTP 502.")]
    [InlineData(RegRuUnavailableKind.Timeout, null, "REG.RU did not answer in time.")]
    [InlineData(RegRuUnavailableKind.Unreachable, null, "REG.RU could not be reached.")]
    public void Unavailable_HasAFixedPhrasePerKind(RegRuUnavailableKind kind, int? status, string expected)
    {
        var exception = new RegRuUnavailableException(kind, status);

        exception.Message.Should().Be(expected);
        exception.Kind.Should().Be(kind);
        exception.Status.Should().Be(status);
        exception.InnerException.Should().BeNull();
    }

    /// <summary>Every kind of unexpected answer has a fixed phrase, and a status is appended as a number.</summary>
    /// <param name="kind">The kind.</param>
    [Theory]
    [InlineData(RegRuUnexpectedKind.NotApi)]
    [InlineData(RegRuUnexpectedKind.TooLarge)]
    [InlineData(RegRuUnexpectedKind.WrongHost)]
    [InlineData(RegRuUnexpectedKind.UnexpectedStatus)]
    [InlineData(RegRuUnexpectedKind.NoProofOfPurchase)]
    [InlineData(RegRuUnexpectedKind.DnssecInProgress)]
    [InlineData(RegRuUnexpectedKind.AddressNotAllowed)]
    [InlineData(RegRuUnexpectedKind.UnreadableList)]
    [InlineData(RegRuUnexpectedKind.UnreadableAnswer)]
    [InlineData(RegRuUnexpectedKind.UnreadableWhois)]
    [InlineData(RegRuUnexpectedKind.UnreadableZone)]
    [InlineData(RegRuUnexpectedKind.UnreadableDnssec)]
    [InlineData(RegRuUnexpectedKind.AccessRefused)]
    [InlineData(RegRuUnexpectedKind.SettingsNotApplied)]
    public void Unexpected_HasAFixedPhrasePerKind(RegRuUnexpectedKind kind)
    {
        var plain = new RegRuUnexpectedReplyException(kind);
        var withStatus = new RegRuUnexpectedReplyException(kind, 405);

        plain.Message.Should().NotBeNullOrWhiteSpace().And.NotContain("HTTP");
        withStatus.Message.Should().Be($"{plain.Message} HTTP 405.");
        withStatus.Kind.Should().Be(kind);
        withStatus.Status.Should().Be(405);
    }

    /// <summary>A kind that does not exist is a fault of the plugin, not a message.</summary>
    [Fact]
    public void AKindThatDoesNotExist_Throws()
    {
        var unavailable = () => new RegRuUnavailableException((RegRuUnavailableKind)99);
        var unexpected = () => new RegRuUnexpectedReplyException((RegRuUnexpectedKind)99);

        unavailable.Should().ThrowExactly<ArgumentOutOfRangeException>();
        unexpected.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }
}
