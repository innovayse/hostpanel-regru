using System.Net;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure;

/// <summary>
/// The one place an HTTP status of REG.RU is told what it means. REG.RU answers every call that reached its API with
/// 200 and says in the body whether it worked, so any other status is a failure of the service or of the route.
/// </summary>
internal static class RegRuStatuses
{
    /// <summary>Tells why a status leaves the result of the call unknown.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The kind, or <see langword="null"/> for a status that is an answer to read.</returns>
    public static RegRuUnavailableKind? UnavailableKind(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.TooManyRequests => RegRuUnavailableKind.RateLimited,
            HttpStatusCode.RequestTimeout => RegRuUnavailableKind.Timeout,
            >= HttpStatusCode.InternalServerError => RegRuUnavailableKind.ServerError,
            _ => null,
        };
    }

    /// <summary>Tells whether a status is a success, the only one that carries an answer of the API.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns><see langword="true"/> for a 2xx status.</returns>
    public static bool IsSuccess(HttpStatusCode status)
    {
        return status is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices;
    }
}
