using System.Text.Json;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// The envelope every answer of REG.API 2 comes in: <c>result</c> says whether the call worked, <c>answer</c> holds what
/// it returns and <c>error_code</c> says what failed. The envelope owns the parsed document, so the caller disposes it.
/// </summary>
/// <remarks>
/// A failure whose result is not known never leaves this type as an outcome: a refused login, address or account, a
/// rate limit, a failure of REG.RU and a wrong route are thrown by <see cref="Read"/> through
/// <see cref="RegRuErrors.ThrowIfNotSettled"/>. What remains is a failure that settles what happened, whose code the
/// caller maps with <see cref="RegRuErrors.OutcomeFor"/>.
/// </remarks>
internal sealed class RegRuEnvelope : IDisposable
{
    /// <summary>The parsed body, which the answer element points into.</summary>
    private readonly JsonDocument _document;

    /// <summary>Initializes a new instance of the <see cref="RegRuEnvelope"/> class.</summary>
    /// <param name="document">The parsed body.</param>
    /// <param name="errorCode">The code of the failure, or <see langword="null"/> when the call worked.</param>
    private RegRuEnvelope(JsonDocument document, string? errorCode)
    {
        _document = document;
        ErrorCode = errorCode;
    }

    /// <summary>Gets a value indicating whether the call worked.</summary>
    public bool IsSuccess => ErrorCode is null;

    /// <summary>Gets the code of the failure, or <see langword="null"/> when the call worked.</summary>
    public string? ErrorCode { get; }

    /// <summary>
    /// Gets the answer of the call, or an element with no value (<see cref="JsonValueKind.Undefined"/>) when the call
    /// returned none, as <c>nop</c> and the switches do.
    /// </summary>
    public JsonElement Answer => RegRuJson.TryGet(_document.RootElement, RegRuMembers.Answer, out var answer)
        ? answer
        : default;

    /// <summary>Reads an answer.</summary>
    /// <param name="reply">What REG.RU answered.</param>
    /// <returns>The envelope; the caller disposes it.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">
    /// The status is not a success, the body is not the envelope, the login or the address was refused, or the route is
    /// wrong.
    /// </exception>
    /// <exception cref="RegRuUnavailableException">REG.RU limited the rate or failed inside.</exception>
    public static RegRuEnvelope Read(RegRuReply reply)
    {
        if (!RegRuStatuses.IsSuccess(reply.Status))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnexpectedStatus, (int)reply.Status);
        }

        var document = RegRuJson.Parse(reply.Body);
        try
        {
            var result = RegRuJson.ReadString(document.RootElement, RegRuMembers.Result);
            if (result == RegRuMembers.Success)
            {
                return new RegRuEnvelope(document, null);
            }

            if (result != RegRuMembers.Error)
            {
                throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.NotApi);
            }

            var code = RegRuJson.ReadString(document.RootElement, RegRuMembers.ErrorCode) ?? string.Empty;
            RegRuErrors.ThrowIfNotSettled(code);
            return new RegRuEnvelope(document, code);
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _document.Dispose();
    }
}
