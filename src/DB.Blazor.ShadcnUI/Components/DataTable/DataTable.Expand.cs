using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The expansion half of <see cref="DataTable{TItem}"/>: expand/collapse all, and lazily loaded child
/// rows nested under their parent (Radzen's <c>LoadChildData</c>/<c>RenderFragment&lt;TItem&gt; ChildRowTemplate</c>).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="RowDetail"/> describes a single detail panel per row. <see cref="LoadChildData"/>
/// instead loads a list of child items that render as real table rows below the parent, with their
/// own expanders: a tree table. The two compose — a row can show a detail panel and child rows.
/// </para>
/// <para>
/// Child lists are cached per parent row id (the expansion key), so expanding, collapsing and
/// re-expanding issues one load. A failed load is cached as an error row and is not retried until
/// the cache is cleared (a changed <see cref="Items"/> reference clears it); the exception is not
/// rethrown because one broken branch must not take the whole table down. A loading row is rendered
/// while the task is in flight.
/// </para>
/// </remarks>
public partial class DataTable<TItem>
{
    private readonly Dictionary<string, IReadOnlyList<DataTableChildRow>> _childRows =
        new(StringComparer.Ordinal);

    private readonly HashSet<string> _childLoading = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _childErrors = new(StringComparer.Ordinal);
    private IReadOnlyList<TItem>? _itemsSnapshot;
    private bool _explicitExpandAllApplied;

    /// <summary>
    /// Expands every expandable row when it is <c>true</c>; a change back to <c>false</c> collapses
    /// them. Individual rows still respect <see cref="RowCanExpand"/>. After the first application
    /// the state belongs to the user, so collapsing a row does not make the next parent render
    /// expand it again.
    /// </summary>
    [Parameter]
    public bool ExpandAll { get; set; }

    /// <summary>
    /// Renders the "Expand all rows"/"Collapse all rows" toolbar button when <see cref="RowDetail"/>
    /// or <see cref="LoadChildData"/> is set. Defaults to <c>true</c>.
    /// </summary>
    [Parameter]
    public bool ShowExpandAll { get; set; } = true;

    /// <summary>
    /// Loads the child rows of an item. Setting it enables the expander column even without
    /// <see cref="RowDetail"/>; each parent is loaded once and cached (see
    /// <see cref="ClearChildDataCache"/>).
    /// </summary>
    [Parameter]
    public Func<TItem, Task<IReadOnlyList<TItem>>>? LoadChildData { get; set; }

    /// <summary>
    /// Content of one child row. When omitted the child renders through the visible columns' cell
    /// templates, indented by depth; when set it replaces the cells with one full-width cell so a
    /// consumer can compose a compact summary.
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? ChildRowTemplate { get; set; }

    /// <summary>Text of the row shown when <see cref="LoadChildData"/> throws.</summary>
    [Parameter]
    public string? ChildLoadErrorText { get; set; }

    private string EffectiveChildLoadErrorText =>
        ChildLoadErrorText ?? ShadcnLocalizer.Get("Could not load child rows.");

