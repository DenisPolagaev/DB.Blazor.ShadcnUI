using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The column-filter and faceting half of <see cref="DataTable{TItem}"/>: the text/faceted filter
/// state, the distinct-value counts the faceted filter shows, and the callbacks that carry the
/// <c>ColumnFiltersState</c> to a server in <see cref="ManualFiltering"/> mode.
/// </summary>
public partial class DataTable<TItem>
{
    private static readonly IReadOnlySet<string> EmptyFacetValues = new HashSet<string>(StringComparer.Ordinal);

    private bool HasColumnFilters =>
        _columnFilterText.Count > 0 || _facetFilters.Any(entry => entry.Value.Count > 0);

    private bool HasColumnTextFilter(DataTableColumn<TItem> column) =>
        column.FilterKind == DataTableColumnFilterKind.Text &&
        (column.FilterText is not null || column.SearchText is not null);

    private bool HasColumnFacetedFilter(DataTableColumn<TItem> column) =>
        column.FilterKind == DataTableColumnFilterKind.Faceted && column.FacetKey is not null;

    private string ColumnFilterText(DataTableColumn<TItem> column) =>
        _columnFilterText.TryGetValue(column.Id, out var value) ? value : string.Empty;

    private string ColumnFilterPlaceholder(DataTableColumn<TItem> column) =>
        column.FilterPlaceholder ?? "Filter " + column.Header + "…";

    private IReadOnlySet<string> SelectedFacetValues(DataTableColumn<TItem> column) =>
        _facetFilters.TryGetValue(column.Id, out var values) ? values : EmptyFacetValues;

    /// <summary>
    /// The facet options: the explicit <see cref="DataTableColumn{TItem}.Facets"/> list when given
    /// (the tasks example's <c>statuses</c>/<c>priorities</c>), otherwise the distinct
    /// <see cref="DataTableColumn{TItem}.FacetKey"/> values sorted case-insensitively.
    /// </summary>
    private IReadOnlyList<DataTableFacetOption> FacetOptions(DataTableColumn<TItem> column)
    {
        if (column.Facets is not null)
        {
            return column.Facets;
        }

        return FacetCounts(column).Keys
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(value => value, StringComparer.Ordinal)
            .Select(value => new DataTableFacetOption { Value = value, Label = value })
            .ToList();
    }

    /// <summary>
    /// The distinct-value counts of a facet (<c>getFacetedUniqueValues</c>), computed over the
    /// globally filtered rows with every column filter applied except this column's own — the
    /// faceted row model's contract.
    /// </summary>
    private IReadOnlyDictionary<string, int> FacetCounts(DataTableColumn<TItem> column)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        if (column.FacetKey is null)
        {
            return counts;
        }

        foreach (var item in FacetRows(column))
        {
            var value = column.FacetKey(item);
            if (value is null)
            {
                continue;
            }

            counts[value] = counts.TryGetValue(value, out var count) ? count + 1 : 1;
        }

        return counts;
    }

    private int FacetCount(DataTableColumn<TItem> column, string value) =>
        FacetCounts(column).TryGetValue(value, out var count) ? count : 0;

    private IEnumerable<TItem> FacetRows(DataTableColumn<TItem> column)
    {
        if (ManualFiltering)
        {
            foreach (var item in Items)
            {
                yield return item;
            }

            yield break;
        }

        var term = _filter.Trim();
        foreach (var item in Items)
        {
            if (MatchesGlobalFilter(item, term) && MatchesColumnFilters(item, column.Id))
            {
                yield return item;
            }
        }
    }

    private bool MatchesGlobalFilter(TItem item, string term)
    {
        if (term.Length == 0)
        {
            return true;
        }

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

    private bool MatchesColumnFilters(TItem item, string? skipColumnId)
    {
        if (ManualFiltering)
        {
            return true;
        }

        foreach (var column in Columns)
        {
            if (string.Equals(column.Id, skipColumnId, StringComparison.Ordinal))
            {
                continue;
            }

            if (_columnFilterText.TryGetValue(column.Id, out var term) && term.Length > 0)
            {
                var accessor = column.FilterText ?? column.SearchText;
                if (accessor is not null)
                {
                    var value = accessor(item);
                    if (string.IsNullOrEmpty(value) || !value.Contains(term, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
            }

            if (_facetFilters.TryGetValue(column.Id, out var selected) && selected.Count > 0)
            {
                var value = column.FacetKey?.Invoke(item);
                if (value is null || !selected.Contains(value))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private async Task OnColumnFilterChangedAsync(DataTableColumn<TItem> column, string? value)
    {
        var next = value ?? string.Empty;
        if (_columnFilterText.TryGetValue(column.Id, out var current) &&
            string.Equals(current, next, StringComparison.Ordinal))
        {
            return;
        }

        // The upstream input keeps an empty string in the filter state; "Reset" therefore stays
        // visible until the filter is cleared, exactly like `columnFilters.length > 0`.
        _columnFilterText[column.Id] = next;
        _view = null;
        await ResetPageAsync();
        await ColumnFiltersChanged.InvokeAsync(SnapshotColumnFilters());
    }

    private async Task ToggleFacetAsync(DataTableColumn<TItem> column, string value)
    {
        if (!_facetFilters.TryGetValue(column.Id, out var selected))
        {
            selected = new HashSet<string>(StringComparer.Ordinal);
            _facetFilters.Add(column.Id, selected);
        }

        if (!selected.Add(value))
        {
            selected.Remove(value);
        }

        if (selected.Count == 0)
        {
            _facetFilters.Remove(column.Id);
        }

        _view = null;
        await ResetPageAsync();
        await ColumnFiltersChanged.InvokeAsync(SnapshotColumnFilters());
    }

    private async Task ClearFacetAsync(DataTableColumn<TItem> column)
    {
        if (!_facetFilters.Remove(column.Id))
        {
            return;
        }

        _view = null;
        await ResetPageAsync();
        await ColumnFiltersChanged.InvokeAsync(SnapshotColumnFilters());
    }

    private async Task ResetColumnFiltersAsync()
    {
        if (_columnFilterText.Count == 0 && _facetFilters.Count == 0)
        {
            return;
        }

        _columnFilterText.Clear();
        _facetFilters.Clear();
        _view = null;
        await ResetPageAsync();
        await ColumnFiltersChanged.InvokeAsync(Array.Empty<DataTableColumnFilter>());
    }

    private IReadOnlyList<DataTableColumnFilter> SnapshotColumnFilters()
    {
        var filters = new List<DataTableColumnFilter>();
        foreach (var column in Columns)
        {
            if (_columnFilterText.TryGetValue(column.Id, out var text))
            {
                filters.Add(new DataTableColumnFilter(column.Id, new[] { text }));
            }

            if (_facetFilters.TryGetValue(column.Id, out var values) && values.Count > 0)
            {
                filters.Add(new DataTableColumnFilter(
                    column.Id,
                    values.OrderBy(value => value, StringComparer.Ordinal).ToList()));
            }
        }

        return filters;
    }
}
