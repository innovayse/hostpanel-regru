using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure;

/// <summary>
/// The one place a request leaves for REG.RU, always on a client from the transport of the host. The answer is read
/// within limits, so a service that never stops sending cannot exhaust the memory of the host.
/// </summary>
/// <remarks>
/// A function of REG.API 2 is a POST of an <c>application/x-www-form-urlencoded</c> body: the login, the password, the
/// formats and the parameters as one JSON text. The whole call, from the first byte sent to the last byte read, runs
/// under one deadline on an injected clock. An answer longer than <see cref="RegRuLimits.MaxResponseBytes"/>, announced
/// or read, is not read to the end, and an answer that did not come from the host, scheme and port of the request, for
/// example after a redirect, is not trusted. Rate limiting, a request timeout, a server error, a missed deadline and a
/// transport failure, before or while the body is read, leave the result unknown, so they throw a typed exception with a
/// fixed phrase. The exception of the transport is not kept, because its text and its inner exceptions can name the
/// address that was called. Nothing here retries, because the host retries an operation and every operation is
/// idempotent.
/// </remarks>
internal sealed class RegRuHttp
{
    /// <summary>The field that carries the login.</summary>
    private const string UsernameField = "username";

    /// <summary>The field that carries the password.</summary>
    private const string PasswordField = "password";

    /// <summary>The field that says the parameters are JSON.</summary>
    private const string InputFormatField = "input_format";

    /// <summary>The field that carries the parameters.</summary>
    private const string InputDataField = "input_data";

    /// <summary>The field that asks for a JSON answer.</summary>
    private const string OutputFormatField = "output_format";

    /// <summary>The value of both format fields.</summary>
    private const string Json = "json";

    /// <summary>The host's transport, the only way the plugin reaches REG.RU.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The bounded send and read the SDK provides, on the clock the deadline runs on.</summary>
    private readonly PluginHttp _http;

    /// <summary>The longest a whole call may take.</summary>
    private readonly TimeSpan _deadline;

    /// <summary>The clock the deadline runs on, so a test can move it.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="RegRuHttp"/> class.</summary>
    /// <param name="transport">The host's transport; its address guard and no retry rule apply.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    /// <param name="time">The clock the deadline runs on.</param>
    public RegRuHttp(IPanelTransport transport, TimeSpan deadline, TimeProvider time)
    {
        _transport = transport;
        _http = new PluginHttp(time);
        _deadline = deadline;
        _time = time;
    }

    /// <summary>Calls one function and reads the whole answer.</summary>
    /// <param name="connection">The account and the address of the API; its password goes in the body.</param>
    /// <param name="function">The function, for example <c>domain/check</c>.</param>
    /// <param name="inputJson">The parameters as JSON, or <see langword="null"/> for a function without any.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status and the body of an answer that leaves the result known.</returns>
    /// <exception cref="RegRuUnavailableException">
    /// REG.RU limited the rate, timed the request out, failed, could not be reached, broke off the answer, or did not
    /// finish the answer before the deadline.
    /// </exception>
    /// <exception cref="RegRuUnexpectedReplyException">
    /// The answer is longer than the limit, or did not come from the address that was called.
    /// </exception>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    public async Task<RegRuReply> SendAsync(
        RegRuConnection connection,
        string function,
        string? inputJson,
        CancellationToken ct)
    {
        var address = new Uri(RegRuEndpoints.Url(connection, function));
        var started = _time.GetTimestamp();
        try
        {
            // The client is not disposed: the host owns the connection pool behind it.
            var client = _transport.CreateClient();
            using var request = Build(connection, address, inputJson);
            using var response = await _http.SendAsync(client, request, Remaining(started), ct);
            PluginHttp.EnsureFinalHost(response, address);

            if (RegRuStatuses.UnavailableKind(response.StatusCode) is { } kind)
            {
                throw new RegRuUnavailableException(kind, (int)response.StatusCode);
            }

            var bytes = await _http.ReadBoundedAsync(response, RegRuLimits.MaxResponseBytes, Remaining(started), ct);
            return new RegRuReply(response.StatusCode, Encoding.UTF8.GetString(bytes));
        }
        catch (PluginHttpException exception)
        {
            throw Translate(exception);
        }
    }

    /// <summary>Works out how much of the deadline of the call is left.</summary>
    /// <param name="started">The timestamp of the clock when the call began.</param>
    /// <returns>The time left, at least one tick, so a spent deadline fails the next step as a timeout.</returns>
    private TimeSpan Remaining(long started)
    {
        var left = _deadline - _time.GetElapsedTime(started);
        return left > TimeSpan.Zero ? left : TimeSpan.FromTicks(1);
    }

    /// <summary>Maps the fault of the SDK's HTTP helper to the plugin's own error, in this one place.</summary>
    /// <param name="exception">The fault; its message has no address, query or header.</param>
    /// <returns>The exception to throw, without the fault as its cause.</returns>
    private static Exception Translate(PluginHttpException exception)
    {
        return exception.Fault switch
        {
            PluginHttpFault.TooLarge => new RegRuUnexpectedReplyException(RegRuUnexpectedKind.TooLarge),
            PluginHttpFault.UnexpectedHost => new RegRuUnexpectedReplyException(RegRuUnexpectedKind.WrongHost),
            PluginHttpFault.TimedOut => new RegRuUnavailableException(RegRuUnavailableKind.Timeout),
            _ => new RegRuUnavailableException(RegRuUnavailableKind.Unreachable),
        };
    }

    /// <summary>Builds the request of a call.</summary>
    /// <param name="connection">The account; its login and password are the first two fields.</param>
    /// <param name="address">The absolute address of the function.</param>
    /// <param name="inputJson">The parameters as JSON, or <see langword="null"/>.</param>
    /// <returns>The request, which the caller disposes.</returns>
    private static HttpRequestMessage Build(RegRuConnection connection, Uri address, string? inputJson)
    {
        List<KeyValuePair<string, string>> fields =
        [
            new(UsernameField, connection.Username),
            new(PasswordField, connection.Password),
            new(OutputFormatField, Json),
        ];
        if (inputJson is not null)
        {
            fields.Add(new(InputFormatField, Json));
            fields.Add(new(InputDataField, inputJson));
        }

        return new HttpRequestMessage(HttpMethod.Post, address) { Content = new FormUrlEncodedContent(fields) };
    }
}
