using System.Text.Json;
using System.Text.Json.Nodes;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>The editor a <see cref="BlockProperty"/> gets in the inspector.</summary>
public enum BlockPropertyKind
{
    /// <summary>A single-line text field.</summary>
    Text,

    /// <summary>A multi-line text area.</summary>
    Multiline,

    /// <summary>A single-line URL field.</summary>
    Url,

    /// <summary>A collection of plain lines edited in one text area.</summary>
    TextList,

    /// <summary>A numeric field.</summary>
    Number,

    /// <summary>A switch.</summary>
    Boolean,

    /// <summary>A drop-down of <see cref="BlockProperty.Options"/>.</summary>
    Enum,

    /// <summary>A nested record edited as a group of fields.</summary>
    Object,

    /// <summary>A repeated list of records.</summary>
    Collection,
}

/// <summary>
/// Metadata of one block parameter: the label, the editor and the default the builder starts from.
/// </summary>
/// <remarks>
/// The catalog declares the parameters instead of reflecting over the component, because a
/// <c>[Parameter]</c> of type <c>RenderFragment</c> or <c>EventCallback</c> has no meaningful editor
/// and must never end up in a serialized page. <see cref="BlockDescriptor.Validate"/> checks that
/// every declared name is a real parameter and every declared type matches.
/// </remarks>
public sealed class BlockProperty
{
    /// <summary>
    /// The settings a record default is serialized with: the C# property names as-is, so the JSON
    /// keys of <see cref="PageSection.Props"/> are exactly the parameter names the catalog declares.
    /// </summary>
    private static readonly System.Text.Json.JsonSerializerOptions ContentOptions =
        new(PageDocumentJson.Options) { PropertyNamingPolicy = null };

    /// <summary>The component parameter name, also the JSON key.</summary>
    public required string Name { get; init; }

    /// <summary>
    /// The component parameter the value is written to when it differs from <see cref="Name"/>;
    /// the synthetic <c>Text</c> field of a component writes to <c>ChildContent</c> through it.
    /// </summary>
    public string? ParameterName { get; init; }

    /// <summary>The parameter the renderer writes the value to.</summary>
    public string EffectiveParameterName => ParameterName ?? Name;

    /// <summary>The label shown in the inspector.</summary>
    public required string Label { get; init; }

    /// <summary>The editor to render.</summary>
    public BlockPropertyKind Kind { get; init; } = BlockPropertyKind.Text;

    /// <summary>The default value; for <see cref="BlockPropertyKind.Object"/> a record instance.</summary>
    public JsonNode? Default { get; init; }

    /// <summary>The choices of an <see cref="BlockPropertyKind.Enum"/> field.</summary>
    public IReadOnlyList<string> Options { get; init; } = [];

    /// <summary>The fields of an <see cref="BlockPropertyKind.Object"/> or of one collection item.</summary>
    public IReadOnlyList<BlockProperty> Properties { get; init; } = [];

    /// <summary>A hint rendered under the field.</summary>
    public string? Description { get; init; }

    /// <summary>A placeholder for the input.</summary>
    public string? Placeholder { get; init; }

    /// <summary>A single-line text field.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    /// <param name="placeholder">An optional placeholder.</param>
    public static BlockProperty Text(string name, string label, string? placeholder = null) => new()
    {
        Name = name,
        Label = label,
        Placeholder = placeholder,
        Default = JsonValue.Create(string.Empty),
    };

    /// <summary>A URL field.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    /// <param name="placeholder">An optional placeholder.</param>
    public static BlockProperty Url(string name, string label, string? placeholder = "/pricing") => new()
    {
        Name = name,
        Label = label,
        Kind = BlockPropertyKind.Url,
        Placeholder = placeholder,
        Default = JsonValue.Create(string.Empty),
    };

    /// <summary>A multi-line text area.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    public static BlockProperty Multiline(string name, string label) => new()
    {
        Name = name,
        Label = label,
        Kind = BlockPropertyKind.Multiline,
        Default = JsonValue.Create(string.Empty),
    };

    /// <summary>A text area of plain lines, stored as a JSON array of strings.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    public static BlockProperty Lines(string name, string label) => new()
    {
        Name = name,
        Label = label,
        Kind = BlockPropertyKind.TextList,
        Default = new JsonArray(),
    };

