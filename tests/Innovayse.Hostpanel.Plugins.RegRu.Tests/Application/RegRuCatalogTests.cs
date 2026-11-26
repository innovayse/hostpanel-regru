using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Application;

/// <summary>The reads about the offer of REG.RU: the price list, the suggestions of names and the balance.</summary>
public sealed class RegRuCatalogTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>The prices are one year prices in roubles under their ISO code, and a transfer costs a renewal.</summary>
    [Fact]
    public async Task GetTldPricing_ListsTheOneYearPricesInRoubles()
    {
        var harness = new RegRuHarness();

        var result = await harness.Plugin.GetTldPricingAsync(new RegistrarPricingContext(RegRuSamples.Connection()), Ct);

        var prices = result.Value.Present();
        prices.Select(price => price.Tld).Should().Equal("com", "xn--p1ai");
        var com = prices[0];
        com.Currency.Should().Be("RUB");
        com.Register.Should().Equal(new Dictionary<int, decimal> { [1] = 1905m });
        com.Renew.Should().Equal(new Dictionary<int, decimal> { [1] = 2932m });
        com.Transfer.Should().Equal(new Dictionary<int, decimal> { [1] = 2932m });
        var request = harness.Server.Requests.Single(candidate => candidate.Function == "domain/get_prices");
        request.Input.Present().Text("currency").Should().Be("RUR");
        request.Input.Present().Number("show_renew_data").Should().Be(1);
    }

    /// <summary>A zone that is not sold for one year, a price that cannot be read and a key for IDN names are left out.</summary>
    [Fact]
    public async Task GetTldPricing_LeavesOutWhatCannotBeSold()
    {
        var harness = new RegRuHarness();
        harness.Server.PricesJson = """
            {"currency":"RUR","prices":{
              "net":{"reg_price":"899.00","renew_price":"1199.00","reg_min_period":1,"reg_max_period":5},
              "pro":{"reg_price":"899.00","renew_price":"1199.00","reg_min_period":2,"reg_max_period":5},
              "biz":{"reg_price":"n/a","renew_price":"1199.00","reg_min_period":1,"reg_max_period":5},
              "org":{"reg_price":"899.00","reg_min_period":1,"reg_max_period":5},
              "__idn.net":{"reg_price":"1.00","renew_price":"1.00","reg_min_period":1,"reg_max_period":5},
              "co.uk":{"reg_price":899,"renew_price":1199,"reg_min_period":0,"reg_max_period":2}}}
            """;

        var result = await harness.Plugin.GetTldPricingAsync(new RegistrarPricingContext(RegRuSamples.Connection()), Ct);

        result.Value.Present().Select(price => price.Tld).Should().Equal("net", "co.uk");
    }

    /// <summary>A price list in another currency than the one asked for is not read as roubles.</summary>
    [Fact]
    public async Task GetTldPricing_InAnotherCurrency_Throws()
    {
        var harness = new RegRuHarness();
        harness.Server.PricesJson = """{"currency":"USD","prices":{"com":{"reg_price":"9.00","renew_price":"9.00","reg_min_period":1,"reg_max_period":1}}}""";

        var act = () => harness.Plugin.GetTldPricingAsync(new RegistrarPricingContext(RegRuSamples.Connection()), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableAnswer);
    }

    /// <summary>
    /// Suggestions are names with the zones they are free in, each once, in lower case, with a name that is no valid
    /// domain name left out and the limit applied.
    /// </summary>
    [Fact]
    public async Task GetSuggestions_ListsFreeNamesInLowerCaseUpToTheLimit()
    {
        var harness = new RegRuHarness();

        var all = await harness.Plugin.GetSuggestionsAsync(
            new RegistrarSuggestionsContext(RegRuSamples.Connection(), "coffee", ["ru", "com"], 10),
            Ct);
        var limited = await harness.Plugin.GetSuggestionsAsync(
            new RegistrarSuggestionsContext(RegRuSamples.Connection(), "coffee", [], 2),
            Ct);

        all.Value.Present().Select(suggestion => suggestion.DomainName)
            .Should().Equal("coffeestroy.ru", "coffeestroy.com", "coffeeportal.ru");
        all.Value.Present().Should().OnlyContain(suggestion => suggestion.PremiumPrice == null);
        limited.Value.Present().Should().HaveCount(2);
        var request = harness.Server.Requests.First(candidate => candidate.Function == "domain/get_suggest");
        request.Input.Present().Text("word").Should().Be("coffee");
        request.Input.Present()["tlds"].Present().AsArray().Select(zone => zone?.GetValue<string>()).Should().Equal("ru", "com");
        harness.Server.Requests.Last(candidate => candidate.Function == "domain/get_suggest").Input.Has("tlds")
            .Should().BeFalse("an empty list leaves the choice of zones to REG.RU");
    }

    /// <summary>A blank term or a limit below one answers an empty list without a request.</summary>
    [Fact]
    public async Task GetSuggestions_WithABlankTermOrNoLimit_AnswersNothingWithoutARequest()
    {
        var harness = new RegRuHarness();

        var blank = await harness.Plugin.GetSuggestionsAsync(
            new RegistrarSuggestionsContext(RegRuSamples.Connection(), "  ", [], 5),
            Ct);
        var none = await harness.Plugin.GetSuggestionsAsync(
            new RegistrarSuggestionsContext(RegRuSamples.Connection(), "coffee", [], 0),
            Ct);

        blank.Value.Present().Should().BeEmpty();
        none.Value.Present().Should().BeEmpty();
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The balance is the prepaid amount in roubles under the ISO code.</summary>
    [Fact]
    public async Task GetBalance_ReadsThePrepaidAmountInRoubles()
    {
        var harness = new RegRuHarness();
        harness.Server.Balance = 1234.5m;

        var result = await harness.Plugin.GetBalanceAsync(new RegistrarBalanceContext(RegRuSamples.Connection()), Ct);

        result.Value.Present().Should().Be(new RegistrarBalance("RUB", 1234.5m));
    }

    /// <summary>An amount that cannot be read, or in another currency, is an error and never a guessed zero.</summary>
    [Fact]
    public async Task GetBalance_WithAnAmountThatCannotBeRead_Throws()
    {
        var harness = new RegRuHarness();
        harness.Server.Script("user/get_balance", StubReply.Ok("""{"result":"success","answer":{"currency":"RUR","prepay":"lots"}}"""));

        var act = () => harness.Plugin.GetBalanceAsync(new RegistrarBalanceContext(RegRuSamples.Connection()), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<RegRuUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableAnswer);
    }

    /// <summary>The operations of the catalog refuse an account that is not complete before any request.</summary>
    [Fact]
    public async Task EveryRead_WithoutAnAccount_IsRefusedAsAccessDenied()
    {
        var harness = new RegRuHarness();
        var account = RegRuSamples.Account(null, null);

        var prices = await harness.Plugin.GetTldPricingAsync(new RegistrarPricingContext(account), Ct);
        var balance = await harness.Plugin.GetBalanceAsync(new RegistrarBalanceContext(account), Ct);

        prices.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        balance.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }
}
