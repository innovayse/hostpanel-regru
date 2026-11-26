using System.Net;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Infrastructure;

/// <summary>
/// The envelope every answer of REG.API 2 comes in: a success, a failure that settles what happened with the code that
/// says what, and the failures whose result is not known, which are thrown with a fixed phrase.
/// </summary>
public sealed class RegRuEnvelopeTests
{
    /// <summary>Wraps a body in an answer with status 200.</summary>
    /// <param name="body">The body.</param>
    /// <returns>The reply.</returns>
    private static RegRuReply Ok(string body)
    {
        return new RegRuReply(HttpStatusCode.OK, body);
    }

    /// <summary>A success carries its answer, and a success without one has an empty answer.</summary>
    [Fact]
    public void Read_OfASuccess_ExposesTheAnswer()
    {
        using var withAnswer = RegRuEnvelope.Read(Ok("""{"result":"success","answer":{"login":"x"}}"""));
        using var without = RegRuEnvelope.Read(Ok("""{"result":"success"}"""));

        withAnswer.IsSuccess.Should().BeTrue();
        withAnswer.ErrorCode.Should().BeNull();
        RegRuJson.ReadString(withAnswer.Answer, "login").Should().Be("x");
        without.IsSuccess.Should().BeTrue();
        without.Answer.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Undefined);
    }

    /// <summary>A failure that settles what happened is read with its code and never its text.</summary>
    [Fact]
    public void Read_OfASettledFailure_ExposesTheCode()
    {
        using var envelope = RegRuEnvelope.Read(
            Ok("""{"result":"error","error_code":"DOMAIN_ALREADY_EXISTS","error_text":"example.am is taken"}"""));

        envelope.IsSuccess.Should().BeFalse();
        envelope.ErrorCode.Should().Be("DOMAIN_ALREADY_EXISTS");
    }

    /// <summary>A refused login, a refused address, a rate limit, an internal error and a wrong route are thrown.</summary>
    /// <param name="code">The error code.</param>
    [Theory]
    [InlineData("PASSWORD_AUTH_FAILED")]
    [InlineData("ACCESS_DENIED_FROM_IP")]
    [InlineData("IP_EXCEEDED_ALLOWED_CONNECTION_RATE")]
    [InlineData("ACCOUNT_EXCEEDED_ALLOWED_CONNECTION_RATE")]
    [InlineData("INTERNAL_API_ERROR")]
    [InlineData("NO_SUCH_COMMAND")]
    public void Read_OfAFailureWhoseResultIsNotKnown_Throws(string code)
    {
        var act = () => RegRuEnvelope.Read(Ok($$"""{"result":"error","error_code":"{{code}}","error_text":"leaky text for example.am"}"""));

        var thrown = act.Should().Throw<Exception>().Which;
        thrown.Should().Match<Exception>(exception => exception is RegRuUnavailableException || exception is RegRuUnexpectedReplyException);
        thrown.Message.Should().NotContain("leaky").And.NotContain("example.am");
    }

    /// <summary>Each of those failures is thrown as the kind that says what it is.</summary>
    [Fact]
    public void Read_ThrowsTheKindThatSaysWhatTheFailureIs()
    {
        static Exception Thrown(string code)
        {
            var act = () => RegRuEnvelope.Read(
                new RegRuReply(HttpStatusCode.OK, $$"""{"result":"error","error_code":"{{code}}"}"""));
            return act.Should().Throw<Exception>().Which;
        }

        ((RegRuUnexpectedReplyException)Thrown("PASSWORD_AUTH_FAILED")).Kind.Should().Be(RegRuUnexpectedKind.AccessRefused);
        ((RegRuUnexpectedReplyException)Thrown("ACCESS_DENIED_FROM_IP")).Kind.Should().Be(RegRuUnexpectedKind.AddressNotAllowed);
        ((RegRuUnexpectedReplyException)Thrown("NO_SUCH_COMMAND")).Kind.Should().Be(RegRuUnexpectedKind.UnexpectedStatus);
        ((RegRuUnavailableException)Thrown("IP_EXCEEDED_ALLOWED_CONNECTION_RATE")).Kind.Should().Be(RegRuUnavailableKind.RateLimited);
        ((RegRuUnavailableException)Thrown("ACCOUNT_EXCEEDED_ALLOWED_CONNECTION_RATE")).Kind.Should().Be(RegRuUnavailableKind.RateLimited);
        ((RegRuUnavailableException)Thrown("INTERNAL_API_ERROR")).Kind.Should().Be(RegRuUnavailableKind.ServerError);
    }

    /// <summary>A body that is not the envelope is not the API, whatever its status says.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("")]
    [InlineData("<html>Maintenance</html>")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"result":"maybe"}""")]
    [InlineData("""{"answer":{}}""")]
    public void Read_OfABodyThatIsNotTheEnvelope_Throws(string body)
    {
        var act = () => RegRuEnvelope.Read(Ok(body));

        act.Should().ThrowExactly<RegRuUnexpectedReplyException>().Which.Kind.Should().Be(RegRuUnexpectedKind.NotApi);
    }

    /// <summary>A status that is not a success settles nothing, and the body is not read.</summary>
    [Fact]
    public void Read_OfAStatusThatIsNotASuccess_Throws()
    {
        var act = () => RegRuEnvelope.Read(new RegRuReply(HttpStatusCode.NotFound, """{"result":"success"}"""));

        var thrown = act.Should().ThrowExactly<RegRuUnexpectedReplyException>().Which;
        thrown.Kind.Should().Be(RegRuUnexpectedKind.UnexpectedStatus);
        thrown.Status.Should().Be(404);
    }

    /// <summary>The table of codes maps what settles a refusal and leaves any other code as a refusal nobody named.</summary>
    /// <param name="code">The code.</param>
    /// <param name="outcome">The outcome.</param>
    [Theory]
    [InlineData("DOMAIN_NOT_FOUND", RegRuOutcome.NotFound)]
    [InlineData("SERVICE_NOT_FOUND", RegRuOutcome.NotFound)]
    [InlineData("DOMAIN_ALREADY_EXISTS", RegRuOutcome.DomainUnavailable)]
    [InlineData("INVALID_DOMAIN_NAME", RegRuOutcome.InvalidName)]
    [InlineData("INVALID_DOMAIN_NAME_FORMAT", RegRuOutcome.InvalidName)]
    [InlineData("INVALID_CONTACTS", RegRuOutcome.ContactInvalid)]
    [InlineData("PARAMETER_INCORRECT", RegRuOutcome.Rejected)]
    [InlineData("INVALID_ZONE_RECORD_TYPE", RegRuOutcome.Rejected)]
    [InlineData("INVALID_ACTION", RegRuOutcome.Rejected)]
    [InlineData("INVALID_NSS", RegRuOutcome.NameserversInvalid)]
    [InlineData("DOMAIN_USES_REGRU_NSS", RegRuOutcome.UsesRegRuNameservers)]
    [InlineData("NOT_TRANSFERED_DOMAIN_STATUS", RegRuOutcome.NotAllowed)]
    [InlineData("DATA_IS_READ_ONLY", RegRuOutcome.NotAllowed)]
    [InlineData("A_CODE_NOBODY_NAMED", RegRuOutcome.Declined)]
    [InlineData("", RegRuOutcome.Declined)]
    public void OutcomeFor_MapsTheCode(string code, RegRuOutcome outcome)
    {
        RegRuErrors.OutcomeFor(code).Should().Be(outcome);
    }
}