    /// <summary>Whether every expandable row of the current filter is expanded.</summary>
    private bool AreAllRowsExpanded
    {
        get
        {
            var keys = ExpandableRowKeys();
            if (keys.Count == 0)
            {
                return false;
            }

            foreach (var key in keys)
            {
                if (!_expandedRows.Contains(key))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Expands every row that can expand (respecting <see cref="RowCanExpand"/>) and reports the ids.</summary>
    /// <returns>A task that completes after the expanded ids and the state were raised.</returns>
    public async Task ExpandAllRowsAsync()
    {
        if (!CanExpand)
        {
            return;
        }

        var changed = false;
        foreach (var key in ExpandableRowKeys())
        {
            changed |= _expandedRows.Add(key);
        }

        if (!changed)
        {
            return;
        }

        Invalidate();
        StateHasChanged();
        await ExpandedRowIdsChanged.InvokeAsync(SnapshotExpandedRows());
        await RaiseStateChangedAsync();
    }

    /// <summary>Collapses every expanded row and reports the empty id set.</summary>
    /// <returns>A task that completes after the expanded ids and the state were raised.</returns>
    public async Task CollapseAllRowsAsync()
    {
        if (_expandedRows.Count == 0)
        {
            return;
        }

        _expandedRows.Clear();
        _detailSheetOpen = false;
        Invalidate();
        StateHasChanged();
        await ExpandedRowIdsChanged.InvokeAsync(SnapshotExpandedRows());
        await RaiseStateChangedAsync();
    }

    /// <summary>Expands all rows or collapses them, whichever the current state is.</summary>
    /// <returns>A task that completes after the change.</returns>
    public Task ToggleExpandAllAsync() => AreAllRowsExpanded ? CollapseAllRowsAsync() : ExpandAllRowsAsync();

    /// <summary>Forgets the child-row cache and the cached errors, so the next expansion reloads.</summary>
    public void ClearChildDataCache()
    {
        _childRows.Clear();
        _childErrors.Clear();
        _childLoading.Clear();
        Invalidate();
    }

    /// <summary>The expansion keys of the expandable rows in the current filter.</summary>
    private List<string> ExpandableRowKeys()
    {
        var keys = new List<string>();
        var items = View.FilteredItems;
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (!CanExpandRow(item))
            {
                continue;
            }

            keys.Add(GetRowId(item) ?? RowKey(null, index));
        }

        return keys;
    }

    /// <summary>Applies <see cref="ExpandAll"/> when the parameter changes, like <c>ExpandedRowIds</c>.</summary>
    private void ApplyExpandAllParameter()
    {
        if (State is not null || _explicitExpandAllApplied == ExpandAll)
        {
            return;
        }

        _explicitExpandAllApplied = ExpandAll;
        if (ExpandAll)
        {
            foreach (var key in ExpandableRowKeys())
            {
                _expandedRows.Add(key);
            }
        }
        else
        {
            _expandedRows.Clear();
        }

        Invalidate();
    }

    /// <summary>Drops the child cache when the row source is replaced.</summary>
    private void TrackChildDataSource()
    {
        if (ReferenceEquals(_itemsSnapshot, Items))
        {
            return;
        }

        _itemsSnapshot = Items;
        _childRows.Clear();
        _childErrors.Clear();
        _childLoading.Clear();
    }

    /// <summary>
    /// Starts the loads the current expansion state needs after a render. Doing it here (rather
    /// than inside the row template) keeps rendering free of side effects and also covers a
    /// controlled <c>ExpandedRowIds</c> that arrived expanded.
    /// </summary>
    private void AfterRenderChildren()
    {
        if (_disposed || LoadChildData is null)
        {
            return;
        }

        foreach (var row in View.DisplayRows)
        {
            if (row is DataTableItemRow itemRow && IsRowExpanded(itemRow.Leaf))
            {
                EnsureChildRows(itemRow.Leaf.Key, itemRow.Leaf.Item, depth: 0);
            }
        }

        WalkExpandedChildren();
    }

    private void WalkExpandedChildren()
    {
        foreach (var rows in _childRows.Values.ToList())
        {
            WalkExpandedChildren(rows);
        }
    }

    private void WalkExpandedChildren(IReadOnlyList<DataTableChildRow> rows)
    {
        foreach (var row in rows)
        {
            if (!_expandedRows.Contains(row.Key))
            {
                continue;
            }

            EnsureChildRows(row.Key, row.Item, row.Depth);
            if (_childRows.TryGetValue(row.Key, out var children))
            {
                WalkExpandedChildren(children);
            }
        }
    }

    private void EnsureChildRows(string key, TItem item, int depth)
    {
        if (LoadChildData is null || _childRows.ContainsKey(key) || _childLoading.Contains(key) ||
            _childErrors.ContainsKey(key))
        {
            return;
        }

        _ = LoadChildRowsAsync(key, item, depth);
    }

    private async Task LoadChildRowsAsync(string key, TItem item, int depth)
    {
        var load = LoadChildData;
        if (load is null)
        {
            return;
        }

        _childLoading.Add(key);
        Invalidate();
        StateHasChanged();
        try
        {
            var children = await load(item) ?? Array.Empty<TItem>();
            if (_disposed)
            {
                return;
            }

            var rows = new List<DataTableChildRow>(children.Count);
            for (var index = 0; index < children.Count; index++)
            {
                var child = children[index];
                var childId = RowId is null ? "row-" + index.ToString(CultureInfo.InvariantCulture) : GetRowId(child);
                var childKey = key + "/" + (childId ?? "row-" + index.ToString(CultureInfo.InvariantCulture));
                rows.Add(new DataTableChildRow(
                    child,
                    childKey,
                    depth + 1,
                    CanExpandRow(child)));
            }

            _childRows[key] = rows;
        }
        catch (Exception)
        {
            _childErrors[key] = EffectiveChildLoadErrorText;
        }
        finally
        {
            _childLoading.Remove(key);
            if (!_disposed)
            {
                Invalidate();
                StateHasChanged();
            }
        }
    }

    private IReadOnlyList<DataTableChildRow> ChildRowsFor(string key) =>
        _childRows.TryGetValue(key, out var rows) ? rows : Array.Empty<DataTableChildRow>();

    private bool IsChildExpanded(DataTableChildRow row) => _expandedRows.Contains(row.Key);

    private async Task ToggleChildExpandedAsync(DataTableChildRow row)
    {
        if (!_expandedRows.Add(row.Key))
        {
            _expandedRows.Remove(row.Key);
        }

        Invalidate();
        StateHasChanged();
        await ExpandedRowIdsChanged.InvokeAsync(SnapshotExpandedRows());
        await RaiseStateChangedAsync();
    }

    private IReadOnlySet<string> SnapshotExpandedRows() =>
        new HashSet<string>(_expandedRows, StringComparer.Ordinal);

    /// <summary>One loaded child row; <see cref="Depth"/> is its indentation level (1 = direct child).</summary>
    private sealed record DataTableChildRow(TItem Item, string Key, int Depth, bool Expandable);
}
