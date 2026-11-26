using Innovayse.Hostpanel.Plugins.RegRu.Application;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>
/// The connection is built from what the administrator saved, and only an address a password may be sent to is accepted.
/// </summary>
public sealed class RegRuConnectionFactoryTests
{
    /// <summary>A login and a password with no address use the public API, with the spaces around them trimmed.</summary>
    [Fact]
    public void Create_WithNoAddress_UsesThePublicApi()
    {
        var connection = RegRuConnectionFactory.Create(" reseller ", " secret ", null).Present();

        connection.Username.Should().Be("reseller");
        connection.Password.Should().Be("secret");
        connection.ApiUrl.Should().Be("https://api.reg.ru/api/regru2");
    }

    /// <summary>A saved https address is used as it is, without a trailing slash.</summary>
    [Fact]
    public void Create_WithAnHttpsAddress_UsesItWithoutTheTrailingSlash()
    {
        RegRuConnectionFactory.Create("reseller", "secret", "https://proxy.example.test/api/regru2/").Present()
            .ApiUrl.Should().Be("https://proxy.example.test/api/regru2");
    }

    /// <summary>A missing login or password gives no connection.</summary>
    /// <param name="username">The login.</param>
    /// <param name="password">The password.</param>
    [Theory]
    [InlineData(null, "secret")]
    [InlineData("", "secret")]
    [InlineData("reseller", null)]
    [InlineData("reseller", "  ")]
    public void Create_WithoutALoginOrAPassword_GivesNothing(string? username, string? password)
    {
        RegRuConnectionFactory.Create(username, password, null).Should().BeNull();
    }

    /// <summary>An address that is not a plain https address gives no connection, so no password is sent to it.</summary>
    /// <param name="address">The saved address.</param>
    [Theory]
    [InlineData("http://api.example.test")]
    [InlineData("https://user:pass@api.example.test")]
    [InlineData("https://api.example.test/path?token=1")]
    [InlineData("https://api.example.test/path#fragment")]
    [InlineData("api.example.test")]
    [InlineData("ftp://api.example.test")]
    public void Create_WithAnAddressThatIsNotPlainHttps_GivesNothing(string address)
    {
        RegRuConnectionFactory.Create("reseller", "secret", address).Should().BeNull();
    }
}
