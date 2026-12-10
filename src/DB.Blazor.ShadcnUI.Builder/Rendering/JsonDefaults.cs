using System.Text.Json;
using System.Text.Json.Nodes;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>Options for turning JSON prop values into component parameter values.</summary>
internal static class BlockValueJson
{
    /// <summary>Reads a prop into the parameter's CLR type; enums arrive as names.</summary>
    public static JsonSerializerOptions Options { get; } = new(PageDocumentJson.Options)
    {
        WriteIndented = false,
    };
}

/// <summary>Deep-merges a section's props over the catalog defaults.</summary>
/// <remarks>
/// A page stored by an older build, a hand-written document or an import that skips a field still
/// renders: missing object keys fall back to the default, later defaults are kept, and arrays (a
/// list of plans, of questions) are taken from the document as a whole because a half-merged list
/// would mix old and new items.
/// </remarks>
internal static class JsonDefaults
{
    /// <summary>Merges <paramref name="value"/> over <paramref name="defaults"/>.</summary>
    /// <param name="defaults">The fallback tree.</param>
    /// <param name="value">The document value, possibly <c>null</c>.</param>
    public static JsonNode? Merge(JsonNode? defaults, JsonNode? value)
    {
        if (defaults is null)
        {
            return value?.DeepClone();
        }

        if (value is null)
        {
            return defaults.DeepClone();
        }

        if (defaults is not JsonObject defaultsObject || value is not JsonObject valueObject)
        {
            return value.DeepClone();
        }

        var merged = new JsonObject();

        foreach (var (key, fallback) in defaultsObject)
        {
            merged[key] = Merge(
                fallback,
                valueObject.TryGetPropertyValue(key, out var overrideValue) ? overrideValue : null);
        }

        foreach (var (key, addition) in valueObject)
        {
            if (!merged.ContainsKey(key))
            {
                merged[key] = addition?.DeepClone();
            }
        }

        return merged;
    }
}
