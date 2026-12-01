using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One node of a <see cref="Cascader{TItem}"/> tree: a stable <see cref="Id"/>, a display
/// <see cref="Label"/>, the committed <see cref="Value"/> and optional children.
/// </summary>
/// <typeparam name="TItem">The value type the cascader commits.</typeparam>
/// <remarks>
/// <para>
/// A node is a branch when it has children or sets <see cref="HasChildren"/> to <c>true</c>.
/// An async node without children must declare <see cref="HasChildren"/> so the column knows that
/// opening it should call the loader instead of committing an apparently empty leaf.
/// </para>
/// <para>
/// <see cref="Id"/> is the identity used by paths, search and selection restoration. When it is
/// omitted the node falls back to <c>Value?.ToString()</c> and then to <see cref="Label"/>; supply
/// an id when two nodes can share a label or a value.
/// </para>
/// </remarks>
public class CascaderOption<TItem>
{
    /// <summary>Stable node id. Defaults to the value, then the label.</summary>
    public string? Id { get; set; }

    /// <summary>The text shown in the list, the trigger path and the search results.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>The value this node commits.</summary>
    public TItem? Value { get; set; }

    /// <summary>Child nodes. Empty for a leaf, or for an async branch not loaded yet.</summary>
    public IReadOnlyList<CascaderOption<TItem>> Children { get; set; } = [];

    /// <summary>
    /// Declares a branch before its children are loaded. <c>null</c> means "decide from
    /// <see cref="Children"/>"; <c>false</c> explicitly marks an async loader's leaf.
    /// </summary>
    public bool? HasChildren { get; set; }

    /// <summary>Marks the node (and, for a branch, its whole subtree) inactive.</summary>
    public bool Disabled { get; set; }

    /// <summary>Optional leading icon rendered in the rows, the trigger and the tags.</summary>
    public RenderFragment? Icon { get; set; }

    /// <summary>Optional secondary line rendered under the label.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// The identity used by the component: <see cref="Id"/>, then the value, then the label.
    /// </summary>
    public string Key => !string.IsNullOrEmpty(Id)
        ? Id
        : Value?.ToString() is { Length: > 0 } value
            ? value
            : Label;

    /// <summary>True when the node has known children or declares itself an async branch.</summary>
    public bool IsBranch => Children.Count > 0 || HasChildren == true;
}

/// <summary>A <see cref="CascaderOption{TItem}"/> whose committed value is a <see cref="string"/>.</summary>
public sealed class CascaderOption : CascaderOption<string>
{
}
