using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>What a catalog entry is, and therefore where the palette files it.</summary>
public enum BlockKind
{
    /// <summary>A ready-made page block (<c>hero-01</c>): a composition with its own content.</summary>
    Block,

    /// <summary>A single library component (<c>Button</c>, <c>Card</c>, <c>Input</c>).</summary>
    Component,

    /// <summary>A layout container the builder owns (<c>Stack</c>, <c>Columns</c>).</summary>
    Layout,
}

/// <summary>
/// The catalog entry of one node: how it is named in the palette, which component renders it and
/// which of its parameters are editable.
/// </summary>
/// <remarks>
/// <para>
/// The descriptor is the only place that ties the JSON page model to a Razor component. Everything
/// else (the renderer, the inspector, the palette) works from the descriptor alone, so adding a
/// node to the builder is one entry in <see cref="DefaultBlocks"/> or one line in the curated
/// component list.
/// </para>
/// <para>
/// <see cref="ParameterTypes"/> is read from the component's <c>[Parameter]</c> properties by
/// reflection once per descriptor; the values themselves are deserialized with
/// System.Text.Json, so a record-shaped parameter (<c>HeroContent</c>) needs no per-block plumbing.
/// A component that declares <c>ChildContent</c> accepts children - that is the "canvas node" of
/// Craft.js and the drop zone of Puck, and the only thing the renderer has to special-case.
/// </para>
/// </remarks>
public sealed class BlockDescriptor
{
    private readonly Lazy<IReadOnlyDictionary<string, Type>> _parameterTypes;

    /// <summary>Creates a descriptor.</summary>
    /// <param name="slug">The stable identifier stored in the page (<c>hero-01</c>).</param>
    /// <param name="title">The name shown in the palette and the inspector.</param>
    /// <param name="category">The palette group.</param>
    /// <param name="componentType">The Razor component that renders the node.</param>
    public BlockDescriptor(string slug, string title, string category, Type componentType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentNullException.ThrowIfNull(componentType);

        if (!typeof(IComponent).IsAssignableFrom(componentType))
        {
            throw new ArgumentException(
                $"'{componentType.FullName}' is not a Razor component.", nameof(componentType));
        }

        Slug = slug;
        Title = title;
        Category = category;
        ComponentType = componentType;
        _parameterTypes = new Lazy<IReadOnlyDictionary<string, Type>>(() => ReadParameterTypes(componentType));
    }

    /// <summary>The stable identifier stored in the page.</summary>
    public string Slug { get; }

    /// <summary>The name shown in the palette and the inspector.</summary>
    public string Title { get; }

    /// <summary>The palette group.</summary>
    public string Category { get; }

    /// <summary>Whether this is a page block, a component or a layout container.</summary>
    public BlockKind Kind { get; init; } = BlockKind.Block;

    /// <summary>A one-line description shown in the palette.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Search keywords, in addition to the title and the description.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>The Razor component that renders the node.</summary>
    public Type ComponentType { get; }

    /// <summary>The editable parameters, in the order the inspector renders them.</summary>
    public IReadOnlyList<BlockProperty> Properties { get; init; } = [];

    /// <summary>
    /// True for a building block of another component (<c>CardHeader</c>, <c>CardTitle</c>): it is
    /// not offered in the palette, only under the collapsed "component parts" list.
    /// </summary>
    public bool IsPart { get; init; }

    /// <summary>
    /// A composite palette item: instead of one empty node, the palette inserts the tree this
    /// returns. That is how <c>Card</c> arrives with its header, title and footer already in place.
    /// </summary>
    public Func<BlockCatalog, PageSection?>? Template { get; init; }

    /// <summary>Text written into <c>ChildContent</c> when the node is created (<c>Button</c> -&gt; "Button").</summary>
    public string? DefaultText { get; init; }

    /// <summary>The component's <c>[Parameter]</c> properties by name.</summary>
    public IReadOnlyDictionary<string, Type> ParameterTypes => _parameterTypes.Value;

    /// <summary>True when the node can hold children (the component declares <c>ChildContent</c>).</summary>
    /// <remarks>
    /// A component can declare <c>ChildContent</c> and still be a leaf: a <c>Button</c>'s content is
    /// its label, not a drop zone. The catalog entry decides with
    /// <see cref="AcceptsChildrenOverride"/>; the default is "has ChildContent".
    /// </remarks>
    public bool AcceptsChildren => AcceptsChildrenOverride ?? ParameterTypes.ContainsKey("ChildContent");

    /// <summary>Overrides the ChildContent-based default of <see cref="AcceptsChildren"/>.</summary>
    public bool? AcceptsChildrenOverride { get; init; }

