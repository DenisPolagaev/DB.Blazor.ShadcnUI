using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A generic, stateful data table built on the ported <see cref="Table"/> primitives — the C#
/// replacement for the <c>@tanstack/react-table</c> table the upstream Data Table guide builds.
/// </summary>
/// <remarks>
/// Sorting, global filtering, pagination, row selection and column visibility all live here.
/// Upstream has no data-table registry component (the docs guide composes one), so the wrappers
/// carry port-only <c>data-slot="data-table*"</c> markers; the table itself still renders through
/// <see cref="Table"/>, <see cref="TableHeader"/>, <see cref="TableBody"/>, <see cref="TableRow"/>,
/// <see cref="TableHead"/> and <see cref="TableCell"/>, keeping the <c>table</c> slot contract.
/// </remarks>
public partial class DataTable<TItem> : ShadcnComponent
{
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private readonly HashSet<string> _hiddenColumns = new(StringComparer.Ordinal);

    private string _filter = string.Empty;
    private int _page = 1;
    private int _pageSize = 10;
    private int _pageSizeParameter;
    private string? _sortColumnId;
    private DataTableSortDirection _sortDirection;
    private TableView? _view;
    private IReadOnlyList<DataTableColumn<TItem>>? _columnsSnapshot;
    private IReadOnlySet<string>? _selectedSnapshot;

    /// <summary>The rows to display.</summary>
    [Parameter]
    public IReadOnlyList<TItem> Items { get; set; } = Array.Empty<TItem>();

    /// <summary>The column definitions, in display order.</summary>
    [Parameter]
    public IReadOnlyList<DataTableColumn<TItem>> Columns { get; set; } = Array.Empty<DataTableColumn<TItem>>();

    /// <summary>
    /// Row identity. When set the table renders the leading checkbox column and reports selection
    /// through <see cref="SelectedIdsChanged"/>; when <c>null</c> there is no selection at all.
    /// </summary>
    [Parameter]
    public Func<TItem, string>? RowId { get; set; }

    /// <summary>Placeholder of the toolbar filter input.</summary>
    [Parameter]
    public string FilterPlaceholder { get; set; } = "Filter…";

    /// <summary>Rows per page. Defaults to <c>10</c>, like TanStack's pagination defaults.</summary>
    [Parameter]
    public int PageSize { get; set; } = 10;

    /// <summary>The rows-per-page options rendered by the footer select.</summary>
    [Parameter]
    public IReadOnlyList<int> PageSizeOptions { get; set; } = new[] { 10, 20, 30, 40, 50 };

    /// <summary>
    /// Enables the selection column. Selection additionally requires <see cref="RowId"/>, so the
    /// effective default is "on exactly when <see cref="RowId"/> is set".
    /// </summary>
    [Parameter]
    public bool Selectable { get; set; } = true;

    /// <summary>Text of the row spanning the table when no row matches.</summary>
    [Parameter]
    public string EmptyText { get; set; } = "No results.";

    /// <summary>Controlled selection (<c>@bind-SelectedIds</c>); <c>null</c> keeps it internal.</summary>
    [Parameter]
    public IReadOnlySet<string>? SelectedIds { get; set; }

    /// <summary>Raised with the complete selection after a row or the page header checkbox toggles.</summary>
    [Parameter]
    public EventCallback<IReadOnlySet<string>> SelectedIdsChanged { get; set; }

    /// <summary>Shows the filter input and the "View" column-visibility dropdown.</summary>
    [Parameter]
    public bool ShowToolbar { get; set; } = true;

    /// <summary>Shows the footer (selection count, rows-per-page, page controls).</summary>
    [Parameter]
    public bool ShowPagination { get; set; } = true;

    /// <summary>Optional caption rendered through <see cref="TableCaption"/>.</summary>
    [Parameter]
    public string? Caption { get; set; }

    private string? Classes => MergeClass("w-full");

