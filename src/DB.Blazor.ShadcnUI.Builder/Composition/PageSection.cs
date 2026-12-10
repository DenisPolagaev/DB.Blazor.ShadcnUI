using System.Text.Json.Nodes;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>
/// One node of a composed page: the catalog slug, the node's content and, for a container, its
/// children.
/// </summary>
/// <remarks>
/// <para>
/// The shape follows the visual editors this package is modelled on - Craft.js nodes and Puck's
/// component data: a tree of <c>type + props + children</c>. A block (<c>hero-01</c>), a component
/// (<c>button</c>) and a container (<c>card</c>, <c>columns</c>) are all the same kind of node; only
/// the catalog says whether the node accepts children.
/// </para>
/// <para>
/// <see cref="Props"/> is the JSON object handed to the node's parameters. The keys are the
/// parameter names (<c>Text</c> is the synthetic key that fills <c>ChildContent</c>);
/// <see cref="BlockDescriptor.Properties"/> describes every key so the inspector can render an
/// editor for it and the renderer can convert the value back into the parameter's CLR type.
/// </para>
/// </remarks>
public sealed class PageSection
{
    /// <summary>Stable identifier, used for selection, keys, drag and drop and anchors.</summary>
    public string Id { get; set; } = NewId();

    /// <summary>The catalog slug (<c>hero-01</c>, <c>component:button</c>, <c>layout:columns</c>).</summary>
    public string Block { get; set; } = string.Empty;

    /// <summary>The node parameters as JSON: <c>{ "Content": { "Title": "..." } }</c>.</summary>
    public JsonObject Props { get; set; } = [];

    /// <summary>The nodes rendered inside this one; empty for a leaf component.</summary>
    public List<PageSection> Children { get; set; } = [];

    /// <summary>Creates a short, unique node id.</summary>
    public static string NewId() => "s" + Guid.NewGuid().ToString("n")[..8];
}
