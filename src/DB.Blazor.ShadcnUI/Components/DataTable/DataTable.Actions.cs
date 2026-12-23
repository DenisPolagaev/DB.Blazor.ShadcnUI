using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The row/bulk/filtered actions half of <see cref="DataTable{TItem}"/>: a custom
/// <see cref="RowActions"/> trailing column and a declarative <see cref="Actions"/> list whose
/// scoped actions render their menus/buttons automatically.
/// </summary>
public partial class DataTable<TItem>
{
    private IReadOnlyList<DataTableAction<TItem>>? _actionsSnapshot;
    private IReadOnlyList<DataTableAction<TItem>> _rowActions = Array.Empty<DataTableAction<TItem>>();
    private IReadOnlyList<DataTableAction<TItem>> _bulkActions = Array.Empty<DataTableAction<TItem>>();
    private IReadOnlyList<DataTableAction<TItem>> _filteredActions = Array.Empty<DataTableAction<TItem>>();

    /// <summary>
    /// Renders custom content in a trailing row-actions column (stickied to the inline end). When
    /// omitted, <see cref="Actions"/> with <see cref="DataTableActionScope.Row"/> render the
    /// built-in "Open menu" dropdown instead.
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? RowActions { get; set; }

    /// <summary>
    /// Declarative actions. Row actions render in the trailing column menu, bulk actions in the
    /// selection bar, and filtered-all actions in the toolbar actions menu.
    /// </summary>
    [Parameter]
    public IReadOnlyList<DataTableAction<TItem>>? Actions { get; set; }

    private bool CanRowActions => RowActions is not null || _rowActions.Count > 0;

    private bool HasFilteredActions => _filteredActions.Count > 0;

    private RenderFragment<int>? EffectiveSelectionBarContent =>
        SelectionBarContent ?? (_bulkActions.Count > 0 ? BulkActionsFragment : null);

    private void UpdateActions()
    {
        if (ReferenceEquals(_actionsSnapshot, Actions))
        {
            return;
        }

        _actionsSnapshot = Actions;
        var row = new List<DataTableAction<TItem>>();
        var bulk = new List<DataTableAction<TItem>>();
        var filtered = new List<DataTableAction<TItem>>();
        if (Actions is not null)
        {
            foreach (var action in Actions)
            {
                switch (action.Scope)
                {
                    case DataTableActionScope.Row:
                        row.Add(action);
                        break;
                    case DataTableActionScope.Bulk:
                        bulk.Add(action);
                        break;
                    case DataTableActionScope.FilteredAll:
                        filtered.Add(action);
                        break;
                }
            }
        }

        _rowActions = row;
        _bulkActions = bulk;
        _filteredActions = filtered;
    }

    private DataTableActionContext<TItem> CreateRowContext(TItem item)
    {
        var id = GetRowId(item);
        return new DataTableActionContext<TItem>
        {
            Scope = DataTableActionScope.Row,
            Item = item,
            Items = new[] { item },
            RowIds = id is null ? Array.Empty<string>() : new[] { id },
            TotalCount = 1,
        };
    }

    private DataTableActionContext<TItem> CreateBulkContext()
    {
        var ids = _selected.OrderBy(id => id, StringComparer.Ordinal).ToList();
        var items = new List<TItem>();
        foreach (var item in Items)
        {
            if (GetRowId(item) is { } id && _selected.Contains(id))
            {
                items.Add(item);
            }
        }

        return new DataTableActionContext<TItem>
        {
            Scope = DataTableActionScope.Bulk,
            Items = items,
            RowIds = ids,
            TotalCount = ids.Count,
        };
    }

    private DataTableActionContext<TItem> CreateFilteredContext()
    {
        var view = View;
        return new DataTableActionContext<TItem>
        {
            Scope = DataTableActionScope.FilteredAll,
            Items = view.FilteredItems,
            RowIds = view.FilteredRowIds,
            TotalCount = view.FilteredCount,
        };
    }

    private async Task InvokeActionAsync(DataTableAction<TItem> action, DataTableActionContext<TItem> context)
    {
        if (action.IsEnabled is not null && !action.IsEnabled(context))
        {
            return;
        }

        if (action.OnInvoke is not null)
        {
            await action.OnInvoke(context);
        }
    }
}
