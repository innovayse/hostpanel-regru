using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

/// <summary>
/// The host's transport as the plugin sees it: a client with no base address, here backed by an in-process handler, the
/// stand-in REG.RU or a handler a test scripts.
/// </summary>
public sealed class StubRegRuTransport : IPanelTransport
{
    /// <summary>The handler every client sends to.</summary>
    private readonly HttpMessageHandler _handler;

    /// <summary>Initializes a new instance of the <see cref="StubRegRuTransport"/> class.</summary>
    /// <param name="handler">The handler every client sends to.</param>
    public StubRegRuTransport(HttpMessageHandler handler)
    {
        _handler = handler;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        return new HttpClient(_handler, disposeHandler: false);
    }
}