    /// <summary>A numeric field.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    /// <param name="value">The default value.</param>
    public static BlockProperty Number(string name, string label, double value = 0) => new()
    {
        Name = name,
        Label = label,
        Kind = BlockPropertyKind.Number,
        Default = JsonValue.Create(value),
    };

    /// <summary>A switch.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    /// <param name="value">The default value.</param>
    public static BlockProperty Boolean(string name, string label, bool value = false) => new()
    {
        Name = name,
        Label = label,
        Kind = BlockPropertyKind.Boolean,
        Default = JsonValue.Create(value),
    };

    /// <summary>A drop-down.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    /// <param name="options">The allowed values, as they are written to the parameter.</param>
    /// <param name="value">The default value; the first option when omitted.</param>
    public static BlockProperty Enum(string name, string label, IReadOnlyList<string> options, string? value = null) => new()
    {
        Name = name,
        Label = label,
        Kind = BlockPropertyKind.Enum,
        Options = options,
        Default = JsonValue.Create(value ?? options.FirstOrDefault() ?? string.Empty),
    };

    /// <summary>A record edited as a group of fields.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    /// <param name="properties">The fields of the record.</param>
    /// <param name="value">
    /// The record the defaults are read from; its <c>Default</c> instance keeps the builder and the
    /// block in sync, because both start from the same object.
    /// </param>
    public static BlockProperty Group(
        string name,
        string label,
        IReadOnlyList<BlockProperty> properties,
        object? value = null) => new()
    {
        Name = name,
        Label = label,
        Kind = BlockPropertyKind.Object,
        Properties = properties,
        Default = value is null ? null : JsonSerializer.SerializeToNode(value, value.GetType(), ContentOptions),
    };

    /// <summary>A repeated list of records.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="label">The inspector label.</param>
    /// <param name="properties">The fields of one item.</param>
    /// <param name="items">The default items; empty when omitted.</param>
    public static BlockProperty Collection(
        string name,
        string label,
        IReadOnlyList<BlockProperty> properties,
        System.Collections.IEnumerable? items = null) => new()
    {
        Name = name,
        Label = label,
        Kind = BlockPropertyKind.Collection,
        Properties = properties,
        Default = items is null
            ? new JsonArray()
            : JsonSerializer.SerializeToNode(items, items.GetType(), ContentOptions)?.DeepClone(),
    };

    /// <summary>A generic field, used by the reflection-built component catalog.</summary>
    /// <param name="name">The JSON key.</param>
    /// <param name="label">The inspector label.</param>
    /// <param name="kind">The editor to render.</param>
    /// <param name="value">The default value.</param>
    /// <param name="options">The choices of an enum field.</param>
    /// <param name="parameterName">The component parameter when it differs from <paramref name="name"/>.</param>
    /// <param name="description">A hint rendered under the field.</param>
    public static BlockProperty Field(
        string name,
        string label,
        BlockPropertyKind kind,
        JsonNode? value,
        IReadOnlyList<string>? options = null,
        string? parameterName = null,
        string? description = null) => new()
    {
        Name = name,
        Label = label,
        Kind = kind,
        Default = value?.DeepClone(),
        Options = options ?? [],
        ParameterName = parameterName,
        Description = description,
    };

    /// <summary>
    /// A fresh default value for this field, never a node that already has a parent.
    /// </summary>
    public JsonNode? CreateDefault() => Default?.DeepClone() ?? Kind switch
    {
        BlockPropertyKind.Object => CreateObject(Properties),
        BlockPropertyKind.Collection => new JsonArray(),
        BlockPropertyKind.TextList => new JsonArray(),
        BlockPropertyKind.Boolean => JsonValue.Create(false),
        BlockPropertyKind.Number => JsonValue.Create(0d),
        // A nullable enum starts unset, so the component keeps its own default.
        BlockPropertyKind.Enum => null,
        _ => JsonValue.Create(string.Empty),
    };

    /// <summary>Builds an object from the defaults of <paramref name="properties"/>.</summary>
    /// <param name="properties">The fields of the object.</param>
    public static JsonObject CreateObject(IReadOnlyList<BlockProperty> properties)
    {
        var value = new JsonObject();

        foreach (var property in properties)
        {
            value[property.Name] = property.CreateDefault();
        }

        return value;
    }
}
