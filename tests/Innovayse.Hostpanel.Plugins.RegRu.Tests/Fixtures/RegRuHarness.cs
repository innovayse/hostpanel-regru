using Innovayse.Hostpanel.Plugins.RegRu.Application;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

/// <summary>
/// The real plugin wired to the real REG.RU client, with the host's transport replaced by the stand-in REG.RU or a
/// handler a test scripts: the only thing faked is the HTTP boundary. It also holds the recorded log so a test can prove
/// what never reaches it, and the clock the deadline of a call runs on.
/// </summary>
public sealed class RegRuHarness
{
    /// <summary>Initializes a new instance of the <see cref="RegRuHarness"/> class over the stand-in.</summary>
    public RegRuHarness()
        : this(null, new Dictionary<string, string?>())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RegRuHarness"/> class.</summary>
    /// <param name="handler">The handler the transport sends to, or <see langword="null"/> for the stand-in.</param>
    /// <param name="settings">The configuration the host would give the plugin, by its full key.</param>
    private RegRuHarness(HttpMessageHandler? handler, IReadOnlyDictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Plugin = new RegRuRegistrarPlugin(
            configuration,
            new TypedLogger(Log),
            new StubRegRuTransport(handler ?? Server),
            RegRuLimits.ResponseDeadline,
            Time);
    }

    /// <summary>
    /// Gets the stand-in REG.RU: arrange the account's domains, script its failures and read the requests it received.
    /// </summary>
    public StubRegRuServer Server { get; } = new();

    /// <summary>Gets the clock of the call deadline; a test that never moves it never times out.</summary>
    public FakeTimeProvider Time { get; } = new();

    /// <summary>Gets the log the plugin wrote.</summary>
    public CapturingLogger Log { get; } = new();

    /// <summary>Gets the plugin under test.</summary>
    public RegRuRegistrarPlugin Plugin { get; }

    /// <summary>Builds a harness whose transport sends to a handler a test scripts, not to the stand-in.</summary>
    /// <param name="handler">The handler the transport sends to.</param>
    /// <returns>The harness.</returns>
    public static RegRuHarness Over(HttpMessageHandler handler)
    {
        return new RegRuHarness(handler, new Dictionary<string, string?>());
    }

    /// <summary>
    /// Builds a harness over the stand-in whose configuration holds the settings an administrator saved, as the host
    /// gives them to the plugin, so a status check reads them.
    /// </summary>
    /// <param name="username">The saved login, or <see langword="null"/> when none is saved.</param>
    /// <param name="password">The saved password, or <see langword="null"/> when none is saved.</param>
    /// <param name="apiUrl">The saved address of the API, or <see langword="null"/> when none is saved.</param>
    /// <returns>The harness.</returns>
    public static RegRuHarness Saved(string? username, string? password, string? apiUrl)
    {
        var settings = new Dictionary<string, string?>
        {
            ["integration:regru:username"] = username,
            ["integration:regru:password"] = password,
            ["integration:regru:api_url"] = apiUrl,
        };
        return new RegRuHarness(null, settings);
    }
}
