using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// The one place the JSON of REG.RU is parsed and written, and the small readers every reply reader shares. REG.RU
/// writes a number as a number or as a text and a flag as <c>1</c>, <c>"1"</c> or <c>true</c>, depending on the account,
/// so every reader here takes either form.
/// </summary>
internal static class RegRuJson
{
    /// <summary>The options of the bodies sent to REG.RU: snake case names, absent members left out.</summary>
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Writes a body.</summary>
    /// <typeparam name="T">The wire shape.</typeparam>
    /// <param name="value">The value to write.</param>
    /// <returns>The JSON text; it can hold a secret, so it is never logged.</returns>
    public static string Write<T>(T value)
    {
        return JsonSerializer.Serialize(value, WriteOptions);
    }

    /// <summary>Parses a body.</summary>
    /// <param name="body">The response body.</param>
    /// <returns>The document; the caller disposes it.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The body is empty or is not JSON.</exception>
    public static JsonDocument Parse(string body)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            // The parser's message can quote the body, so it is not passed on.
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.NotApi);
        }
    }

    /// <summary>Finds a member of an object.</summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <param name="member">The member, when it is present and not null.</param>
    /// <returns><see langword="true"/> when the element is an object with that member holding something.</returns>
    public static bool TryGet(JsonElement element, string name, out JsonElement member)
    {
        member = default;
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out member)
            && member.ValueKind != JsonValueKind.Null;
    }

    /// <summary>
    /// Reads one string member of an object, treating an absent or non-string member as absent so a partly filled
    /// answer still maps.
    /// </summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is absent or not a string.</returns>
    public static string? ReadString(JsonElement element, string name)
    {
        return TryGet(element, name, out var member) && member.ValueKind == JsonValueKind.String
            ? member.GetString()
            : null;
    }

    /// <summary>Reads one whole-number member of an object, written as a number or as a text.</summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The number, or <see langword="null"/> when the member is absent or is not a whole number that fits.</returns>
    public static int? ReadInt(JsonElement element, string name)
    {
        if (!TryGet(element, name, out var member))
        {
            return null;
        }

        return member.ValueKind switch
        {
            JsonValueKind.Number when member.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(
                member.GetString(),
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out var number) => number,
            _ => null,
        };
    }

    /// <summary>Reads one amount member of an object, written as a number or as a text such as <c>"223.00"</c>.</summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The amount, or <see langword="null"/> when the member is absent or cannot be read.</returns>
    public static decimal? ReadDecimal(JsonElement element, string name)
    {
        if (!TryGet(element, name, out var member))
        {
            return null;
        }

        return member.ValueKind switch
        {
            JsonValueKind.Number when member.TryGetDecimal(out var amount) => amount,
            JsonValueKind.String when decimal.TryParse(
                member.GetString(),
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out var amount) => amount,
            _ => null,
        };
    }

    /// <summary>Reads one flag member of an object, written as <c>1</c>, <c>"1"</c>, <c>true</c> or their opposites.</summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The flag, or <see langword="null"/> when the member is absent or is not a flag.</returns>
    public static bool? ReadFlag(JsonElement element, string name)
    {
        if (!TryGet(element, name, out var member))
        {
            return null;
        }

        return member.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when member.TryGetInt32(out var number) => number != 0,
            JsonValueKind.String => member.GetString() switch
            {
                "1" or "true" => true,
                "0" or "false" => false,
                _ => null,
            },
            _ => null,
        };
    }

    /// <summary>Lists the elements of an array member of an object.</summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The elements, or an empty list when the member is absent or is not an array.</returns>
    public static IReadOnlyList<JsonElement> ReadArray(JsonElement element, string name)
    {
        return TryGet(element, name, out var member) && member.ValueKind == JsonValueKind.Array
            ? [.. member.EnumerateArray()]
            : [];
    }
}
