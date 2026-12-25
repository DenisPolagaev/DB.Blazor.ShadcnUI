using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Row pinning for <see cref="DataTable{TItem}"/>: rows frozen to the top or bottom of the table
/// stay rendered above/below the paged rows and keep their normal selection, expansion and editing
/// behaviour.
/// </summary>
public partial class DataTable<TItem>
{
    private readonly HashSet<string> _pinnedRows = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pinnedBottomRows = new(StringComparer.Ordinal);
    private IReadOnlySet<string>? _pinnedRowsSnapshot;
    private IReadOnlySet<string>? _pinnedBottomRowsSnapshot;

    /// <summary>Controlled row ids pinned to the top of the table; <c>null</c> keeps them internal.</summary>
    [Parameter]
    public IReadOnlySet<string>? PinnedRowIds { get; set; }

    /// <summary>Controlled row ids pinned to the bottom of the table; <c>null</c> keeps them internal.</summary>
    [Parameter]
    public IReadOnlySet<string>? PinnedBottomRowIds { get; set; }

    /// <summary>Raised with the complete top-pinned id set after a row is pinned or unpinned.</summary>
    [Parameter]
    public EventCallback<IReadOnlySet<string>> PinnedRowIdsChanged { get; set; }

    /// <summary>Raised with the complete bottom-pinned id set after a row is pinned or unpinned.</summary>
    [Parameter]
    public EventCallback<IReadOnlySet<string>> PinnedBottomRowIdsChanged { get; set; }

    /// <summary>Whether <paramref name="rowId"/> is currently pinned.</summary>
    public bool IsRowPinned(string rowId, DataTableRowPosition position) => position switch
    {
        DataTableRowPosition.Top => _pinnedRows.Contains(rowId),
        DataTableRowPosition.Bottom => _pinnedBottomRows.Contains(rowId),
        _ => !_pinnedRows.Contains(rowId) && !_pinnedBottomRows.Contains(rowId),
    };

    private DataTableRowPosition PinnedPositionOf(DataTableLeaf leaf)
    {
        if (leaf.RowId is null)
        {
            return DataTableRowPosition.None;
        }

        if (_pinnedRows.Contains(leaf.RowId))
        {
            return DataTableRowPosition.Top;
        }

        return _pinnedBottomRows.Contains(leaf.RowId)
            ? DataTableRowPosition.Bottom
            : DataTableRowPosition.None;
    }

    private string? PinnedRowMarker(DataTableLeaf leaf) => PinnedPositionOf(leaf) switch
    {
        DataTableRowPosition.Top => "top",
        DataTableRowPosition.Bottom => "bottom",
        _ => null,
    };

    /// <summary>
    /// Pins, moves or unpins one row. The table keeps the internal sets up to date immediately and
    /// reports the new sets through <see cref="PinnedRowIdsChanged"/> / <see cref="PinnedBottomRowIdsChanged"/>.
    /// </summary>
    /// <param name="rowId">The row's <see cref="RowId"/> value.</param>
    /// <param name="position">Top, bottom or <see cref="DataTableRowPosition.None"/> to unpin.</param>
    public async Task PinRowAsync(string rowId, DataTableRowPosition position)
    {
        ArgumentNullException.ThrowIfNull(rowId);

        var topChanged = position == DataTableRowPosition.Top
            ? _pinnedRows.Add(rowId)
            : _pinnedRows.Remove(rowId);
        var bottomChanged = position == DataTableRowPosition.Bottom
            ? _pinnedBottomRows.Add(rowId)
            : _pinnedBottomRows.Remove(rowId);
        if (!topChanged && !bottomChanged)
        {
            return;
        }

        Invalidate();
        StateHasChanged();
        if (topChanged)
        {
            await PinnedRowIdsChanged.InvokeAsync(new HashSet<string>(_pinnedRows, StringComparer.Ordinal));
        }

        if (bottomChanged)
        {
            await PinnedBottomRowIdsChanged.InvokeAsync(new HashSet<string>(_pinnedBottomRows, StringComparer.Ordinal));
        }

        await RaiseStateChangedAsync();
    }

    /// <summary>Toggles the top pin of one row.</summary>
    public Task TogglePinnedRowAsync(string rowId) => PinRowAsync(
        rowId,
        _pinnedRows.Contains(rowId) ? DataTableRowPosition.None : DataTableRowPosition.Top);

    private void SyncPinnedRowParameters()
    {
        var changed = false;
        if (!ReferenceEquals(_pinnedRowsSnapshot, PinnedRowIds))
        {
            _pinnedRowsSnapshot = PinnedRowIds;
            _pinnedRows.Clear();
            if (PinnedRowIds is not null)
            {
                _pinnedRows.UnionWith(PinnedRowIds);
            }

            changed = true;
        }

        if (!ReferenceEquals(_pinnedBottomRowsSnapshot, PinnedBottomRowIds))
        {
            _pinnedBottomRowsSnapshot = PinnedBottomRowIds;
            _pinnedBottomRows.Clear();
            if (PinnedBottomRowIds is not null)
            {
                _pinnedBottomRows.UnionWith(PinnedBottomRowIds);
            }

            changed = true;
        }

        if (changed)
        {
            Invalidate();
        }
    }

    private List<DataTableItemRow> BuildPinnedRows(
        IReadOnlySet<string> ids,
        IReadOnlyList<DataTableLeaf> leaves,
        HashSet<string> consumed,
        IReadOnlySet<string>? exclude)
    {
        var rows = new List<DataTableItemRow>();
        if (ids.Count == 0)
        {
            return rows;
        }

        foreach (var id in ids)
        {
            if ((exclude is not null && exclude.Contains(id)) || !consumed.Add(id))
            {
                continue;
            }

            DataTableLeaf? leaf = null;
            foreach (var candidate in leaves)
            {
                if (string.Equals(candidate.RowId, id, StringComparison.Ordinal))
                {
                    leaf = candidate;
                    break;
                }
            }

            if (leaf is null)
            {
                for (var index = 0; index < Items.Count; index++)
                {
                    var item = Items[index];
                    if (string.Equals(GetRowId(item), id, StringComparison.Ordinal))
                    {
                        leaf = new DataTableLeaf(item, id, RowKey(id, index));
                        break;
                    }
                }
            }

            if (leaf is not null)
            {
                rows.Add(new DataTableItemRow(leaf, 0));
            }
        }

        return rows;
    }
}
