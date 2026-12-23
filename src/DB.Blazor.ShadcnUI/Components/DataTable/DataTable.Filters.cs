using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The column-filter and faceting half of <see cref="DataTable{TItem}"/>: the text/faceted filter
/// state, the distinct-value counts the faceted filter shows, the advanced condition groups and the
/// callbacks that carry the <c>ColumnFiltersState</c> to a server in <see cref="ManualFiltering"/>
/// mode.
/// </summary>
public partial class DataTable<TItem>
{
    private static readonly IReadOnlyDictionary<string, int> EmptyFacetCounts =
        new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>Per-view memo of <see cref="FacetCounts"/> - one pass over the rows per column.</summary>
    private Dictionary<string, IReadOnlyDictionary<string, int>>? _facetCounts;

    /// <summary>Per-view memo of <see cref="FacetOptions"/> - the facet list is asked for twice per render.</summary>
    private Dictionary<string, IReadOnlyList<DataTableFacetOption>>? _facetOptions;

    /// <summary>Per-view memo of <see cref="VisibleColumns"/> - the row template asks for it per row.</summary>
    private IReadOnlyList<DataTableColumn<TItem>>? _visibleColumns;

    /// <summary>Per-view memo of the joined cell class list - it used to be joined once per cell.</summary>
    private Dictionary<string, string?>? _cellClasses;

    /// <summary>Per-view memo of the joined header class list.</summary>
    private Dictionary<string, string?>? _headerClasses;

    /// <summary>Per-view memo of the joined cell style string (width plus compact padding).</summary>
    private Dictionary<string, string?>? _cellStyles;

    /// <summary>Per-view memo of the joined header style string (width plus compact height).</summary>
    private Dictionary<string, string?>? _headerStyles;

    /// <summary>Per-view memo of the complete filter snapshot the toolbar receives.</summary>
    private IReadOnlyList<DataTableColumnFilter>? _filterSnapshot;

    /// <summary>
    /// The active advanced filters, one group per column. A simple filter that carries an explicit
    /// <see cref="DataTableColumnFilter.Operator"/> is normalized into a one-condition group, so the
    /// in-memory path applies operators for every column — including a column without a filter
    /// control that only appears through <see cref="DataTableState"/>.
    /// </summary>
    private readonly Dictionary<string, DataTableFilterGroup> _advancedFilters = new(StringComparer.Ordinal);

    /// <summary>
    /// Drops the memoized view model together with the facet caches. Every state change funnels
    /// through here (and through <c>OnParametersSet</c>), so the caches can never outlive the rows
    /// they were computed from.
    /// </summary>
    private void Invalidate()
    {
        _view = null;
        _facetCounts = null;
        _facetOptions = null;
        _visibleColumns = null;
        _renderedColumns = null;
        _cellSpans = null;
        _cellClasses = null;
        _headerClasses = null;
        _cellStyles = null;
        _headerStyles = null;
        _filterSnapshot = null;
        _orderedColumns = null;
        _hideableColumns = null;
        _orderedHideableColumns = null;
        _visibleHideableColumnCount = null;
        _footerValues.Clear();
        _footerFragments.Clear();
        ClearCachedHandlers();
    }

    /// <summary>The cell class list of <paramref name="column"/>, joined and cached per column.</summary>
    private string? CellClasses(DataTableColumn<TItem> column)
    {
        _cellClasses ??= new Dictionary<string, string?>(StringComparer.Ordinal);
        if (_cellClasses.TryGetValue(column.Id, out var cached))
        {
            return cached;
        }

        var classes = Cx(column.Class, PinnedClass(column), DensityCellClass(EffectiveDensity));
        _cellClasses[column.Id] = classes;
        return classes;
    }

    /// <summary>The header class list of <paramref name="column"/>, joined and cached per column.</summary>
    private string? HeaderClasses(DataTableColumn<TItem> column)
    {
        _headerClasses ??= new Dictionary<string, string?>(StringComparer.Ordinal);
        if (_headerClasses.TryGetValue(column.Id, out var cached))
        {
            return cached;
        }

        var classes = Cx(column.HeaderClass, PinnedClass(column, header: true), DensityHeaderClass(EffectiveDensity));
        _headerClasses[column.Id] = classes;
        return classes;
    }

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

        var cache = _facetOptions ??= new Dictionary<string, IReadOnlyList<DataTableFacetOption>>(StringComparer.Ordinal);
        if (cache.TryGetValue(column.Id, out var cached))
        {
            return cached;
        }

