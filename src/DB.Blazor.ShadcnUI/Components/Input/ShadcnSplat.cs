namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Reconciles <c>AdditionalAttributes</c> with the explicit parameters a component writes to its
/// root element.
/// </summary>
/// <remarks>
/// <para>
/// The explicit parameter wins for every key the component actually set; <c>null</c> and
/// <c>false</c> values are treated as "not set", so a splatted <c>id</c>, <c>aria-*</c> or
/// <c>required</c> keeps flowing through when the typed parameter was not supplied. This mirrors
/// how Blazor renders boolean attributes (false omits the attribute) and keeps the <c>id</c> /
/// <c>aria-*</c> pass-through contract of <see cref="ShadcnComponent"/> intact.
/// </para>
/// <para>
/// <c>class</c> and <c>style</c> are special: they are merged instead of replaced, with the
/// explicit value resolving Tailwind conflicts last.
/// </para>
/// </remarks>
internal static class ShadcnSplat
{
    /// <summary>
    /// Returns the attributes that are still safe to splat after removing every key overridden by
    /// an explicit parameter.
    /// </summary>
    /// <param name="attributes">The component's captured <c>AdditionalAttributes</c>.</param>
    /// <param name="explicitValues">The explicit parameter values written to the element.</param>
    /// <returns>
    /// The original dictionary when nothing is overridden, otherwise a copy without those keys.
    /// </returns>
    public static IReadOnlyDictionary<string, object>? Resolve(
        IReadOnlyDictionary<string, object>? attributes,
        params (string Name, object? Value)[] explicitValues)
    {
        if (attributes is null || attributes.Count == 0)
        {
            return attributes;
        }

        Dictionary<string, object>? copy = null;
        foreach (var (name, value) in explicitValues)
        {
            if (value is null || (value is bool flag && !flag))
            {
                continue;
            }

            if (copy is null)
            {
                copy = new Dictionary<string, object>(attributes.Count, StringComparer.OrdinalIgnoreCase);
                foreach (var pair in attributes)
                {
                    copy[pair.Key] = pair.Value;
                }
            }

            copy.Remove(name);
        }

        return copy ?? attributes;
    }

    /// <summary>Merges a splatted <c>class</c> into the component's own class list.</summary>
    /// <param name="attributes">The component's captured <c>AdditionalAttributes</c>.</param>
    /// <param name="classes">The class list the component computed (including its <c>Class</c> parameter).</param>
    /// <returns>The merged class list; the explicit classes resolve conflicts last.</returns>
    public static string? MergeClass(IReadOnlyDictionary<string, object>? attributes, string? classes)
    {
        var splatted = Find(attributes, "class");
        return string.IsNullOrWhiteSpace(splatted) ? classes : Cn.Merge(splatted, classes);
    }

    /// <summary>Merges a splatted <c>style</c> with the component's own style.</summary>
    /// <param name="attributes">The component's captured <c>AdditionalAttributes</c>.</param>
    /// <param name="style">The style the component computed (including its <c>Style</c> parameter).</param>
    /// <returns>The merged declarations; the explicit style wins same-property conflicts by coming last.</returns>
    public static string? MergeStyle(IReadOnlyDictionary<string, object>? attributes, string? style)
    {
        var splatted = Find(attributes, "style");
        if (string.IsNullOrWhiteSpace(splatted))
        {
            return style;
        }

        if (string.IsNullOrWhiteSpace(style))
        {
            return splatted;
        }

        return string.Concat(splatted.Trim().TrimEnd(';'), "; ", style.Trim());
    }

    /// <summary>Reads one attribute value by name, ignoring case.</summary>
    /// <param name="attributes">The attributes to search.</param>
    /// <param name="name">The attribute name.</param>
    /// <returns>The attribute value as text, or <c>null</c> when it is absent.</returns>
    public static string? Find(IReadOnlyDictionary<string, object>? attributes, string name)
    {
        if (attributes is null)
        {
            return null;
        }

        foreach (var pair in attributes)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value?.ToString();
            }
        }

        return null;
    }
}
