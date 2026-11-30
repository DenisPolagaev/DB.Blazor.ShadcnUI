namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The direction a <see cref="Sortable"/> group's items flow in, and therefore the axes a drag moves along.</summary>
public enum SortableAxis
{
    /// <summary>Items stack top to bottom; dragging moves them up and down.</summary>
    Vertical,
    /// <summary>Items sit left to right; dragging moves them left and right.</summary>
    Horizontal,
    /// <summary>Items wrap into a grid; dragging uses both axes.</summary>
    Grid,
}

/// <summary>One item of a <see cref="Sortable"/> list.</summary>
public sealed class SortableItem
{
    /// <summary>Stable identifier, rendered as <c>data-id</c> and used by the JS module.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Text rendered by the default item template.</summary>
    public string? Label { get; set; }

    /// <summary>Consumer payload; the component never reads it.</summary>
    public object? Value { get; set; }

    /// <summary>Prevents the item from being dragged or dropped.</summary>
    public bool Disabled { get; set; }
}

/// <summary>The item and position passed to a custom <see cref="Sortable.ItemTemplate"/>.</summary>
public sealed class SortableItemContext
{
    /// <summary>The item being rendered.</summary>
    public required SortableItem Item { get; init; }

    /// <summary>The zero-based position of the item in the current order.</summary>
    public required int Index { get; init; }

    /// <summary>True while the item is being dragged.</summary>
    public bool IsDragging { get; init; }

    /// <summary>True when the item cannot be moved.</summary>
    public bool Disabled => Item.Disabled;
}

/// <summary>The result of a completed reorder, raised through <see cref="Sortable.Reorder"/>.</summary>
public sealed class SortableReorderEventArgs : EventArgs
{
    /// <summary>Creates the event payload.</summary>
    /// <param name="item">The moved item.</param>
    /// <param name="oldIndex">Its index before the move.</param>
    /// <param name="newIndex">Its index after the move.</param>
    public SortableReorderEventArgs(SortableItem item, int oldIndex, int newIndex)
    {
        Item = item;
        OldIndex = oldIndex;
        NewIndex = newIndex;
    }

    /// <summary>The moved item.</summary>
    public SortableItem Item { get; }

    /// <summary>The item's stable id.</summary>
    public string Id => Item.Id;

    /// <summary>The index the item had before the move.</summary>
    public int OldIndex { get; }

    /// <summary>The index the item has after the move.</summary>
    public int NewIndex { get; }
}

/// <summary>Maps <see cref="SortableAxis"/> onto the <c>data-axis</c> strings the JS module reads.</summary>
public static class SortableNames
{
    /// <summary><see cref="SortableAxis"/> → <c>vertical</c>/<c>horizontal</c>/<c>grid</c>.</summary>
    public static string ToDataValue(this SortableAxis axis) => axis switch
    {
        SortableAxis.Horizontal => "horizontal",
        SortableAxis.Grid => "grid",
        _ => "vertical",
    };
}
