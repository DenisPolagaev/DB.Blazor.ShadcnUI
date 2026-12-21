using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Where a dragged tree node is dropped relative to the target node.</summary>
public enum TreeDropPosition
{
    /// <summary>Insert before the target node (same parent).</summary>
    Before,

    /// <summary>Drop inside the target node as its last child (expands the branch).</summary>
    Inside,

    /// <summary>Insert after the target node (same parent).</summary>
    After,
}

/// <summary>The payload of a tree drag-and-drop operation.</summary>
/// <typeparam name="TValue">The value type reported by selection.</typeparam>
/// <param name="DraggedItem">The item being dragged.</param>
/// <param name="TargetItem">The item under the pointer when the drop happened.</param>
/// <param name="Position">Where relative to the target the item was dropped.</param>
public sealed record TreeDropEventArgs<TValue>(
    TreeItem<TValue> DraggedItem,
    TreeItem<TValue> TargetItem,
    TreeDropPosition Position);

/// <summary>How many tree nodes the user may select at once.</summary>
public enum TreeSelectionMode
{
    /// <summary>The tree is navigation only: clicking a node does not select it.</summary>
    None,
    /// <summary>One node is selected at a time (the default).</summary>
    Single,
    /// <summary>Any number of nodes can be selected.</summary>
    Multiple,
}

/// <summary>
/// One node of a data-driven <see cref="Tree{TValue}"/>. The model is the same one the ReUI tree
/// renders from <c>@headless-tree/core</c>; <see cref="Children"/> makes it hierarchical, and the
/// boolean properties provide the initial state of an uncontrolled tree.
/// </summary>
/// <typeparam name="TValue">The value type reported by selection.</typeparam>
public sealed class TreeItem<TValue>
{
    /// <summary>
    /// Stable identifier used by <c>ExpandedIds</c>, <c>CheckedIds</c> and the selection helpers.
    /// Keep it unique within the tree. When omitted the label is used as a fallback key.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The text rendered by the default item label.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>The value reported through <see cref="Tree{TValue}.SelectedValue"/>.</summary>
    public TValue? Value { get; set; }

    /// <summary>The child nodes. A node with children is a branch and gets an expand toggle.</summary>
    public IReadOnlyList<TreeItem<TValue>> Children { get; set; } = [];

    /// <summary>
    /// Marks a node as a branch even when its children are loaded lazily by
    /// <see cref="Tree{TValue}.ExpandAsync"/>. A non-empty <see cref="Children"/> also makes a branch.
    /// </summary>
    public bool HasChildren { get; set; }

    /// <summary>Optional icon rendered before the label: a <see cref="RenderFragment"/> or text.</summary>
    public object? Icon { get; set; }

    /// <summary>Disables selection, checking and expanding of this node.</summary>
    public bool Disabled { get; set; }

    /// <summary>Initial expanded state of an uncontrolled tree.</summary>
    public bool IsExpanded { get; set; }

    /// <summary>Initial selected state of an uncontrolled tree.</summary>
    public bool IsSelected { get; set; }

    /// <summary>Initial checked state of an uncontrolled checkable tree.</summary>
    public bool IsChecked { get; set; }

    /// <summary>
    /// Initial indeterminate state. In a tree with <c>AllowCheckChildren</c> the indeterminate state
    /// is derived from the checked children, so this is only a seed for the first render.
    /// </summary>
    public bool IsIndeterminate { get; set; }

    /// <summary>Set to <c>false</c> to omit this node's checkbox in a checkable tree.</summary>
    public bool Checkable { get; set; } = true;

    /// <summary>Consumer payload; the component never reads it.</summary>
    public object? Data { get; set; }
}