    private TableView View => _view ??= BuildView();

    private bool CanSelect => Selectable && RowId is not null;

    private bool HasHideableColumns
    {
        get
        {
            foreach (var column in Columns)
            {
                if (column.Hideable)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private IReadOnlyList<DataTableColumn<TItem>> VisibleColumns
    {
        get
        {
            var visible = new List<DataTableColumn<TItem>>(Columns.Count);
            foreach (var column in Columns)
            {
                if (!_hiddenColumns.Contains(column.Id))
                {
                    visible.Add(column);
                }
            }

            return visible;
        }
    }

    private IReadOnlyList<DataTableColumn<TItem>> HideableColumns
    {
        get
        {
            var hideable = new List<DataTableColumn<TItem>>();
            foreach (var column in Columns)
            {
                if (column.Hideable)
                {
                    hideable.Add(column);
                }
            }

            return hideable;
        }
    }

    private int ColumnCount => VisibleColumns.Count + (CanSelect ? 1 : 0);

    private string PageSizeValue => _pageSize.ToString(CultureInfo.InvariantCulture);

    private string PageInfo =>
        "Page " + View.Page.ToString(CultureInfo.InvariantCulture) +
        " of " + View.PageCount.ToString(CultureInfo.InvariantCulture);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // A parent render can hand over a new (or mutated) Items list, so never reuse the view.
        _view = null;

        if (!ReferenceEquals(_columnsSnapshot, Columns))
        {
            _columnsSnapshot = Columns;
            foreach (var column in Columns)
            {
                if (!column.Visible)
                {
                    _hiddenColumns.Add(column.Id);
                }
            }
        }

        if (_pageSizeParameter != PageSize)
        {
            _pageSizeParameter = PageSize;
            _pageSize = Math.Max(1, PageSize);
            _page = 1;
        }

        if (!ReferenceEquals(_selectedSnapshot, SelectedIds))
        {
            _selectedSnapshot = SelectedIds;
            _selected.Clear();
            if (SelectedIds is not null)
            {
                _selected.UnionWith(SelectedIds);
            }
        }
    }

    private TableView BuildView()
    {
        var term = _filter.Trim();
        var filtered = new List<TItem>();
        foreach (var item in Items)
        {
            if (term.Length == 0 || MatchesFilter(item, term))
            {
                filtered.Add(item);
            }
        }

        var ordered = SortItems(filtered);

        var pageCount = Math.Max(1, (int)Math.Ceiling(ordered.Count / (double)_pageSize));
        var page = Math.Clamp(_page, 1, pageCount);
        var pageItems = new List<TItem>();
        for (var index = (page - 1) * _pageSize; index < ordered.Count && pageItems.Count < _pageSize; index++)
        {
            pageItems.Add(ordered[index]);
        }

        var pageRowIds = new List<string>();
        var selectedOnPage = 0;
        var rowId = RowId;
        if (CanSelect && rowId is not null)
        {
            foreach (var item in pageItems)
            {
                var id = rowId(item);
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                pageRowIds.Add(id);
                if (_selected.Contains(id))
                {
                    selectedOnPage++;
                }
            }
        }

        var selectedTotal = 0;
        if (CanSelect && rowId is not null)
        {
            foreach (var item in filtered)
            {
                var id = rowId(item);
                if (!string.IsNullOrEmpty(id) && _selected.Contains(id))
                {
                    selectedTotal++;
                }
            }
        }

        return new TableView(
            pageItems,
            page,
            pageCount,
            pageRowIds,
            filtered.Count,
            selectedTotal,
            pageRowIds.Count > 0 && selectedOnPage == pageRowIds.Count,
            selectedOnPage > 0 && selectedOnPage < pageRowIds.Count);
    }

    private bool MatchesFilter(TItem item, string term)
    {
        foreach (var column in Columns)
        {
            if (column.SearchText is null)
            {
                continue;
            }

            var text = column.SearchText(item);
            if (!string.IsNullOrEmpty(text) && text.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private List<TItem> SortItems(List<TItem> items)
    {
        if (_sortDirection == DataTableSortDirection.None || string.IsNullOrEmpty(_sortColumnId))
        {
            return items;
        }

        DataTableColumn<TItem>? column = null;
        foreach (var candidate in Columns)
        {
            if (string.Equals(candidate.Id, _sortColumnId, StringComparison.Ordinal))
            {
                column = candidate;
                break;
            }
        }

        if (column is null || column.SortKey is null)
        {
            return items;
        }

        var sortKey = column.SortKey;
        var indexed = new List<(TItem Item, IComparable? Key, int Index)>(items.Count);
        for (var index = 0; index < items.Count; index++)
        {
            indexed.Add((items[index], sortKey(items[index]), index));
        }

        // OrderBy/OrderByDescending are stable; ThenBy(index) makes that explicit even if a future
        // runtime changed the guarantee (TanStack's sorted row model keeps ties in data order too).
        var comparer = DataTableValueComparer.Instance;
        var sorted = _sortDirection == DataTableSortDirection.Ascending
            ? indexed.OrderBy(entry => entry.Key, comparer).ThenBy(entry => entry.Index)
            : indexed.OrderByDescending(entry => entry.Key, comparer).ThenBy(entry => entry.Index);

        return sorted.Select(entry => entry.Item).ToList();
    }

    private bool IsSortable(DataTableColumn<TItem> column) => column.Sortable && column.SortKey is not null;

    private bool IsColumnVisible(DataTableColumn<TItem> column) => !_hiddenColumns.Contains(column.Id);

    private string SortLabel(DataTableColumn<TItem> column) => "Sort by " + column.Header;

    private string? AriaSortFor(DataTableColumn<TItem> column)
    {
        if (!string.Equals(column.Id, _sortColumnId, StringComparison.Ordinal))
        {
            return null;
        }

        return _sortDirection switch
        {
            DataTableSortDirection.Ascending => "ascending",
            DataTableSortDirection.Descending => "descending",
            _ => "none",
        };
    }

    private string SortIndicatorClass(DataTableColumn<TItem> column)
    {
        if (string.Equals(column.Id, _sortColumnId, StringComparison.Ordinal))
        {
            return _sortDirection switch
            {
                DataTableSortDirection.Ascending => "ml-1 size-4 rotate-180",
                DataTableSortDirection.Descending => "ml-1 size-4",
                _ => "ml-1 size-4 opacity-40",
            };
        }

        return "ml-1 size-4 opacity-40";
    }

    private static readonly RenderFragment NoContent = _ => { };

    private static RenderFragment HeaderContent(DataTableColumn<TItem> column) =>
        column.HeaderTemplate ?? BuildHeader(column);

    private static RenderFragment BuildHeader(DataTableColumn<TItem> column) =>
        builder => builder.AddContent(0, column.Header);

    private static RenderFragment CellContent(DataTableColumn<TItem> column, TItem item) =>
        column.Cell?.Invoke(item) ?? NoContent;

    private string? GetRowId(TItem item)
    {
        var rowId = RowId;
        if (rowId is null)
        {
            return null;
        }

        var id = rowId(item);
        return string.IsNullOrEmpty(id) ? null : id;
    }

    private static string RowKey(string? id, int index) =>
        id ?? "row-" + index.ToString(CultureInfo.InvariantCulture);

    private static string SizeValue(int size) => size.ToString(CultureInfo.InvariantCulture);

    private void ToggleSort(DataTableColumn<TItem> column)
    {
        if (!IsSortable(column))
        {
            return;
        }

        if (string.Equals(_sortColumnId, column.Id, StringComparison.Ordinal))
        {
            _sortDirection = _sortDirection switch
            {
                DataTableSortDirection.None => DataTableSortDirection.Ascending,
                DataTableSortDirection.Ascending => DataTableSortDirection.Descending,
                _ => DataTableSortDirection.None,
            };
        }
        else
        {
            _sortColumnId = column.Id;
            _sortDirection = DataTableSortDirection.Ascending;
        }

        _page = 1;
        _view = null;
    }

    private void OnFilterChanged(string? value)
    {
        var next = value ?? string.Empty;
        if (string.Equals(_filter, next, StringComparison.Ordinal))
        {
            return;
        }

        _filter = next;
        _page = 1;
        _view = null;
    }

    private void OnPageSizeChanged(string? value)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) || size < 1)
        {
            return;
        }

        _pageSize = size;
        _page = 1;
        _view = null;
    }

    private void GoToPage(int page)
    {
        _page = Math.Clamp(page, 1, View.PageCount);
        _view = null;
    }

    private void SetColumnVisible(DataTableColumn<TItem> column, bool visible)
    {
        if (!column.Hideable)
        {
            return;
        }

        if (visible)
        {
            _hiddenColumns.Remove(column.Id);
        }
        else
        {
            _hiddenColumns.Add(column.Id);
        }
    }

    private async Task SetRowSelectedAsync(TItem item, bool selected)
    {
        var id = GetRowId(item);
        if (id is null)
        {
            return;
        }

        var changed = selected ? _selected.Add(id) : _selected.Remove(id);
        if (!changed)
        {
            return;
        }

        _view = null;
        await SelectedIdsChanged.InvokeAsync(new HashSet<string>(_selected, StringComparer.Ordinal));
    }

    private async Task TogglePageSelectionAsync()
    {
        var view = View;
        if (view.PageRowIds.Count == 0)
        {
            return;
        }

        var selectAll = !view.AllPageSelected;
        foreach (var id in view.PageRowIds)
        {
            if (selectAll)
            {
                _selected.Add(id);
            }
            else
            {
                _selected.Remove(id);
            }
        }

        _view = null;
        await SelectedIdsChanged.InvokeAsync(new HashSet<string>(_selected, StringComparer.Ordinal));
    }

    /// <summary>The rows visible for the current filter/sort/page plus the counts the footer needs.</summary>
    private sealed record TableView(
        IReadOnlyList<TItem> PageItems,
        int Page,
        int PageCount,
        IReadOnlyList<string> PageRowIds,
        int FilteredCount,
        int FilteredSelectedCount,
        bool AllPageSelected,
        bool SomePageSelected);
}

/// <summary>
/// Compares the boxed <see cref="IComparable"/> values a <c>DataTableColumn&lt;TItem&gt;.SortKey</c>
/// returns: case-insensitive for text, numeric across numeric types, chronological for dates and
/// ordinal (type-aware <c>CompareTo</c>) for everything else — the behaviour the TanStack demo gets
/// from <c>sortFn_text</c>/<c>sortFn_alphanumeric</c>. Nulls sort first.
/// </summary>
internal sealed class DataTableValueComparer : IComparer<IComparable?>
{
    /// <summary>The shared instance.</summary>
    public static readonly DataTableValueComparer Instance = new();

    private DataTableValueComparer()
    {
    }

    /// <inheritdoc />
    public int Compare(IComparable? x, IComparable? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        if (x is string left && y is string right)
        {
            return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        }

        if (IsNumeric(x) && IsNumeric(y))
        {
            if (x is double or float || y is double or float)
            {
                return Convert.ToDouble(x, CultureInfo.InvariantCulture)
                    .CompareTo(Convert.ToDouble(y, CultureInfo.InvariantCulture));
            }

            return Convert.ToDecimal(x, CultureInfo.InvariantCulture)
                .CompareTo(Convert.ToDecimal(y, CultureInfo.InvariantCulture));
        }

        if (x.GetType() == y.GetType())
        {
            return x.CompareTo(y);
        }

        return string.Compare(x.ToString(), y.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNumeric(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;
}
