namespace DB.Blazor.ShadcnUI.Components;

/// <summary>How a <see cref="Tabs{TItem}"/> list handles triggers that do not fit.</summary>
public enum TabsOverflowMode
{
    /// <summary>Every trigger stays in the list; the host is responsible for scrolling.</summary>
    None,

    /// <summary>Overflowing triggers move into a "More" dropdown at the end of the list.</summary>
    More,
}

/// <summary>
/// The tab that was closed, passed to <see cref="Tabs{TItem}.Closed"/>.
/// </summary>
/// <typeparam name="TItem">The tab value type.</typeparam>
public sealed class TabsCloseEventArgs<TItem> : EventArgs
{
    /// <summary>Creates the event payload.</summary>
    /// <param name="value">The closed tab value.</param>
    /// <param name="index">The zero-based position the tab had before it was closed.</param>
    public TabsCloseEventArgs(TItem? value, int index)
    {
        Value = value;
        Index = index;
    }

    /// <summary>The closed tab value.</summary>
    public TItem? Value { get; }

    /// <summary>Alias of <see cref="Value"/> for callers that use the component's "item" wording.</summary>
    public TItem? Item => Value;

    /// <summary>The zero-based display position the tab had before it was closed.</summary>
    public int Index { get; }
}

/// <summary>
/// One close control of a closable <see cref="Tabs{TItem}"/>, rendered by <c>TabsList</c>.
/// </summary>
/// <remarks>
/// The control is a real <c>&lt;button&gt;</c> rendered outside the <c>role="tablist"</c> element,
/// in a layer that is absolutely positioned over the list. Both alternatives are invalid: a control
/// inside the tab button is a nested interactive control (the tab role makes its children
/// presentational), and a control inside the tablist is a child that ARIA does not allow there — a
/// tablist may contain tabs only.
/// </remarks>
public sealed class TabsCloseTarget
{
    /// <summary>The accessible name of the control, e.g. <c>Close Overview</c>.</summary>
    public required string Label { get; init; }

    /// <summary>The zero-based display position of the tab; the layer uses it to line the control up.</summary>
    public required int Order { get; init; }

    /// <summary>False when closing is blocked; the control then renders disabled.</summary>
    public bool Enabled { get; init; }

    /// <summary>False when the trigger itself is hidden by the "More" overflow menu.</summary>
    public bool Visible { get; init; }

    /// <summary>Closes the tab.</summary>
    public required Func<Task> Close { get; init; }
}

/// <summary>
/// A completed tab reorder, passed to <see cref="Tabs{TItem}.Reordered"/>.
/// </summary>
/// <typeparam name="TItem">The tab value type.</typeparam>
public sealed class TabsReorderEventArgs<TItem> : EventArgs
{
    /// <summary>Creates the event payload.</summary>
    /// <param name="value">The moved tab value.</param>
    /// <param name="oldIndex">The zero-based position before the move.</param>
    /// <param name="newIndex">The zero-based position after the move.</param>
    public TabsReorderEventArgs(TItem? value, int oldIndex, int newIndex)
    {
        Value = value;
        OldIndex = oldIndex;
        NewIndex = newIndex;
    }

    /// <summary>The moved tab value.</summary>
    public TItem? Value { get; }

    /// <summary>Alias of <see cref="Value"/> for callers that use the component's "item" wording.</summary>
    public TItem? Item => Value;

    /// <summary>The zero-based position before the move.</summary>
    public int OldIndex { get; }

    /// <summary>The zero-based position after the move.</summary>
    public int NewIndex { get; }
}

/// <summary>
/// One entry of the "More" dropdown rendered by <c>TabsList</c> for triggers hidden by overflow.
/// </summary>
public sealed class TabsOverflowItem
{
    /// <summary>The tab value; boxed so the non-generic list can display it.</summary>
    public object? Value { get; init; }

    /// <summary>The trigger text shown in the dropdown.</summary>
    public required string Label { get; init; }

    /// <summary>True when this hidden tab is the selected one.</summary>
    public bool Active { get; init; }

    /// <summary>True when the hidden tab cannot be selected.</summary>
    public bool Disabled { get; init; }
}
