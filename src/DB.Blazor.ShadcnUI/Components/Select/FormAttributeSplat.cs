namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Helpers for the documented attribute-splat precedence: an explicit parameter or
/// <c>Class</c>/<c>Style</c> wins over an entry with the same key in
/// <c>AdditionalAttributes</c>, while every other unmatched attribute still passes through.
/// </summary>
internal static class FormAttributeSplat
{
    /// <summary>Drops the root <c>class</c>/<c>style</c> duplicates so the merged parameters win.</summary>
    internal static IReadOnlyDictionary<string, object>? Root(
        IReadOnlyDictionary<string, object>? attributes) =>
        Without(attributes, "class", "style");

    /// <summary>
    /// Returns <paramref name="attributes"/> with the listed keys removed. The original dictionary
    /// is returned unchanged when it has no collision, so a normal render allocates nothing.
    /// </summary>
    internal static IReadOnlyDictionary<string, object>? Without(
        IReadOnlyDictionary<string, object>? attributes,
        params string[] keys)
    {
        if (attributes is null || attributes.Count == 0 || keys.Length == 0)
        {
            return attributes;
        }

        var collides = false;
        foreach (var key in attributes.Keys)
        {
            if (Contains(keys, key))
            {
                collides = true;
                break;
            }
        }

        if (!collides)
        {
            return attributes;
        }

        var filtered = new Dictionary<string, object>(attributes.Count, StringComparer.Ordinal);
        foreach (var pair in attributes)
        {
            if (!Contains(keys, pair.Key))
            {
                filtered[pair.Key] = pair.Value;
            }
        }

        return filtered;
    }

    private static bool Contains(string[] keys, string key)
    {
        foreach (var candidate in keys)
        {
            if (string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
