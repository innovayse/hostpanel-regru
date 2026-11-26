using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.RegRu.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// The reads that are about the offer of REG.RU and not about one domain: the price list, the suggestions of names and
/// the balance of the account.
/// </summary>
internal sealed class RegRuCatalogOperations
{
    /// <summary>The term in years the price list states its prices for.</summary>
    private const int PricedYears = 1;

    /// <summary>The door to the REG.RU API.</summary>
    private readonly IRegRuApi _api;

    /// <summary>Builds the connection every operation needs.</summary>
    private readonly RegRuCallRunner _runner;

    /// <summary>Initializes a new instance of the <see cref="RegRuCatalogOperations"/> class.</summary>
    /// <param name="api">The door to the REG.RU API.</param>
    /// <param name="runner">Builds the connection every operation needs.</param>
    public RegRuCatalogOperations(IRegRuApi api, RegRuCallRunner runner)
    {
        _api = api;
        _runner = runner;
    }

    /// <summary>
    /// Reads the price list of REG.RU. The list states one price per zone for registration and one for renewal, per
    /// year, in roubles. It states no price for a transfer; REG.RU adds a year to a domain it takes over, so the plugin
    /// reports the one year renewal price for a transfer.
    /// </summary>
    /// <param name="context">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per zone that has a usable price.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        return await _runner.RunAsync(
            context.Connection,
            async connection =>
            {
                var prices = await _api.GetPricesAsync(connection, ct);
                IReadOnlyList<RegistrarTldPricing> pricing = [.. prices.Select(ToRegistrar)];
                return ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Done(pricing);
            },
            ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Refused);
    }

    /// <summary>Asks REG.RU for names that match a search term.</summary>
    /// <param name="context">The account, the term, the zones and the limit.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// At most <see cref="RegistrarSuggestionsContext.Limit"/> names that REG.RU says are free, each once, in lower case
    /// and in their ASCII form. A name that is not a valid domain name is left out. REG.RU states no premium price for a
    /// suggestion, so none is given.
    /// </returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>> GetSuggestionsAsync(
        RegistrarSuggestionsContext context,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(context.Query) || context.Limit < 1)
        {
            IReadOnlyList<RegistrarSuggestion> none = [];
            return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Done(none);
        }

        IReadOnlyList<string> zones = [.. context.Tlds];
        return await _runner.RunAsync(
            context.Connection,
            async connection =>
            {
                var proposed = await _api.GetSuggestionsAsync(connection, context.Query.Trim(), zones, ct);
                var names = proposed
                    .SelectMany(suggestion => suggestion.Zones.Select(zone => $"{suggestion.Name}.{zone}"))
                    .Select(RegRuDomainName.Normalize)
                    .OfType<string>()
                    .Distinct(StringComparer.Ordinal)
                    .Take(context.Limit);
                IReadOnlyList<RegistrarSuggestion> suggestions = [.. names.Select(name => new RegistrarSuggestion(name, null))];
                return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Done(suggestions);
            },
            ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Refused);
    }

    /// <summary>Reads the prepaid balance of the account.</summary>
    /// <param name="context">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The balance in roubles.</returns>
    public async Task<ValueResult<RegistrarBalance, RegistrarRefusalReason>> GetBalanceAsync(
        RegistrarBalanceContext context,
        CancellationToken ct)
    {
        return await _runner.RunAsync(
            context.Connection,
            async connection =>
            {
                var balance = await _api.GetBalanceAsync(connection, ct);
                return ValueResult<RegistrarBalance, RegistrarRefusalReason>.Done(
                    new RegistrarBalance(balance.Currency, balance.Amount));
            },
            ValueResult<RegistrarBalance, RegistrarRefusalReason>.Refused);
    }

    /// <summary>Converts the prices of one zone to the shape of the host.</summary>
    /// <param name="price">The prices.</param>
    /// <returns>The pricing entry, with the one year prices.</returns>
    private static RegistrarTldPricing ToRegistrar(RegRuTldPrice price)
    {
        return new RegistrarTldPricing(
            price.Tld,
            RegRuMoney.IsoCurrency,
            new Dictionary<int, decimal> { [PricedYears] = price.Register },
            new Dictionary<int, decimal> { [PricedYears] = price.Renew },
            new Dictionary<int, decimal> { [PricedYears] = price.Renew });
    }
}
