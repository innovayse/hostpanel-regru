using System.Text.Json.Nodes;
using Xunit.Sdk;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

/// <summary>
/// Reads a member of a JSON tree by its path and fails the test when it is not there, so an assertion about a member can
/// never pass because the member is missing.
/// </summary>
public static class JsonPath
{
    /// <summary>Reads a text member.</summary>
    /// <param name="node">The tree.</param>
    /// <param name="path">The member names from the root down.</param>
    /// <returns>The text.</returns>
    public static string Text(this JsonNode? node, params string[] path)
    {
        return Walk(node, path).GetValue<string>();
    }

    /// <summary>Reads a whole-number member.</summary>
    /// <param name="node">The tree.</param>
    /// <param name="path">The member names from the root down.</param>
    /// <returns>The number.</returns>
    public static int Number(this JsonNode? node, params string[] path)
    {
        return Walk(node, path).GetValue<int>();
    }

    /// <summary>Tells whether a member is present.</summary>
    /// <param name="node">The tree.</param>
    /// <param name="path">The member names from the root down.</param>
    /// <returns><see langword="true"/> when every step of the path exists.</returns>
    public static bool Has(this JsonNode? node, params string[] path)
    {
        var current = node;
        foreach (var key in path)
        {
            current = current?[key];
        }

        return current is not null;
    }

    /// <summary>Walks a path down a tree.</summary>
    /// <param name="node">The tree.</param>
    /// <param name="path">The member names from the root down.</param>
    /// <returns>The member.</returns>
    private static JsonNode Walk(JsonNode? node, string[] path)
    {
        var current = node;
        foreach (var key in path)
        {
            current = current?[key];
        }

        return current ?? throw new XunitException($"The JSON has no member {string.Join('.', path)}.");
    }
}
