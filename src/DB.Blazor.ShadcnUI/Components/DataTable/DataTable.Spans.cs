using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Composite cells (<c>rowspan</c>/<c>colspan</c>) and imperative scrolling/focus commands of
/// <see cref="DataTable{TItem}"/>.
/// </summary>
public partial class DataTable<TItem>
{
    private Dictionary<string, DataTableCellSpan>? _cellSpans;

    /// <summary>
    /// Extra rows/columns covered by a composite cell. Built once per view so a covered cell is
    /// omitted and the row stays exactly <c>ColumnCount</c> cells wide.
    /// </summary>
    private readonly record struct DataTableCellSpan(bool Covered, int ColSpan, int RowSpan);

    /// <summary>The span of <paramref name="column"/> in the row of <paramref name="leaf"/>.</summary>
    private DataTableCellSpan CellSpanFor(DataTableLeaf leaf, DataTableColumn<TItem> column)
    {
        var spans = _cellSpans ??= BuildCellSpans(View.DisplayRows);
        return spans.TryGetValue(CellSpanKey(leaf.Key, column.Id), out var span)
            ? span
            : default;
    }

    private static string CellSpanKey(string rowKey, string columnId) =>
        string.Concat(rowKey, "\u001f", columnId);

    /// <summary>
    /// Walks the displayed rows in order and resolves <see cref="DataTableColumn{TItem}.ColSpan"/>
    /// and <see cref="DataTableColumn{TItem}.RowSpan"/> into a lookup. A rowspan never crosses a
    /// group/detail/footer row, because those rows reset the active row spans.
    /// </summary>
    private Dictionary<string, DataTableCellSpan> BuildCellSpans(IReadOnlyList<DataTableRowView> rows)
    {
        var result = new Dictionary<string, DataTableCellSpan>(StringComparer.Ordinal);
        var columns = RenderedColumns;
        if (columns.Count == 0)
        {
            return result;
        }

        var remaining = new int[columns.Count];
        var itemRowsRemaining = 0;
        foreach (var row in rows)
        {
            if (row is DataTableItemRow)
            {
                itemRowsRemaining++;
            }
        }

        foreach (var row in rows)
        {
            if (row is not DataTableItemRow itemRow)
            {
                Array.Clear(remaining);
                continue;
            }

            var leaf = itemRow.Leaf;
            var covered = new bool[columns.Count];
            var next = new int[columns.Count];
            for (var index = 0; index < columns.Count; index++)
            {
                if (remaining[index] > 0)
                {
                    covered[index] = true;
                    next[index] = remaining[index] - 1;
                }
            }

            for (var index = 0; index < columns.Count; index++)
            {
                var column = columns[index];
                var key = CellSpanKey(leaf.Key, column.Id);
                if (covered[index])
                {
                    result[key] = new DataTableCellSpan(true, 1, 1);
                    continue;
                }

                var colSpan = Math.Clamp(column.ColSpan?.Invoke(leaf.Item) ?? 1, 1, columns.Count - index);
                var rowSpan = Math.Clamp(column.RowSpan?.Invoke(leaf.Item) ?? 1, 1, Math.Max(1, itemRowsRemaining));
                result[key] = new DataTableCellSpan(false, colSpan, rowSpan);

                for (var spanned = index + 1; spanned < index + colSpan; spanned++)
                {
                    covered[spanned] = true;
                    result[CellSpanKey(leaf.Key, columns[spanned].Id)] = new DataTableCellSpan(true, 1, 1);
                    if (rowSpan > 1)
                    {
                        next[spanned] = Math.Max(next[spanned], rowSpan - 1);
                    }
                }

                if (rowSpan > 1)
                {
                    next[index] = Math.Max(next[index], rowSpan - 1);
                }
            }

            remaining = next;
            itemRowsRemaining--;
        }

        return result;
    }

    /// <summary>
    /// Scrolls the row with <paramref name="rowId"/> into view. Rows without an explicit
    /// <see cref="RowId"/> are addressed by their generated key only through <c>ScrollToRowAsync(TItem)</c>.
    /// </summary>
    /// <param name="rowId">The value of <see cref="RowId"/> for the row.</param>
    /// <param name="focus">When <see langword="true"/> moves keyboard focus to the row as well.</param>
    public async Task ScrollToRowAsync(string rowId, bool focus = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rowId);
        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is not null)
            {
                await ShadcnJs.InvokeVoidAsync(_resizeModule, "scrollTableRow", _rootElement, rowId, focus);
            }
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    /// <summary>Scrolls the row of <paramref name="item"/> into view.</summary>
    /// <param name="item">The row item.</param>
    /// <param name="focus">When <see langword="true"/> moves keyboard focus to the row as well.</param>
    public Task ScrollToRowAsync(TItem item, bool focus = false) =>
        GetRowId(item) is { } id ? ScrollToRowAsync(id, focus) : Task.CompletedTask;

    /// <summary>Focuses a body cell of the row.</summary>
    /// <param name="rowId">The value of <see cref="RowId"/> for the row.</param>
    /// <param name="columnId">The id of the column.</param>
    public async Task FocusCellAsync(string rowId, string columnId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rowId);
        ArgumentException.ThrowIfNullOrWhiteSpace(columnId);
        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is not null)
            {
                await ShadcnJs.InvokeVoidAsync(_resizeModule, "focusTableCell", _rootElement, rowId, columnId);
            }
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    /// <summary>Focuses a body cell of the row of <paramref name="item"/>.</summary>
    /// <param name="item">The row item.</param>
    /// <param name="columnId">The id of the column.</param>
    public Task FocusCellAsync(TItem item, string columnId) =>
        GetRowId(item) is { } id ? FocusCellAsync(id, columnId) : Task.CompletedTask;
}