    /// <summary>True when the node's text field can fill <c>ChildContent</c>.</summary>
    public bool AcceptsText => ParameterTypes.ContainsKey("ChildContent");

    /// <summary>Builds the props of a freshly added node from the catalog defaults.</summary>
    public JsonObject CreateDefaultProps()
    {
        var props = new JsonObject();

        foreach (var property in Properties)
        {
            props[property.Name] = property.CreateDefault();
        }

        return props;
    }

    /// <summary>Creates the node (or the subtree) of this entry.</summary>
    /// <param name="catalog">The catalog the template resolves its parts against.</param>
    public PageSection CreateSection(BlockCatalog? catalog = null)
    {
        if (Template is { } template && template(catalog ?? BlockCatalog.Default) is { } tree)
        {
            return tree;
        }

        var node = new PageSection
        {
            Block = Slug,
            Props = CreateDefaultProps(),
        };

        if (DefaultText is not null && Properties.Any(property => property.Name == "Text"))
        {
            node.Props["Text"] = DefaultText;
        }

        return node;
    }

    /// <summary>Reports catalog mistakes that would only surface at render time.</summary>
    /// <returns>One message per problem; empty when the descriptor is consistent.</returns>
    public IEnumerable<string> Validate()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in Properties)
        {
            if (!seen.Add(property.Name))
            {
                yield return $"{Slug}: the property '{property.Name}' is declared twice.";
                continue;
            }

            if (!ParameterTypes.TryGetValue(property.EffectiveParameterName, out var parameterType))
            {
                yield return $"{Slug}: '{property.EffectiveParameterName}' is not a [Parameter] of {ComponentType.Name}.";
                continue;
            }

            if (property.EffectiveParameterName == "ChildContent" && property.Kind != BlockPropertyKind.Text)
            {
                yield return $"{Slug}: the field writing to ChildContent must be a Text field.";
            }

            if (property.Kind is BlockPropertyKind.Object or BlockPropertyKind.Collection &&
                (parameterType == typeof(string) || parameterType.IsPrimitive || parameterType.IsEnum))
            {
                yield return $"{Slug}: '{property.Name}' is a {property.Kind} editor but the parameter is {parameterType.Name}.";
            }

            if (property.Kind == BlockPropertyKind.Collection &&
                !typeof(System.Collections.IEnumerable).IsAssignableFrom(parameterType))
            {
                yield return $"{Slug}: '{property.Name}' is a collection editor but the parameter {parameterType.Name} is not a collection.";
            }

            if (property.Kind == BlockPropertyKind.Enum && parameterType.IsEnum &&
                property.Options.Any(option => !Enum.IsDefined(parameterType, option)))
            {
                yield return $"{Slug}: '{property.Name}' offers a value outside {parameterType.Name}.";
            }

            foreach (var nested in ValidateNested(property))
            {
                yield return $"{Slug}.{property.Name}: {nested}";
            }
        }

        if (Kind == BlockKind.Layout && !AcceptsChildren)
        {
            yield return $"{Slug}: a layout entry must declare ChildContent.";
        }
    }

    private static IEnumerable<string> ValidateNested(BlockProperty property)
    {
        if (property.Properties.Count == 0 &&
            property.Kind is BlockPropertyKind.Object or BlockPropertyKind.Collection)
        {
            yield return $"the '{property.Kind}' editor has no fields.";
        }

        foreach (var nested in property.Properties)
        {
            foreach (var message in ValidateNested(nested))
            {
                yield return $"{nested.Name}: {message}";
            }
        }
    }

    private static Dictionary<string, Type> ReadParameterTypes(Type componentType)
    {
        var types = new Dictionary<string, Type>(StringComparer.Ordinal);

        foreach (var property in componentType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var attribute = property.GetCustomAttribute<ParameterAttribute>();

            if (attribute is null || attribute.CaptureUnmatchedValues)
            {
                continue;
            }

            // Class/Style/AdditionalAttributes live on ShadcnComponent and ChildContent on
            // ShadcnPart: they are composition, not editable content. ChildContent stays in the map
            // though - it is what makes a node a container.
            if (property.DeclaringType == typeof(ShadcnComponent) ||
                (property.DeclaringType == typeof(ShadcnPart) && property.Name != "ChildContent"))
            {
                continue;
            }

            var type = property.PropertyType;

            if (type == typeof(EventCallback) ||
                type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EventCallback<>) ||
                type.IsGenericType && type.GetGenericTypeDefinition() == typeof(System.Linq.Expressions.Expression<>))
            {
                continue;
            }

            types[property.Name] = type;
        }

        return types;
    }
}
