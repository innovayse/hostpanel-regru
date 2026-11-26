using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

/// <summary>A request the stand-in REG.RU received.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Url">The absolute address the request was sent to.</param>
/// <param name="Function">The function the address names, for example <c>domain/check</c>.</param>
/// <param name="ContentType">The media type of the body.</param>
/// <param name="Body">The raw body, a form.</param>
/// <param name="Form">The fields of the form.</param>
public sealed record RecordedRequest(
    string Method,
    string Url,
    string Function,
    string ContentType,
    string Body,
    IReadOnlyDictionary<string, string> Form)
{
    /// <summary>Gets the parameters of the call, the JSON the <c>input_data</c> field carries, or <see langword="null"/>.</summary>
    public JsonNode? Input => Form.TryGetValue("input_data", out var json) ? JsonNode.Parse(json) : null;
}
