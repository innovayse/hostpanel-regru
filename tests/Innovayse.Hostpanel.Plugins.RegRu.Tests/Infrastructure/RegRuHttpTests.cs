using System.Net;
using System.Net.Mime;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Infrastructure;

/// <summary>
/// The one place a request leaves for REG.RU: what a transport failure turns into, the deadline on an injected clock,
/// the size bound, the check of the address an answer came from, and the statuses that leave the result unknown.
/// </summary>
public sealed class RegRuHttpTests
{
    /// <summary>The address of the API every request of these tests goes to.</summary>
    private const string ApiUrl = "https://api.reg.ru.test/api/regru2";

    /// <summary>The login of the account. Invented.</summary>
    private const string Login = "reseller-test";

    /// <summary>The password of the account. Invented.</summary>
    private const string Secret = "pw-secret-9931";

    /// <summary>The account every request of these tests is made with.</summary>
    private static readonly RegRuConnection Connection = new(Login, Secret, ApiUrl);

    /// <summary>A host name that must never be repeated in an exception, a message or a log.</summary>
    private const string SecretHost = "internal-api.secret-host.example";

    /// <summary>How many bytes the reader takes from the answer at a time.</summary>
    private const int ChunkBytes = 8192;

    /// <summary>Builds the client over a handler.</summary>
    /// <param name="handler">The handler the transport sends to.</param>
    /// <param name="time">The clock the deadline runs on, or <see langword="null"/> for one never moved.</param>
    /// <returns>The client.</returns>
    private static RegRuHttp Http(HttpMessageHandler handler, FakeTimeProvider? time = null)
    {
        return new RegRuHttp(
            new StubRegRuTransport(handler),
            RegRuLimits.ResponseDeadline,
            time ?? new FakeTimeProvider());
    }

    /// <summary>Sends the function that checks the account, which takes no parameters.</summary>
    /// <param name="http">The client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The task of the call.</returns>
    private static Task<RegRuReply> GetAsync(RegRuHttp http, CancellationToken ct = default)
    {
        return http.SendAsync(Connection, "nop", null, ct);
    }

