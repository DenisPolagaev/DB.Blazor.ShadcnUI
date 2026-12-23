using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The filter rules every filter surface shares: whether a column renders a control and whether a
/// reported <see cref="DataTableColumnFilter"/> actually filters anything.
/// </summary>
/// <remarks>
/// <see cref="DataTableFilterBar{TItem}"/>, <see cref="DataTableFilterMenu{TItem}"/> and
/// <see cref="DataTableFilterColumnEditor{TItem}"/> all read these rules, so the bar and the menu
/// cannot drift apart on which columns they offer or on what the badge counts.
/// </remarks>
internal static class DataTableFilterRules
{
    /// <summary>
    /// Whether a filter changes the row set: an active condition, a null check, or a non-blank
    /// value. A text filter left behind after the field was cleared carries an empty value and is
    /// therefore not counted.
    /// </summary>
    /// <param name="filter">The reported filter.</param>
    /// <returns><see langword="true"/> when the filter is active.</returns>
    public static bool IsActive(DataTableColumnFilter filter)
    {
        if (filter.Conditions.Count > 0)
        {
            foreach (var condition in filter.Conditions)
            {
                if (condition.IsActive)
                {
                    return true;
                }
            }

            return false;
        }

        if (filter.Operator is DataTableFilterOperator.IsNull or DataTableFilterOperator.IsNotNull)
        {
            return true;
        }

        foreach (var value in filter.Values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The number of distinct columns with an active filter (the trigger badge value).</summary>
    /// <param name="filters">The current filter state.</param>
    /// <returns>The count of active columns.</returns>
    public static int ActiveFilterCount(IReadOnlyList<DataTableColumnFilter> filters)
    {
        var columns = new HashSet<string>(StringComparer.Ordinal);
        foreach (var filter in filters)
        {
            if (IsActive(filter))
            {
                columns.Add(filter.ColumnId);
            }
        }

        return columns.Count;
    }
}

/// <summary>
/// The column rules of one <see cref="DataTableFilterMode"/>: which filterable columns a surface
/// offers and whether a column renders a text input, a facet list or the operator editor.
/// </summary>
/// <typeparam name="TItem">The row type of the table.</typeparam>
internal static class DataTableFilterRules<TItem>
{
    /// <summary>Whether a column takes part in the filter surface of <paramref name="mode"/>.</summary>
    /// <param name="column">The column to test.</param>
    /// <param name="mode">The filter mode.</param>
    /// <returns><see langword="true"/> when the column renders a control.</returns>
    public static bool IsFilterable(DataTableColumn<TItem> column, DataTableFilterMode mode) =>
        mode == DataTableFilterMode.Advanced
            ? HasAdvancedFilterControl(column)
            : HasTextFilter(column) || HasFacetedFilter(column) || HasNumberRangeFilter(column) ||
              HasDateRangeFilter(column);

    /// <summary>Whether the column renders the compact numeric range control.</summary>
    public static bool HasNumberRangeFilter(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind == DataTableColumnFilterKind.NumberRange;

    /// <summary>Whether the column renders the compact date range control.</summary>
    public static bool HasDateRangeFilter(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind == DataTableColumnFilterKind.DateRange;

    /// <summary>Whether the column renders the compact text input.</summary>
    /// <param name="column">The column to test.</param>
    /// <returns><see langword="true"/> for a text column with a filter or search accessor.</returns>
    public static bool HasTextFilter(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind == DataTableColumnFilterKind.Text &&
        (column.FilterText is not null || column.SearchText is not null);

    /// <summary>Whether the column renders the compact faceted multi-select.</summary>
    /// <param name="column">The column to test.</param>
    /// <returns><see langword="true"/> for a faceted column with a facet key.</returns>
    public static bool HasFacetedFilter(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind == DataTableColumnFilterKind.Faceted && column.FacetKey is not null;

    /// <summary>Whether the column renders an advanced operator popover.</summary>
    /// <param name="column">The column to test.</param>
    /// <returns><see langword="true"/> when the column has any advanced filter capability.</returns>
    public static bool HasAdvancedFilterControl(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind != DataTableColumnFilterKind.None ||
        column.FilterOperators is { Count: > 0 } ||
        column.FilterLookup is { Count: > 0 };

    /// <summary>The columns of <paramref name="columns"/> that <paramref name="mode"/> renders.</summary>
    /// <param name="columns">The candidate columns, in display order.</param>
    /// <param name="mode">The filter mode.</param>
    /// <returns>The filterable columns in the same order.</returns>
    public static IReadOnlyList<DataTableColumn<TItem>> Filterable(
        IReadOnlyList<DataTableColumn<TItem>> columns,
        DataTableFilterMode mode)
    {
        var filters = new List<DataTableColumn<TItem>>();
        foreach (var column in columns)
        {
            if (IsFilterable(column, mode))
            {
                filters.Add(column);
            }
        }

        return filters;
    }
}

/// <summary>
/// The controlled filter state of one column: reads the active filter out of the reported
/// <see cref="Selected"/> list and writes the next complete list back through
/// <c>SelectedChanged</c>.
/// </summary>
/// <remarks>
/// <para>
/// This is the single implementation of the operator, condition and facet behaviour. The bar, the
/// menu and the editor each create one instance per column per render and only render the markup;
/// none of them re-implements an operator default, a condition merge or a facet toggle.
/// </para>
/// <para>
/// The list is the source of truth (the surfaces are controlled), so every mutation reads from
/// <see cref="Selected"/> and reports a complete replacement, exactly like the TanStack
/// <c>onColumnFiltersChange</c> updater.
/// </para>
/// </remarks>
/// <typeparam name="TItem">The row type of the table.</typeparam>
internal sealed class DataTableFilterColumnState<TItem>
{
    private static readonly IReadOnlySet<string> EmptyValues = new HashSet<string>(StringComparer.Ordinal);

    private static readonly IReadOnlyList<DataTableFilterOperator> TextOperators = new[]
    {
        DataTableFilterOperator.Contains,
        DataTableFilterOperator.Equals,
        DataTableFilterOperator.NotEquals,
        DataTableFilterOperator.NotContains,
        DataTableFilterOperator.StartsWith,
        DataTableFilterOperator.EndsWith,
        DataTableFilterOperator.In,
        DataTableFilterOperator.NotIn,
        DataTableFilterOperator.IsNull,
        DataTableFilterOperator.IsNotNull,
    };

    private static readonly IReadOnlyList<DataTableFilterOperator> FacetedOperators = new[]
    {
        DataTableFilterOperator.In,
        DataTableFilterOperator.NotIn,
        DataTableFilterOperator.Equals,
        DataTableFilterOperator.NotEquals,
        DataTableFilterOperator.IsNull,
        DataTableFilterOperator.IsNotNull,
    };

    private static readonly IReadOnlyList<DataTableFilterOperator> ComparisonOperators = new[]
    {
        DataTableFilterOperator.GreaterThan,
        DataTableFilterOperator.GreaterThanOrEquals,
        DataTableFilterOperator.LessThan,
        DataTableFilterOperator.LessThanOrEquals,
    };

    private readonly EventCallback<IReadOnlyList<DataTableColumnFilter>> _changed;

    /// <summary>Creates the state of one column.</summary>
    /// <param name="column">The column whose filter is edited.</param>
    /// <param name="selected">The current filter list (the controlled value).</param>
    /// <param name="mode">The surface's filter mode.</param>
    /// <param name="conditionMode">How many advanced conditions the editor offers.</param>
    /// <param name="changed">The callback that receives the next complete filter list.</param>
    public DataTableFilterColumnState(
        DataTableColumn<TItem> column,
        IReadOnlyList<DataTableColumnFilter> selected,
        DataTableFilterMode mode,
        DataTableFilterMode conditionMode,
        EventCallback<IReadOnlyList<DataTableColumnFilter>> changed)
    {
        Column = column;
        Selected = selected;
        Mode = mode;
        ConditionMode = conditionMode;
        _changed = changed;
    }

    /// <summary>The column whose filter is edited.</summary>
    public DataTableColumn<TItem> Column { get; }

    /// <summary>The current filter list.</summary>
    public IReadOnlyList<DataTableColumnFilter> Selected { get; }

    /// <summary>The surface's filter mode.</summary>
    public DataTableFilterMode Mode { get; }

    /// <summary>How many advanced conditions the editor offers.</summary>
    public DataTableFilterMode ConditionMode { get; }

    /// <summary>Whether the editor renders the advanced operator/condition rows.</summary>
    public bool IsAdvanced => Mode == DataTableFilterMode.Advanced;

    /// <summary>Whether the column uses the compact text input.</summary>
    public bool HasTextFilter => DataTableFilterRules<TItem>.HasTextFilter(Column);

    /// <summary>Whether the column uses the compact facet list.</summary>
    public bool HasFacetedFilter => DataTableFilterRules<TItem>.HasFacetedFilter(Column);

    /// <summary>Whether the column uses the compact numeric range control.</summary>
    public bool HasNumberRangeFilter => DataTableFilterRules<TItem>.HasNumberRangeFilter(Column);

    /// <summary>Whether the column uses the compact date range control.</summary>
    public bool HasDateRangeFilter => DataTableFilterRules<TItem>.HasDateRangeFilter(Column);

    /// <summary>The current lower numeric bound as invariant text.</summary>
    public string NumberRangeMin => RangeCondition(DataTableFilterOperator.GreaterThanOrEquals)?.Value ?? string.Empty;

    /// <summary>The current upper numeric bound as invariant text.</summary>
    public string NumberRangeMax => RangeCondition(DataTableFilterOperator.LessThanOrEquals)?.Value ?? string.Empty;

    /// <summary>The short trigger summary of the numeric range ("10 – 50").</summary>
    public string NumberRangeSummary
    {
        get
        {
            var min = NumberRangeMin;
            var max = NumberRangeMax;
            if (min.Length == 0 && max.Length == 0)
            {
                return string.Empty;
            }

            return (min.Length == 0 ? "…" : min) + " – " + (max.Length == 0 ? "…" : max);
        }
    }

    /// <summary>The current date range, or <see langword="null"/> when no bound is set.</summary>
    public DateRange? DateRangeValue
    {
        get
        {
            var start = ParseRangeDate(RangeCondition(DataTableFilterOperator.GreaterThanOrEquals)?.Value);
            var end = ParseRangeDate(RangeCondition(DataTableFilterOperator.LessThanOrEquals)?.Value);
            return start is null && end is null ? null : new DateRange(start, end);
        }
    }

    /// <summary>The short trigger summary of the date range.</summary>
    public string DateRangeSummary
    {
        get
        {
            var range = DateRangeValue;
            if (range is null)
            {
                return string.Empty;
            }

            var start = range.Start?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "…";
            var end = range.End?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "…";
            return start + " – " + end;
        }
    }

    /// <summary>The slider values of a bounded number range (falls back to the column bounds).</summary>
    public IReadOnlyList<double> NumberRangeSliderValues
    {
        get
        {
            var min = Column.Min ?? 0d;
            var max = Column.Max ?? 100d;
            var currentMin = double.TryParse(NumberRangeMin, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedMin)
                ? parsedMin
                : min;
            var currentMax = double.TryParse(NumberRangeMax, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedMax)
                ? parsedMax
                : max;
            return new[] { currentMin, currentMax };
        }
    }

    /// <summary>Writes the two numeric bounds; blanks keep that side unbounded and both blank clear the filter.</summary>
    public async Task SetNumberRangeAsync(string? min, string? max)
    {
        var conditions = new List<DataTableFilterCondition>(2);
        if (!string.IsNullOrWhiteSpace(min))
        {
            conditions.Add(new DataTableFilterCondition(Column.Id, DataTableFilterOperator.GreaterThanOrEquals, min.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(max))
        {
            conditions.Add(new DataTableFilterCondition(Column.Id, DataTableFilterOperator.LessThanOrEquals, max.Trim()));
        }

        await ApplyRangeConditionsAsync(conditions);
    }

    /// <summary>Writes the two values of the two-thumb slider as numeric bounds.</summary>
    public Task SetNumberRangeValuesAsync(IReadOnlyList<double> values)
    {
        if (values.Count < 2)
        {
            return Task.CompletedTask;
        }

        var lower = Math.Min(values[0], values[1]);
        var upper = Math.Max(values[0], values[1]);
        return SetNumberRangeAsync(
            lower.ToString(CultureInfo.InvariantCulture),
            upper.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Writes a date range as ISO date bounds; a null/empty range clears the filter.</summary>
    public async Task SetDateRangeAsync(DateRange? range)
    {
        var conditions = new List<DataTableFilterCondition>(2);
        if (range?.Start is { } start)
        {
            conditions.Add(new DataTableFilterCondition(Column.Id, DataTableFilterOperator.GreaterThanOrEquals,
                start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }

        if (range?.End is { } end)
        {
            conditions.Add(new DataTableFilterCondition(Column.Id, DataTableFilterOperator.LessThanOrEquals,
                end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }

        await ApplyRangeConditionsAsync(conditions);
    }

    private DataTableFilterCondition? RangeCondition(DataTableFilterOperator op)
    {
        var filter = Filter;
        if (filter is null)
        {
            return null;
        }

        foreach (var condition in filter.Conditions)
        {
            if ((condition.Operator ?? DefaultOperator) == op && !string.IsNullOrWhiteSpace(condition.Value))
            {
                return condition;
            }
        }

        return null;
    }

    private static DateTime? ParseRangeDate(string? value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.Date
            : null;

    private async Task ApplyRangeConditionsAsync(IReadOnlyList<DataTableFilterCondition> conditions)
    {
        if (conditions.Count == 0)
        {
            await ClearAsync();
            return;
        }

        await ApplyConditionsAsync(conditions.ToList(), DataTableFilterLogicalOperator.And);
    }

    /// <summary>How many condition rows the advanced editor shows.</summary>
    public int ConditionCount => ConditionMode == DataTableFilterMode.Advanced ? 2 : 1;

    /// <summary>The column's active filter, or <see langword="null"/>.</summary>
    public DataTableColumnFilter? Filter
    {
        get
        {
            foreach (var filter in Selected)
            {
                if (string.Equals(filter.ColumnId, Column.Id, StringComparison.Ordinal))
                {
                    return filter;
                }
            }

            return null;
        }
    }

    /// <summary>The text of the compact text input (the first value of the column filter).</summary>
    public string TextValue => Filter is { Values.Count: > 0 } filter ? filter.Values[0] : string.Empty;

    /// <summary>The placeholder of the compact text input.</summary>
    public string Placeholder => Column.FilterPlaceholder ?? "Filter " + Column.Header + "…";

    /// <summary>The selected facet values of the column.</summary>
    public IReadOnlySet<string> SelectedFacetValues
    {
        get
        {
            var filter = Filter;
            return filter is null || filter.Values.Count == 0
                ? EmptyValues
                : new HashSet<string>(filter.Values, StringComparer.Ordinal);
        }
    }

    /// <summary>The badge number of the column in a filter list (conditions or facet values).</summary>
    public int BadgeCount => IsAdvanced ? ActiveConditionCount : SelectedFacetValues.Count;

    /// <summary>The active condition rows of the advanced editor.</summary>
    public IReadOnlyList<DataTableFilterCondition> Conditions
    {
        get
        {
            var filter = Filter;
            var conditions = new List<DataTableFilterCondition>(ConditionCount);
            if (filter is not null && filter.Conditions.Count > 0)
            {
                conditions.AddRange(filter.Conditions);
            }
            else if (filter is not null && filter.Values.Count > 0)
            {
                var op = filter.Operator ?? DefaultOperator;
                conditions.Add(op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
                    ? new DataTableFilterCondition { ColumnId = Column.Id, Operator = op, Values = filter.Values }
                    : new DataTableFilterCondition
                    {
                        ColumnId = Column.Id,
                        Operator = op,
                        Value = filter.Values[0],
                    });
            }

            while (conditions.Count < ConditionCount)
            {
                conditions.Add(new DataTableFilterCondition
                {
                    ColumnId = Column.Id,
                    Operator = DefaultOperator,
                });
            }

            return conditions;
        }
    }

    /// <summary>How many condition rows are active.</summary>
    public int ActiveConditionCount
    {
        get
        {
            var count = 0;
            foreach (var condition in Conditions)
            {
                if (condition.IsActive)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>The logical operator that joins the advanced conditions.</summary>
    public DataTableFilterLogicalOperator Logical => Filter?.LogicalOperator ?? DataTableFilterLogicalOperator.And;

    /// <summary>The <c>value</c> of the logical-operator select.</summary>
    public string LogicalValue => Logical == DataTableFilterLogicalOperator.Or ? "Or" : "And";

    /// <summary>The default operator of the column: <c>In</c> for a facet, <c>Contains</c> otherwise.</summary>
    public DataTableFilterOperator DefaultOperator
    {
        get
        {
            var fallback = Column.EffectiveFilterKind switch
            {
                DataTableColumnFilterKind.Faceted => DataTableFilterOperator.In,
                DataTableColumnFilterKind.NumberRange or DataTableColumnFilterKind.DateRange =>
                    DataTableFilterOperator.GreaterThanOrEquals,
                _ => DataTableFilterOperator.Contains,
            };
            if (Column.FilterOperators is { Count: > 0 } allowed && !allowed.Contains(fallback))
            {
                return allowed[0];
            }

            return fallback;
        }
    }

    /// <summary>The operators the column offers (its own list, or the mode defaults plus comparisons).</summary>
    public IReadOnlyList<DataTableFilterOperator> Operators
    {
        get
        {
            if (Column.FilterOperators is { Count: > 0 })
            {
                return Column.FilterOperators;
            }

            if (Column.EffectiveFilterKind is DataTableColumnFilterKind.NumberRange or DataTableColumnFilterKind.DateRange)
            {
                var range = new List<DataTableFilterOperator>(ComparisonOperators)
                {
                    DataTableFilterOperator.IsNull,
                    DataTableFilterOperator.IsNotNull,
                };
                return range;
            }

            var defaults = new List<DataTableFilterOperator>(
                Column.EffectiveFilterKind == DataTableColumnFilterKind.Faceted ? FacetedOperators : TextOperators);
            if (Column.SortExpression is not null)
            {
                defaults.AddRange(ComparisonOperators);
            }

            return defaults;
        }
    }

    /// <summary>Whether the operator ignores its value.</summary>
    /// <param name="op">The operator.</param>
    /// <returns><see langword="true"/> for the two null checks.</returns>
    public bool IsNullCheck(DataTableFilterOperator op) => IsNullOperator(op);

    /// <summary>The visible label of an operator (the port's untranslated operator vocabulary).</summary>
    /// <param name="op">The operator.</param>
    /// <returns>The label.</returns>
    public string OperatorLabelFor(DataTableFilterOperator op) => OperatorLabel(op);

    /// <summary>The text of a condition's value control.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="op">The condition's effective operator.</param>
    /// <returns>Comma-joined terms for <c>In</c>/<c>NotIn</c>, the single term otherwise.</returns>
    public string ConditionValueText(DataTableFilterCondition condition, DataTableFilterOperator op) =>
        ValueText(condition, op);

    /// <summary>Whether the operator ignores its value.</summary>
    /// <param name="op">The operator.</param>
    /// <returns><see langword="true"/> for the two null checks.</returns>
    public static bool IsNullOperator(DataTableFilterOperator op) =>
        op is DataTableFilterOperator.IsNull or DataTableFilterOperator.IsNotNull;

    /// <summary>The visible label of an operator (the port's untranslated operator vocabulary).</summary>
    /// <param name="op">The operator.</param>
    /// <returns>The label.</returns>
    public static string OperatorLabel(DataTableFilterOperator op) => op switch
    {
        DataTableFilterOperator.NotEquals => "Not equals",
        DataTableFilterOperator.NotContains => "Not contains",
        DataTableFilterOperator.StartsWith => "Starts with",
        DataTableFilterOperator.EndsWith => "Ends with",
        DataTableFilterOperator.NotIn => "Not in",
        DataTableFilterOperator.IsNull => "Is empty",
        DataTableFilterOperator.IsNotNull => "Is not empty",
        DataTableFilterOperator.GreaterThan => "Greater than",
        DataTableFilterOperator.GreaterThanOrEquals => "Greater or equal",
        DataTableFilterOperator.LessThan => "Less than",
        DataTableFilterOperator.LessThanOrEquals => "Less or equal",
        _ => op.ToString(),
    };

    /// <summary>The <c>value</c> of a condition's operator select.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns>The operator name.</returns>
    public string OperatorValue(DataTableFilterCondition condition) =>
        (condition.Operator ?? DefaultOperator).ToString();

    /// <summary>The text of a condition's value control.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="op">The condition's effective operator.</param>
    /// <returns>Comma-joined terms for <c>In</c>/<c>NotIn</c>, the single term otherwise.</returns>
    public static string ValueText(DataTableFilterCondition condition, DataTableFilterOperator op) =>
        op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
            ? string.Join(", ", condition.Values ?? Array.Empty<string>())
            : condition.Value ?? string.Empty;

    /// <summary>The facet options of the column: the supplied source, the declared list or the selected values.</summary>
    /// <param name="options">The table's data-derived source, when it has one.</param>
    /// <returns>The options to render.</returns>
    public IReadOnlyList<DataTableFacetOption> Options(Func<DataTableColumn<TItem>, IReadOnlyList<DataTableFacetOption>>? options)
    {
        if (options is not null)
        {
            return options(Column);
        }

        if (Column.Facets is not null)
        {
            return Column.Facets;
        }

        // Standalone without explicit facets: at least keep the selected values visible so the
        // trigger badges and the clear action stay usable.
        var selected = SelectedFacetValues;
        if (selected.Count == 0)
        {
            return Array.Empty<DataTableFacetOption>();
        }

        return selected
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(value => value, StringComparer.Ordinal)
            .Select(value => new DataTableFacetOption { Value = value, Label = value })
            .ToList();
    }

    /// <summary>The live count of one facet option (0 when the surface has no count source).</summary>
    /// <param name="count">The table's count source, when it has one.</param>
    /// <param name="value">The facet value.</param>
    /// <returns>The count.</returns>
    public int CountFor(Func<DataTableColumn<TItem>, string, int>? count, string value) =>
        count?.Invoke(Column, value) ?? 0;

    /// <summary>Writes the compact text term.</summary>
    /// <param name="value">The typed term; an empty term keeps the slot so the input stays controlled.</param>
    /// <returns>A task that completes after the change callback ran.</returns>
    public async Task SetTextAsync(string? value) =>
        await _changed.InvokeAsync(WithColumnValues(new[] { value ?? string.Empty }, keepEmpty: true));

    /// <summary>Toggles one facet value.</summary>
    /// <param name="value">The facet value.</param>
    /// <returns>A task that completes after the change callback ran.</returns>
    public async Task ToggleFacetAsync(string value)
    {
        var values = new List<string>(SelectedFacetValues);
        if (!values.Remove(value))
        {
            values.Add(value);
        }

        values.Sort(StringComparer.Ordinal);
        await _changed.InvokeAsync(WithColumnValues(values, keepEmpty: false));
    }

    /// <summary>Clears the column's facet values.</summary>
    /// <returns>A task that completes after the change callback ran.</returns>
    public async Task ClearFacetAsync() =>
        await _changed.InvokeAsync(WithColumnValues(Array.Empty<string>(), keepEmpty: false));

    /// <summary>Writes one advanced condition's operator.</summary>
    /// <param name="index">The condition row.</param>
    /// <param name="value">The operator name.</param>
    /// <returns>A task that completes after the change callback ran.</returns>
    public async Task SetConditionOperatorAsync(int index, string? value)
    {
        if (!Enum.TryParse<DataTableFilterOperator>(value, out var op))
        {
            return;
        }

        var conditions = Conditions.ToList();
        var current = conditions[index];
        var next = current with { Operator = op };
        if (op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
        {
            next = next with
            {
                Values = current.Values is { Count: > 0 }
                    ? current.Values
                    : SplitValues(current.Value),
            };
        }
        else if (current.Values is { Count: > 0 } && string.IsNullOrEmpty(current.Value))
        {
            next = next with { Value = current.Values[0] };
        }

        conditions[index] = next;
        await ApplyConditionsAsync(conditions, Logical);
    }

    /// <summary>Writes one advanced condition's value.</summary>
    /// <param name="index">The condition row.</param>
    /// <param name="value">The typed term.</param>
    /// <returns>A task that completes after the change callback ran.</returns>
    public async Task SetConditionValueAsync(int index, string? value)
    {
        var conditions = Conditions.ToList();
        var current = conditions[index];
        var op = current.Operator ?? DefaultOperator;
        conditions[index] = op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
            ? current with { Values = SplitValues(value) }
            : current with { Value = value };
        await ApplyConditionsAsync(conditions, Logical);
    }

    /// <summary>Writes the logical operator that joins the advanced conditions.</summary>
    /// <param name="value">The select value (<c>And</c> or <c>Or</c>).</param>
    /// <returns>A task that completes after the change callback ran.</returns>
    public async Task SetLogicalOperatorAsync(string? value)
    {
        var logical = string.Equals(value, "Or", StringComparison.Ordinal)
            ? DataTableFilterLogicalOperator.Or
            : DataTableFilterLogicalOperator.And;
        await ApplyConditionsAsync(Conditions, logical);
    }

    /// <summary>Removes the column's filter entirely.</summary>
    /// <returns>A task that completes after the change callback ran.</returns>
    public async Task ClearAsync()
    {
        var next = new List<DataTableColumnFilter>(Selected.Count);
        foreach (var filter in Selected)
        {
            if (!string.Equals(filter.ColumnId, Column.Id, StringComparison.Ordinal))
            {
                next.Add(filter);
            }
        }

        await _changed.InvokeAsync(next);
    }

    private static IReadOnlyList<string> SplitValues(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? Array.Empty<string>()
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private IReadOnlyList<DataTableColumnFilter> WithColumnValues(
        IReadOnlyList<string> values,
        bool keepEmpty)
    {
        var next = new List<DataTableColumnFilter>(Selected.Count + 1);
        var replaced = false;
        foreach (var filter in Selected)
        {
            if (!string.Equals(filter.ColumnId, Column.Id, StringComparison.Ordinal))
            {
                next.Add(filter);
                continue;
            }

            if (replaced)
            {
                continue;
            }

            replaced = true;
            if (values.Count > 0 || keepEmpty)
            {
                next.Add(new DataTableColumnFilter(Column.Id, values));
            }
        }

        if (!replaced && (values.Count > 0 || keepEmpty))
        {
            next.Add(new DataTableColumnFilter(Column.Id, values));
        }

        return next;
    }

    private async Task ApplyConditionsAsync(
        IReadOnlyList<DataTableFilterCondition> conditions,
        DataTableFilterLogicalOperator logical)
    {
        var next = new List<DataTableColumnFilter>(Selected.Count + 1);
        foreach (var filter in Selected)
        {
            if (!string.Equals(filter.ColumnId, Column.Id, StringComparison.Ordinal))
            {
                next.Add(filter);
            }
        }

        // Keep the filter while it has an operator or a term even with no value yet, so choosing
        // "Starts with" and then typing does not reset the operator back to the column default.
        var keep = false;
        foreach (var condition in conditions)
        {
            if (condition.IsActive ||
                condition.Operator is not null ||
                !string.IsNullOrEmpty(condition.Value) ||
                condition.Values is { Count: > 0 })
            {
                keep = true;
                break;
            }
        }

        if (keep)
        {
            var values = new List<string>();
            DataTableFilterOperator? firstOperator = null;
            foreach (var condition in conditions)
            {
                if (!condition.IsActive)
                {
                    continue;
                }

                firstOperator ??= condition.Operator;
                var op = condition.Operator ?? DefaultOperator;
                if (op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
                {
                    values.AddRange(condition.Values ?? Array.Empty<string>());
                }
                else if (condition.Value is not null)
                {
                    values.Add(condition.Value);
                }
            }

            next.Add(new DataTableColumnFilter(Column.Id, values)
            {
                Operator = firstOperator ?? conditions[0].Operator,
                Conditions = conditions,
                LogicalOperator = logical,
            });
        }

        await _changed.InvokeAsync(next);
    }
}
