using System.Text.Json;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// Reads the answers about the offer of REG.RU: the price list, the suggestions of names and the balance. A price that
/// cannot be read leaves its zone out, and an amount that cannot be read is an error, never a guess.
/// </summary>
internal static class RegRuCatalogReader
{
    /// <summary>The prefix REG.RU gives a key that prices the internationalised names of a zone apart from the zone.</summary>
    private const string IdnPriceKeyPrefix = "__idn.";

    /// <summary>The label put before a zone so it can be checked as a whole name.</summary>
    private const string ProbeLabel = "a";

    /// <summary>Reads the answer to <c>domain/get_prices</c>.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <param name="currency">The currency of the answer; it must be the one that was asked for.</param>
    /// <returns>
    /// One entry per zone with a registration price and a renewal price that can be read and a one year term that can be
    /// sold. A key that prices the internationalised names of a zone apart from the zone is left out, because it is not
    /// the price of the zone.
    /// </returns>
    /// <exception cref="RegRuUnexpectedReplyException">The answer is in another currency or holds no prices.</exception>
    public static IReadOnlyList<RegRuTldPrice> ReadPrices(JsonElement answer, string currency)
    {
        if (RegRuJson.ReadString(answer, RegRuMembers.Currency) != currency
            || !RegRuJson.TryGet(answer, RegRuMembers.Prices, out var prices)
            || prices.ValueKind != JsonValueKind.Object)
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
        }

        List<RegRuTldPrice> read = [];
        foreach (var zone in prices.EnumerateObject())
        {
            var price = ReadZone(zone.Name, zone.Value);
            if (price is not null)
            {
                read.Add(price);
            }
        }

        return read;
    }

    /// <summary>Reads the answer to <c>domain/get_suggest</c>.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>The proposals; one without a name is left out.</returns>
    public static IReadOnlyList<RegRuSuggestion> ReadSuggestions(JsonElement answer)
    {
        List<RegRuSuggestion> read = [];
        foreach (var proposal in RegRuJson.ReadArray(answer, RegRuMembers.Suggestions))
        {
            var name = RegRuJson.ReadString(proposal, RegRuMembers.Name);
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var zones = RegRuJson.TryGet(proposal, RegRuMembers.AvailIn, out var free)
                && free.ValueKind == JsonValueKind.Array
                    ? free.EnumerateArray()
                        .Where(zone => zone.ValueKind == JsonValueKind.String)
                        .Select(zone => zone.GetString() ?? string.Empty)
                        .Where(zone => zone.Length > 0)
                        .ToList()
                    : [];
            read.Add(new RegRuSuggestion(name, zones));
        }

        return read;
    }

    /// <summary>Reads the answer to <c>user/get_balance</c>.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <param name="currency">The currency that was asked for.</param>
    /// <returns>The prepaid balance, with the ISO code of its currency.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The answer is in another currency or holds no amount.</exception>
    public static RegRuBalance ReadBalance(JsonElement answer, string currency)
    {
        var amount = RegRuJson.ReadDecimal(answer, RegRuMembers.Prepay);
        if (RegRuJson.ReadString(answer, RegRuMembers.Currency) != currency || amount is null or < 0)
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
        }

        return new RegRuBalance(RegRuMoney.IsoCurrency, amount.Value);
    }

    /// <summary>Reads the prices of one zone.</summary>
    /// <param name="key">The zone as REG.RU writes it, possibly in Cyrillic.</param>
    /// <param name="prices">The prices of the zone.</param>
    /// <returns>The entry, or <see langword="null"/> when the zone is not priced for one year or a price cannot be read.</returns>
    private static RegRuTldPrice? ReadZone(string key, JsonElement prices)
    {
        if (key.StartsWith(IdnPriceKeyPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var zone = RegRuDomainName.Normalize($"{ProbeLabel}.{key}");
        var register = RegRuJson.ReadDecimal(prices, RegRuMembers.RegPrice);
        var renew = RegRuJson.ReadDecimal(prices, RegRuMembers.RenewPrice);
        var shortest = RegRuJson.ReadInt(prices, RegRuMembers.RegMinPeriod);
        var longest = RegRuJson.ReadInt(prices, RegRuMembers.RegMaxPeriod);
        var soldForOneYear = shortest is <= 1 && longest is >= 1;
        if (zone is null || register is null or < 0 || renew is null or < 0 || !soldForOneYear)
        {
            return null;
        }

        return new RegRuTldPrice(zone[(ProbeLabel.Length + 1)..], register.Value, renew.Value);
    }
}