    /// <summary>
    /// A transport that fails with an exception naming the host becomes an unreachable failure that holds a fixed
    /// phrase: no host name, no inner exception, nothing of the cause.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheTransportFails_ThrowsUnreachableWithoutTheHostName()
    {
        var cause = new IOException($"{SecretHost} refused the connection");
        var failure = new HttpRequestException($"No route to {SecretHost}:443", cause);
        var handler = new ScriptedHandler((_, _) => throw failure);

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnavailableException>()).Which;
        thrown.Kind.Should().Be(RegRuUnavailableKind.Unreachable);
        thrown.Status.Should().BeNull();
        thrown.InnerException.Should().BeNull();
        thrown.Message.Should().Be("REG.RU could not be reached.");
        thrown.ToString().Should().NotContain(SecretHost);
    }

    /// <summary>
    /// An answer that breaks off while its body is read is an <see cref="IOException"/> of the stream, and becomes the
    /// same fixed unreachable failure.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheBodyBreaksOff_ThrowsUnreachableWithoutTheHostName()
    {
        var handler = ScriptedHandler.Streaming(new FailingStream($"the stream from {SecretHost} was reset"));

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnavailableException>()).Which;
        thrown.Kind.Should().Be(RegRuUnavailableKind.Unreachable);
        thrown.InnerException.Should().BeNull();
        thrown.ToString().Should().NotContain(SecretHost);
    }

    /// <summary>
    /// A rate limit, a request timeout and a server error leave the result unknown, so each throws with its own kind
    /// and the status, and the body of the answer is neither read nor repeated.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="kind">The kind of failure the exception names.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, RegRuUnavailableKind.RateLimited)]
    [InlineData(HttpStatusCode.RequestTimeout, RegRuUnavailableKind.Timeout)]
    [InlineData(HttpStatusCode.InternalServerError, RegRuUnavailableKind.ServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable, RegRuUnavailableKind.ServerError)]
    public async Task SendAsync_WhenTheStatusSettlesNothing_ThrowsUnavailableWithTheStatus(
        HttpStatusCode status,
        RegRuUnavailableKind kind)
    {
        var handler = ScriptedHandler.Always(status, "secret-body-text");

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnavailableException>()).Which;
        thrown.Kind.Should().Be(kind);
        thrown.Status.Should().Be((int)status);
        thrown.Message.Should().NotContain("secret-body-text");
    }

    /// <summary>A call that does not answer before the deadline throws as a timeout, with no status.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenNothingAnswersBeforeTheDeadline_ThrowsTimeout()
    {
        var time = new FakeTimeProvider();
        var pending = GetAsync(Http(ScriptedHandler.Silent(), time));

        time.Advance(RegRuLimits.ResponseDeadline);
        var act = () => pending;

        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnavailableException>()).Which;
        thrown.Kind.Should().Be(RegRuUnavailableKind.Timeout);
        thrown.Status.Should().BeNull();
    }

    /// <summary>The deadline also covers the body: a body that never arrives is cut off when the time is up.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheBodyStalls_ThrowsTimeoutAtTheDeadline()
    {
        var stalling = new StallingStream();
        var time = new FakeTimeProvider();
        var pending = GetAsync(Http(ScriptedHandler.Streaming(stalling), time));

        await stalling.ReadEntered;
        time.Advance(RegRuLimits.ResponseDeadline);
        var act = () => pending;

        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnavailableException>()).Which;
        thrown.Kind.Should().Be(RegRuUnavailableKind.Timeout);
    }

    /// <summary>A clock that has not reached the deadline leaves the call waiting.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheClockIsShortOfTheDeadline_KeepsWaiting()
    {
        using var source = new CancellationTokenSource();
        var time = new FakeTimeProvider();
        var pending = GetAsync(Http(ScriptedHandler.Silent(), time), source.Token);

        time.Advance(RegRuLimits.ResponseDeadline - TimeSpan.FromSeconds(1));

        pending.IsCompleted.Should().BeFalse();
        await source.CancelAsync();
        var act = () => pending;
        await act.Should().ThrowExactlyAsync<TaskCanceledException>();
    }

    /// <summary>A caller that cancels gets a cancellation, never an unavailable REG.RU.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheCallerCancels_ThrowsACancellation()
    {
        using var source = new CancellationTokenSource();
        var pending = GetAsync(Http(ScriptedHandler.Silent()), source.Token);

        await source.CancelAsync();
        var act = () => pending;

        await act.Should().ThrowExactlyAsync<TaskCanceledException>();
    }

    /// <summary>
    /// An answer that did not come from the host, the scheme and the port that were called, for example after a
    /// redirect, is not trusted, and the address it came from is not repeated.
    /// </summary>
    /// <param name="origin">The address the answer says it answers.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("https://other.example.test/api/regru2/nop")]
    [InlineData("http://api.reg.ru.test/api/regru2/nop")]
    [InlineData("https://api.reg.ru.test:8443/api/regru2/nop")]
    public async Task SendAsync_WhenTheAnswerCameFromAnotherAddress_Throws(string origin)
    {
        var handler = new ScriptedHandler((_, _) =>
        {
            var response = ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Post, origin);
            return Task.FromResult(response);
        });

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>()).Which;
        thrown.Kind.Should().Be(RegRuUnexpectedKind.WrongHost);
        thrown.Message.Should().NotContain("other.example.test");
    }

    /// <summary>An answer from another path of the same host, scheme and port is trusted.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheAnswerCameFromAnotherPathOfTheSameHost_IsRead()
    {
        var handler = new ScriptedHandler((_, _) =>
        {
            var response = ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Post, "https://API.reg.ru.test/moved");
            return Task.FromResult(response);
        });

        var reply = await GetAsync(Http(handler));

        reply.Status.Should().Be(HttpStatusCode.OK);
        reply.Body.Should().Be("{}");
    }

    /// <summary>
    /// An answer that announces more than the limit is refused from its header alone, without reading the body.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheLengthAnnouncedIsOverTheLimit_ThrowsWithoutReadingTheBody()
    {
        var stream = new FailingStream("the body must not be read");
        var content = new StreamContent(stream);
        content.Headers.ContentLength = RegRuLimits.MaxResponseBytes + 1L;
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = content,
        }));

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>()).Which;
        thrown.Kind.Should().Be(RegRuUnexpectedKind.TooLarge);
        stream.WasRead.Should().BeFalse();
    }

    /// <summary>A body that never ends is not read to the end: the read stops at the limit.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheBodyNeverEnds_StopsAtTheLimit()
    {
        var endless = new EndlessStream();

        var act = () => GetAsync(Http(ScriptedHandler.Streaming(endless)));

        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>()).Which;
        thrown.Kind.Should().Be(RegRuUnexpectedKind.TooLarge);
        endless.BytesServed.Should().BeLessThanOrEqualTo(RegRuLimits.MaxResponseBytes + (long)ChunkBytes);
    }

    /// <summary>A body of exactly the limit is read whole, and one byte more is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_ReadsABodyAtTheLimit_AndRefusesOneByteMore()
    {
        var atLimit = ScriptedHandler.Always(HttpStatusCode.OK, new string('a', RegRuLimits.MaxResponseBytes));
        var overLimit = ScriptedHandler.Always(HttpStatusCode.OK, new string('a', RegRuLimits.MaxResponseBytes + 1));

        var reply = await GetAsync(Http(atLimit));
        var act = () => GetAsync(Http(overLimit));

        reply.Body.Should().HaveLength(RegRuLimits.MaxResponseBytes);
        var thrown = (await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>()).Which;
        thrown.Kind.Should().Be(RegRuUnexpectedKind.TooLarge);
    }

    /// <summary>
    /// The request is a POST of a form: the login and the password in the body and never in the address, the formats, and
    /// the parameters as one JSON text only when the call has them.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_SendsALoginAndPasswordFormAndTheParametersOnlyWhenGiven()
    {
        var seen = new List<(string Method, string Url, string? MediaType, string Body)>();
        var handler = new ScriptedHandler(async (request, ct) =>
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
            seen.Add((request.Method.Method, request.RequestUri.Present().ToString(), request.Content?.Headers.ContentType?.MediaType, body));
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });
        var http = Http(handler);

        await http.SendAsync(Connection, "domain/check", "{\"domains\":[]}", CancellationToken.None);
        await http.SendAsync(Connection, "nop", null, CancellationToken.None);

        seen.Select(request => request.Method).Should().OnlyContain(method => method == "POST");
        seen.Select(request => request.Url).Should().Equal($"{ApiUrl}/domain/check", $"{ApiUrl}/nop");
        seen.Select(request => request.Url).Should().OnlyContain(url => !url.Contains(Secret) && !url.Contains(Login));
        seen.Select(request => request.MediaType).Should().OnlyContain(type => type == MediaTypeNames.Application.FormUrlEncoded);
        seen[0].Body.Should().Contain("username=reseller-test").And.Contain("password=pw-secret-9931")
            .And.Contain("input_format=json").And.Contain("output_format=json").And.Contain("input_data=");
        seen[1].Body.Should().NotContain("input_data").And.NotContain("input_format");
    }

    /// <summary>
    /// The transport the plugin sends through does not follow a redirect, which is the rule of the SDK's contract, so
    /// a token is never sent on to the address an answer names.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transport_RedirectAnswer_IsNotFollowed()
    {
        using var handler = new SocketsHttpHandler { AllowAutoRedirect = false };

        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(new StubRegRuTransport(handler).CreateClient);
    }
}
