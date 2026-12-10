using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>Turns the JSON props of a <see cref="PageSection"/> into component parameters.</summary>
/// <remarks>
/// <para>
/// One conversion path for every node, because the parameter type comes from the component and the
/// value comes from JSON: a string stays a string, an <c>enum</c> is read from its name, and a
/// record such as <c>HeroContent</c> is deserialized with its constructor. A parameter that is not
/// in the catalog, or whose value is <c>null</c>, is simply left out and the component's own default
/// wins.
/// </para>
/// <para>
/// <c>ChildContent</c> is the one special case: it is a <c>RenderFragment</c>, so the value is the
/// node's children rendered by the caller, or - for a leaf - the plain text of the node's
/// <c>Text</c> field. That is what lets the same renderer draw a <c>Card</c> with a title and a
/// <c>Button</c> that only has a label.
/// </para>
/// </remarks>
public static class BlockParameterFactory
{
    /// <summary>Builds the parameter dictionary for <paramref name="section"/>.</summary>
    /// <param name="descriptor">The catalog entry the section references.</param>
    /// <param name="section">The section whose props are read.</param>
    /// <param name="children">The rendered children; when <c>null</c> the node's text is used.</param>
    /// <returns>The parameters to hand to <c>DynamicComponent</c>.</returns>
    /// <exception cref="JsonException">A prop cannot be converted to its parameter type.</exception>
    public static Dictionary<string, object> Build(
        BlockDescriptor descriptor,
        PageSection section,
        RenderFragment? children = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(section);

        var parameters = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in descriptor.Properties)
        {
            if (!descriptor.ParameterTypes.TryGetValue(property.EffectiveParameterName, out var parameterType))
            {
                continue;
            }

            var node = JsonDefaults.Merge(
                property.CreateDefault(),
                section.Props.TryGetPropertyValue(property.Name, out var sectionValue) ? sectionValue : null);

            if (parameterType == typeof(RenderFragment))
            {
                if (BuildChildContent(section, property, children) is { } content)
                {
                    parameters[property.EffectiveParameterName] = content;
                }

                continue;
            }

            if (node is null)
            {
                continue;
            }

            object? value;

            try
            {
                value = JsonSerializer.Deserialize(node.ToJsonString(), parameterType, BlockValueJson.Options);
            }
            catch (JsonException exception)
            {
                throw new JsonException(
                    $"Block '{descriptor.Slug}': the '{property.Name}' value does not fit " +
                    $"'{parameterType.Name}': {exception.Message}",
                    exception);
            }

            if (value is not null)
            {
                parameters[property.EffectiveParameterName] = value;
            }
        }

        return parameters;
    }

    private static RenderFragment? BuildChildContent(
        PageSection section,
        BlockProperty property,
        RenderFragment? children)
    {
        if (children is not null)
        {
            return children;
        }

        if (property.Kind != BlockPropertyKind.Text)
        {
            return null;
        }

        var text = section.Props.TryGetPropertyValue(property.Name, out var value) ? value?.ToString() : null;

        return string.IsNullOrEmpty(text) ? null : builder => builder.AddContent(0, text);
    }
}
