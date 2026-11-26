using System.Net;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure;

/// <summary>What REG.RU answered to one request: the status and the body. The body is never logged.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The response body, possibly empty.</param>
internal sealed record RegRuReply(HttpStatusCode Status, string Body);