        var options = FacetCounts(column).Keys
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(value => value, StringComparer.Ordinal)
            .Select(value => new DataTableFacetOption { Value = value, Label = value })
            .ToList();

        cache[column.Id] = options;
        return options;
    }

    /// <summary>
    /// The distinct-value counts of a facet (<c>getFacetedUniqueValues</c>), computed over the
    /// globally filtered rows with every column filter applied except this column's own — the
    /// faceted row model's contract.
    /// </summary>
    /// <remarks>
    /// Memoized per view: the popover asks for every option's count while it renders, so the
    /// unmemoized version re-scanned the whole row set once per option (and again through
    /// <see cref="FacetOptions"/>) on every render.
    /// </remarks>
    private IReadOnlyDictionary<string, int> FacetCounts(DataTableColumn<TItem> column)
    {
        if (column.FacetKey is null)
        {
            return EmptyFacetCounts;
        }

        var cache = _facetCounts ??= new Dictionary<string, IReadOnlyDictionary<string, int>>(StringComparer.Ordinal);
        if (cache.TryGetValue(column.Id, out var cached))
        {
            return cached;
        }

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in FacetRows(column))
        {
            var value = column.FacetKey(item);
            if (value is null)
            {
                continue;
            }

            counts[value] = counts.TryGetValue(value, out var count) ? count + 1 : 1;
        }

        cache[column.Id] = counts;
        return counts;
    }

    private int FacetCount(DataTableColumn<TItem> column, string value) =>
        FacetCounts(column).TryGetValue(value, out var count) ? count : 0;

    private IEnumerable<TItem> FacetRows(DataTableColumn<TItem> column)
    {
        if (ManualFiltering || IsServerMode)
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

            if (_advancedFilters.TryGetValue(column.Id, out var group))
            {
                if (!MatchesFilterGroup(item, group))
                {
                    return false;
                }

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

    /// <summary>
    /// Evaluates an advanced group in memory. The same operator semantics as
    /// <see cref="DataTableQuery"/>: text comparisons are case-insensitive, a <c>null</c> value is
    /// treated as an empty string for the value operators, and the comparison operators parse the
    /// term as a number/date before falling back to ordinal text.
    /// </summary>
    private bool MatchesFilterGroup(TItem item, DataTableFilterGroup group)
    {
        var any = false;
        foreach (var condition in group.Conditions)
        {
            if (!condition.IsActive)
            {
                continue;
            }

            var column = FindColumn(condition.ColumnId ?? group.ColumnId ?? string.Empty);
            if (column is null)
            {
                continue;
            }

            any = true;
            var op = condition.Operator ?? DefaultFilterOperator(column);
            var values = ConditionValues(condition, op);
            var matches = MatchesFilterOperator(FilterValue(item, column), op, values);
            if (group.Operator == DataTableFilterLogicalOperator.Or && matches)
            {
                return true;
            }

            if (group.Operator == DataTableFilterLogicalOperator.And && !matches)
            {
                return false;
            }
        }

        return !any || group.Operator == DataTableFilterLogicalOperator.And;
    }

    private static DataTableFilterOperator DefaultFilterOperator(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind == DataTableColumnFilterKind.Faceted
            ? DataTableFilterOperator.In
            : DataTableFilterOperator.Contains;

    private static IReadOnlyList<string> ConditionValues(
        DataTableFilterCondition condition,
        DataTableFilterOperator op)
    {
        if (op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
        {
            return condition.Values ??
                (condition.Value is null ? Array.Empty<string>() : new[] { condition.Value });
        }

        return condition.Value is null ? Array.Empty<string>() : new[] { condition.Value };
    }

    /// <summary>The text an operator compares: the first configured accessor, not the first non-null value.</summary>
    private static string? FilterValue(TItem item, DataTableColumn<TItem> column)
    {
        if (column.FilterText is not null)
        {
            return column.FilterText(item);
        }

        if (column.FacetKey is not null)
        {
            return column.FacetKey(item);
        }

        if (column.SearchText is not null)
        {
            return column.SearchText(item);
        }

        return column.ExportValue?.Invoke(item)?.ToString();
    }

    /// <summary>The in-memory counterpart of the operator predicates <see cref="DataTableQuery"/> builds.</summary>
    private static bool MatchesFilterOperator(
        string? value,
        DataTableFilterOperator op,
        IReadOnlyList<string> values)
    {
        if (op == DataTableFilterOperator.IsNull)
        {
            return value is null;
        }

        if (op == DataTableFilterOperator.IsNotNull)
        {
            return value is not null;
        }

        var text = value ?? string.Empty;
        var term = values.Count > 0 ? values[0] : string.Empty;
        switch (op)
        {
            case DataTableFilterOperator.Equals:
                return string.Equals(text, term, StringComparison.OrdinalIgnoreCase);

            case DataTableFilterOperator.NotEquals:
                return !string.Equals(text, term, StringComparison.OrdinalIgnoreCase);

            case DataTableFilterOperator.Contains:
                return text.Contains(term, StringComparison.OrdinalIgnoreCase);

            case DataTableFilterOperator.NotContains:
                return !text.Contains(term, StringComparison.OrdinalIgnoreCase);

            case DataTableFilterOperator.StartsWith:
                return text.StartsWith(term, StringComparison.OrdinalIgnoreCase);

            case DataTableFilterOperator.EndsWith:
                return text.EndsWith(term, StringComparison.OrdinalIgnoreCase);

            case DataTableFilterOperator.In:
                return values.Any(candidate => string.Equals(text, candidate, StringComparison.OrdinalIgnoreCase));

            case DataTableFilterOperator.NotIn:
                return !values.Any(candidate => string.Equals(text, candidate, StringComparison.OrdinalIgnoreCase));

            case DataTableFilterOperator.GreaterThan:
            case DataTableFilterOperator.GreaterThanOrEquals:
            case DataTableFilterOperator.LessThan:
            case DataTableFilterOperator.LessThanOrEquals:
                return CompareFilterValues(text, term, op);

            default:
                return true;
        }
    }

    private static bool CompareFilterValues(string value, string term, DataTableFilterOperator op)
    {
        var comparison = CompareValues(value, term);
        return op switch
        {
            DataTableFilterOperator.GreaterThan => comparison > 0,
            DataTableFilterOperator.GreaterThanOrEquals => comparison >= 0,
            DataTableFilterOperator.LessThan => comparison < 0,
            DataTableFilterOperator.LessThanOrEquals => comparison <= 0,
            _ => true,
        };
    }

    private static int CompareValues(string value, string term)
    {
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var leftNumber) &&
            decimal.TryParse(term, NumberStyles.Any, CultureInfo.InvariantCulture, out var rightNumber))
        {
            return leftNumber.CompareTo(rightNumber);
        }

        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var leftDate) &&
            DateTime.TryParse(term, CultureInfo.InvariantCulture, DateTimeStyles.None, out var rightDate))
        {
            return leftDate.CompareTo(rightDate);
        }

        return string.Compare(value, term, StringComparison.OrdinalIgnoreCase);
    }

    private async Task ResetColumnFiltersAsync()
    {
        if (_columnFilterText.Count == 0 && _facetFilters.Count == 0 && _advancedFilters.Count == 0)
        {
            return;
        }

        _columnFilterText.Clear();
        _facetFilters.Clear();
        _advancedFilters.Clear();
        Invalidate();
        await ResetPageAsync();
        await ColumnFiltersChanged.InvokeAsync(Array.Empty<DataTableColumnFilter>());
        await RequestLoadDataAsync();
        await RaiseStateChangedAsync();
    }

    /// <summary>
    /// Applies the complete filter list the toolbar's <see cref="DataTableFilterBar{TItem}"/> reports.
    /// The bar is controlled, so this is the single place that turns its list back into the table's
    /// text/facet/advanced state and raises <see cref="ColumnFiltersChanged"/>.
    /// </summary>
    private async Task OnFilterBarChangedAsync(IReadOnlyList<DataTableColumnFilter> filters)
    {
        var before = FiltersKey(SnapshotColumnFilters());
        SetColumnFilters(filters);
        if (string.Equals(before, FiltersKey(SnapshotColumnFilters()), StringComparison.Ordinal))
        {
            return;
        }

        Invalidate();
        await ResetPageAsync();
        await ColumnFiltersChanged.InvokeAsync(SnapshotColumnFilters());
        await RequestLoadDataAsync();
        await RaiseStateChangedAsync();
    }

    /// <summary>
    /// Turns a filter list into the internal text/facet/advanced stores. Kept separate from
    /// <see cref="OnFilterBarChangedAsync"/> so <see cref="ApplyState"/> can restore a saved state
    /// without raising the filter callbacks.
    /// </summary>
    private void SetColumnFilters(IReadOnlyList<DataTableColumnFilter> filters)
    {
        _columnFilterText.Clear();
        _facetFilters.Clear();
        _advancedFilters.Clear();
        _filterSnapshot = null;

        foreach (var filter in filters)
        {
            var column = FindColumn(filter.ColumnId);
            if (column is null)
            {
                continue;
            }

            if (filter.Conditions.Count > 0)
            {
                _advancedFilters[column.Id] = filter.Group ?? new DataTableFilterGroup
                {
                    ColumnId = column.Id,
                    Conditions = filter.Conditions,
                    Operator = filter.LogicalOperator,
                };
                continue;
            }

            if (filter.Operator is not null || column.EffectiveFilterKind == DataTableColumnFilterKind.None)
            {
                var op = filter.Operator ?? DataTableFilterOperator.Equals;
                var condition = op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
                    ? new DataTableFilterCondition { ColumnId = column.Id, Operator = op, Values = filter.Values }
                    : new DataTableFilterCondition
                    {
                        ColumnId = column.Id,
                        Operator = op,
                        Value = filter.Values.Count > 0 ? filter.Values[0] : null,
                    };

                if (condition.IsActive)
                {
                    _advancedFilters[column.Id] = new DataTableFilterGroup
                    {
                        ColumnId = column.Id,
                        Conditions = new[] { condition },
                    };
                }

                continue;
            }

            switch (column.EffectiveFilterKind)
            {
                case DataTableColumnFilterKind.Text:
                    _columnFilterText[column.Id] = filter.Values.Count > 0 ? filter.Values[0] : string.Empty;
                    break;
                case DataTableColumnFilterKind.Faceted:
                    if (filter.Values.Count > 0)
                    {
                        _facetFilters[column.Id] = new HashSet<string>(filter.Values, StringComparer.Ordinal);
                    }

                    break;
            }
        }
    }

    private string FiltersKey(IReadOnlyList<DataTableColumnFilter> filters)
    {
        var builder = new StringBuilder();
        foreach (var filter in filters.OrderBy(filter => filter.ColumnId, StringComparer.Ordinal))
        {
            builder.Append(filter.ColumnId).Append(':')
                .Append(filter.Operator is { } op ? (int)op : -1).Append(':')
                .Append((int)filter.LogicalOperator).Append(':');
            foreach (var value in filter.Values)
            {
                builder.Append(value).Append('\u001e');
            }

            builder.Append('|');
            foreach (var condition in filter.Conditions)
            {
                builder.Append(condition.ColumnId).Append(':')
                    .Append(condition.Operator is { } conditionOp ? (int)conditionOp : -1).Append(':')
                    .Append(condition.Value).Append(':');
                foreach (var value in condition.Values ?? Array.Empty<string>())
                {
                    builder.Append(value).Append('\u001e');
                }

                builder.Append('\u001f');
            }

            builder.Append('\u001d');
        }

        return builder.ToString();
    }

    private IReadOnlyList<DataTableColumnFilter> SnapshotColumnFilters() =>
        _filterSnapshot ??= BuildColumnFilters();

    /// <summary>
    /// Whether at least one column filter changes the row set; the chips strip and the toolbar badge
    /// both read it, so a blank text term or a condition without a value never renders a control.
    /// </summary>
    private bool HasActiveColumnFilters =>
        DataTableFilterRules.ActiveFilterCount(SnapshotColumnFilters()) > 0;

    private IReadOnlyList<DataTableColumnFilter> BuildColumnFilters()
    {
        var filters = new List<DataTableColumnFilter>();
        foreach (var column in Columns)
        {
            if (_advancedFilters.TryGetValue(column.Id, out var group))
            {
                filters.Add(ToColumnFilter(column.Id, group));
                continue;
            }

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

    private static DataTableColumnFilter ToColumnFilter(string columnId, DataTableFilterGroup group)
    {
        var values = new List<string>();
        foreach (var condition in group.Conditions)
        {
            if (!condition.IsActive)
            {
                continue;
            }

            if (condition.Operator is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
            {
                values.AddRange(condition.Values ?? Array.Empty<string>());
            }
            else if (condition.Value is not null)
            {
                values.Add(condition.Value);
            }
        }

        return new DataTableColumnFilter(columnId, values)
        {
            Operator = group.Conditions.Count > 0 ? group.Conditions[0].Operator : null,
            Conditions = group.Conditions,
            LogicalOperator = group.Operator,
        };
    }
}
