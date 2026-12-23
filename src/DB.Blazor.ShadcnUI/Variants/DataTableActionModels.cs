using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Which rows a <see cref="DataTableAction{TItem}"/> applies to.</summary>
public enum DataTableActionScope
{
    /// <summary>One row; rendered in the trailing row-actions column menu.</summary>
    Row,

    /// <summary>The currently selected rows; rendered in the selection action bar.</summary>
    Bulk,

    /// <summary>Every row matching the current filters; rendered in the toolbar actions menu.</summary>
    FilteredAll,
}

/// <summary>The rows and metadata passed to a <see cref="DataTableAction{TItem}"/> callback.</summary>
/// <typeparam name="TItem">The row item type.</typeparam>
public sealed class DataTableActionContext<TItem>
{
    /// <summary>The scope the action was invoked with.</summary>
    public DataTableActionScope Scope { get; init; }

    /// <summary>The row item for a <see cref="DataTableActionScope.Row"/> action; otherwise the default value.</summary>
    public TItem? Item { get; init; }

    /// <summary>The available row items in scope (one item for a row action).</summary>
    public IReadOnlyList<TItem> Items { get; init; } = Array.Empty<TItem>();

    /// <summary>The row ids in scope, matching <see cref="DataTable{TItem}.RowId"/>.</summary>
    public IReadOnlyList<string> RowIds { get; init; } = Array.Empty<string>();

    /// <summary>The total number of rows in scope (may exceed <see cref="Items"/> in server mode).</summary>
    public int TotalCount { get; init; }
}

/// <summary>
/// A declarative table action: <see cref="DataTableActionScope.Row"/> actions render in the trailing
/// column menu, <see cref="DataTableActionScope.Bulk"/> actions in the selection bar, and
/// <see cref="DataTableActionScope.FilteredAll"/> actions in the toolbar actions menu.
/// </summary>
/// <typeparam name="TItem">The row item type.</typeparam>
public sealed class DataTableAction<TItem>
{
    /// <summary>Stable action id, used as the render key.</summary>
    public required string Id { get; init; }

    /// <summary>Visible label of the menu item / button.</summary>
    public required string Label { get; init; }

    /// <summary>The scope the action is rendered and invoked with.</summary>
    public DataTableActionScope Scope { get; init; } = DataTableActionScope.Row;

    /// <summary>Optional leading icon.</summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>Renders a destructive (red) menu item when the surface supports variants.</summary>
    public bool Destructive { get; init; }

    /// <summary>Optional predicate that disables the action for a given scope.</summary>
    public Func<DataTableActionContext<TItem>, bool>? IsEnabled { get; init; }

    /// <summary>Runs when the action is chosen; the table awaits the returned task.</summary>
    public Func<DataTableActionContext<TItem>, Task>? OnInvoke { get; init; }
}
