using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The toolbar filter controls of a <see cref="DataTable{TItem}"/>, extracted so a consumer can
/// place them outside the table (for example in a page header). It renders the same text inputs and
/// faceted popovers as the table toolbar — or, in <see cref="DataTableFilterMode.Advanced"/> mode,
/// one popover per column with an operator and up to two conditions — and reports the complete
/// filter state through <see cref="SelectedChanged"/>.
/// </summary>
/// <remarks>
/// <para>
/// The component is controlled: <see cref="Selected"/> is the source of truth and a toggle only
/// raises <see cref="SelectedChanged"/>. <see cref="DataTable{TItem}"/> uses it internally and
/// additionally supplies <see cref="FacetOptions"/> and <see cref="FacetCount"/> so the popover
/// keeps its live counts; standalone consumers get the options from
/// <see cref="DataTableColumn{TItem}.Facets"/> and no counts.
/// </para>
/// <para>
/// <see cref="OnReset"/> wins when it has a delegate; otherwise Reset raises
/// <see cref="SelectedChanged"/> with an empty list, so the component works without a table.
/// </para>
/// <para>
/// In advanced mode a filter is a <see cref="DataTableColumnFilter"/> whose
/// <see cref="DataTableColumnFilter.Conditions"/> hold the active condition slots and whose
/// <see cref="DataTableColumnFilter.LogicalOperator"/> joins them. Blank slots are kept so the
/// second row stays in place while the first one is edited; the table ignores them.
/// </para>
/// </remarks>
public partial class DataTableFilterBar<TItem> : ShadcnComponent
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

    /// <summary>The columns whose <see cref="DataTableColumn{TItem}.FilterKind"/> renders a control.</summary>
    [Parameter]
    public IReadOnlyList<DataTableColumn<TItem>> Columns { get; set; } = Array.Empty<DataTableColumn<TItem>>();

    /// <summary>The active column filters; text filters carry the term, faceted filters their values.</summary>
    [Parameter]
    public IReadOnlyList<DataTableColumnFilter> Selected { get; set; } = Array.Empty<DataTableColumnFilter>();

    /// <summary>Raised with the complete filter state after a text change, a facet toggle or a clear.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<DataTableColumnFilter>> SelectedChanged { get; set; }

    /// <summary>Raised when Reset is pressed. Without a delegate Reset clears <see cref="Selected"/>.</summary>
    [Parameter]
    public EventCallback OnReset { get; set; }

    /// <summary>
    /// Facet option source. <see cref="DataTable{TItem}"/> passes its data-derived options here;
    /// when omitted the explicit <see cref="DataTableColumn{TItem}.Facets"/> list is used.
    /// </summary>
    [Parameter]
    public Func<DataTableColumn<TItem>, IReadOnlyList<DataTableFacetOption>>? FacetOptions { get; set; }

    /// <summary>Facet count source (the table's data-derived counts); omitted counts render nothing.</summary>
    [Parameter]
    public Func<DataTableColumn<TItem>, string, int>? FacetCount { get; set; }

    /// <summary>
    /// How the controls render: the compact text/faceted controls (<see cref="DataTableFilterMode.Simple"/>)
    /// or one operator popover per column (<see cref="DataTableFilterMode.Advanced"/>).
    /// </summary>
    [Parameter]
    public DataTableFilterMode Mode { get; set; } = DataTableFilterMode.Simple;

    /// <summary>
    /// How many conditions an advanced popover offers: one for
    /// <see cref="DataTableFilterMode.Simple"/> or two (joined by <see cref="DataTableFilterLogicalOperator"/>)
    /// for <see cref="DataTableFilterMode.Advanced"/>. Ignored by simple mode.
    /// </summary>
    [Parameter]
    public DataTableFilterMode ConditionMode { get; set; } = DataTableFilterMode.Advanced;

    private string? Classes => MergeClass("flex flex-1 items-center gap-2 flex-wrap");

    private bool HasFilters => Selected.Count > 0;

    private IReadOnlyList<DataTableColumn<TItem>> FilterColumns
    {
        get
        {
            var filters = new List<DataTableColumn<TItem>>();
            foreach (var column in Columns)
            {
                if (Mode == DataTableFilterMode.Advanced
                        ? HasAdvancedFilterControl(column)
                        : HasColumnTextFilter(column) || HasColumnFacetedFilter(column))
                {
                    filters.Add(column);
                }
            }

            return filters;
        }
    }

    private static bool HasColumnTextFilter(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind == DataTableColumnFilterKind.Text &&
        (column.FilterText is not null || column.SearchText is not null);

    private static bool HasColumnFacetedFilter(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind == DataTableColumnFilterKind.Faceted && column.FacetKey is not null;

    private static bool HasAdvancedFilterControl(DataTableColumn<TItem> column) =>
        column.EffectiveFilterKind != DataTableColumnFilterKind.None ||
        column.FilterOperators is { Count: > 0 } ||
        column.FilterLookup is { Count: > 0 };

    private string ColumnFilterText(DataTableColumn<TItem> column)
    {
        foreach (var filter in Selected)
        {
            if (string.Equals(filter.ColumnId, column.Id, StringComparison.Ordinal))
            {
                return filter.Values.Count > 0 ? filter.Values[0] : string.Empty;
            }
        }

        return string.Empty;
    }

    private string ColumnFilterPlaceholder(DataTableColumn<TItem> column) =>
        column.FilterPlaceholder ?? "Filter " + column.Header + "…";

    private IReadOnlySet<string> SelectedFacetValues(DataTableColumn<TItem> column)
    {
        foreach (var filter in Selected)
        {
            if (string.Equals(filter.ColumnId, column.Id, StringComparison.Ordinal))
            {
                return filter.Values.Count == 0
                    ? EmptyValues
                    : new HashSet<string>(filter.Values, StringComparer.Ordinal);
            }
        }

        return EmptyValues;
    }

    private IReadOnlyList<DataTableFacetOption> OptionsFor(DataTableColumn<TItem> column)
    {
        if (FacetOptions is not null)
        {
            return FacetOptions(column);
        }

        if (column.Facets is not null)
        {
            return column.Facets;
        }

        // Standalone without explicit facets: at least keep the selected values visible so the
        // trigger badges and the clear action stay usable.
        var selected = SelectedFacetValues(column);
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

    private int CountFor(DataTableColumn<TItem> column, string value) =>
        FacetCount?.Invoke(column, value) ?? 0;

    private async Task SetTextAsync(DataTableColumn<TItem> column, string? value)
    {
        var next = WithColumnValues(column, new[] { value ?? string.Empty }, keepEmpty: true);
        await SelectedChanged.InvokeAsync(next);
    }

    private async Task ToggleFacetAsync(DataTableColumn<TItem> column, string value)
    {
        var values = new List<string>(SelectedFacetValues(column));
        if (!values.Remove(value))
        {
            values.Add(value);
        }

        values.Sort(StringComparer.Ordinal);
        await SelectedChanged.InvokeAsync(WithColumnValues(column, values, keepEmpty: false));
    }

    private async Task ClearFacetAsync(DataTableColumn<TItem> column) =>
        await SelectedChanged.InvokeAsync(WithColumnValues(column, Array.Empty<string>(), keepEmpty: false));

    private async Task ResetAsync()
    {
        if (OnReset.HasDelegate)
        {
            await OnReset.InvokeAsync();
            return;
        }

        await SelectedChanged.InvokeAsync(Array.Empty<DataTableColumnFilter>());
    }

    private IReadOnlyList<DataTableColumnFilter> WithColumnValues(
        DataTableColumn<TItem> column,
        IReadOnlyList<string> values,
        bool keepEmpty)
    {
        var next = new List<DataTableColumnFilter>(Selected.Count + 1);
        var replaced = false;
        foreach (var filter in Selected)
        {
            if (!string.Equals(filter.ColumnId, column.Id, StringComparison.Ordinal))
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
                next.Add(new DataTableColumnFilter(column.Id, values));
            }
        }

        if (!replaced && (values.Count > 0 || keepEmpty))
        {
            next.Add(new DataTableColumnFilter(column.Id, values));
        }

        return next;
    }

    private static DataTableFilterOperator DefaultOperatorFor(DataTableColumn<TItem> column)
    {
        var fallback = column.EffectiveFilterKind == DataTableColumnFilterKind.Faceted
            ? DataTableFilterOperator.In
            : DataTableFilterOperator.Contains;
        if (column.FilterOperators is { Count: > 0 } allowed && !allowed.Contains(fallback))
        {
            return allowed[0];
        }

        return fallback;
    }

    private static IReadOnlyList<DataTableFilterOperator> OperatorsFor(DataTableColumn<TItem> column)
    {
        if (column.FilterOperators is { Count: > 0 })
        {
            return column.FilterOperators;
        }

        var defaults = new List<DataTableFilterOperator>(
            column.EffectiveFilterKind == DataTableColumnFilterKind.Faceted ? FacetedOperators : TextOperators);
        if (column.SortExpression is not null)
        {
            defaults.AddRange(ComparisonOperators);
        }

        return defaults;
    }

    private static bool IsNullOperator(DataTableFilterOperator op) =>
        op is DataTableFilterOperator.IsNull or DataTableFilterOperator.IsNotNull;

    private static string OperatorLabel(DataTableFilterOperator op) => op switch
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

    private DataTableColumnFilter? FilterFor(DataTableColumn<TItem> column)
    {
        foreach (var filter in Selected)
        {
            if (string.Equals(filter.ColumnId, column.Id, StringComparison.Ordinal))
            {
                return filter;
            }
        }

        return null;
    }

    private int ConditionCount => ConditionMode == DataTableFilterMode.Advanced ? 2 : 1;

    private IReadOnlyList<DataTableFilterCondition> ConditionsFor(DataTableColumn<TItem> column)
    {
        var filter = FilterFor(column);
        var conditions = new List<DataTableFilterCondition>(ConditionCount);
        if (filter is not null && filter.Conditions.Count > 0)
        {
            conditions.AddRange(filter.Conditions);
        }
        else if (filter is not null && filter.Values.Count > 0)
        {
            var op = filter.Operator ?? DefaultOperatorFor(column);
            conditions.Add(op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
                ? new DataTableFilterCondition { ColumnId = column.Id, Operator = op, Values = filter.Values }
                : new DataTableFilterCondition
                {
                    ColumnId = column.Id,
                    Operator = op,
                    Value = filter.Values[0],
                });
        }

        while (conditions.Count < ConditionCount)
        {
            conditions.Add(new DataTableFilterCondition
            {
                ColumnId = column.Id,
                Operator = DefaultOperatorFor(column),
            });
        }

        return conditions;
    }

    private int ActiveConditionCount(DataTableColumn<TItem> column) =>
        ConditionsFor(column).Count(condition => condition.IsActive);

    private DataTableFilterLogicalOperator LogicalFor(DataTableColumn<TItem> column) =>
        FilterFor(column)?.LogicalOperator ?? DataTableFilterLogicalOperator.And;

    private static string LogicalValue(DataTableFilterLogicalOperator value) =>
        value == DataTableFilterLogicalOperator.Or ? "Or" : "And";

    private static string OperatorValue(DataTableFilterCondition condition, DataTableColumn<TItem> column) =>
        (condition.Operator ?? DefaultOperatorFor(column)).ToString();

    private static string ValueText(DataTableFilterCondition condition, DataTableFilterOperator op) =>
        op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
            ? string.Join(", ", condition.Values ?? Array.Empty<string>())
            : condition.Value ?? string.Empty;

    private static IReadOnlyList<string> SplitValues(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? Array.Empty<string>()
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private async Task SetConditionOperatorAsync(
        DataTableColumn<TItem> column,
        int index,
        string? value)
    {
        if (!Enum.TryParse<DataTableFilterOperator>(value, out var op))
        {
            return;
        }

        var conditions = ConditionsFor(column).ToList();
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
        await ApplyConditionsAsync(column, conditions, LogicalFor(column));
    }

    private async Task SetConditionValueAsync(
        DataTableColumn<TItem> column,
        int index,
        string? value)
    {
        var conditions = ConditionsFor(column).ToList();
        var current = conditions[index];
        var op = current.Operator ?? DefaultOperatorFor(column);
        conditions[index] = op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
            ? current with { Values = SplitValues(value) }
            : current with { Value = value };
        await ApplyConditionsAsync(column, conditions, LogicalFor(column));
    }

    private async Task SetLogicalOperatorAsync(DataTableColumn<TItem> column, string? value)
    {
        var logical = string.Equals(value, "Or", StringComparison.Ordinal)
            ? DataTableFilterLogicalOperator.Or
            : DataTableFilterLogicalOperator.And;
        await ApplyConditionsAsync(column, ConditionsFor(column), logical);
    }

    private async Task ClearAdvancedAsync(DataTableColumn<TItem> column) =>
        await SelectedChanged.InvokeAsync(
            Selected.Where(filter => !string.Equals(filter.ColumnId, column.Id, StringComparison.Ordinal)).ToList());

    private async Task ApplyConditionsAsync(
        DataTableColumn<TItem> column,
        IReadOnlyList<DataTableFilterCondition> conditions,
        DataTableFilterLogicalOperator logical)
    {
        var next = new List<DataTableColumnFilter>(Selected.Count + 1);
        foreach (var filter in Selected)
        {
            if (!string.Equals(filter.ColumnId, column.Id, StringComparison.Ordinal))
            {
                next.Add(filter);
            }
        }

        // Keep the filter while it has an operator or a term even with no value yet, so choosing
        // "Starts with" and then typing does not reset the operator back to the column default.
        var keep = conditions.Any(condition =>
            condition.IsActive ||
            condition.Operator is not null ||
            !string.IsNullOrEmpty(condition.Value) ||
            condition.Values is { Count: > 0 });
        if (keep)
        {
            var values = new List<string>();
            foreach (var condition in conditions.Where(condition => condition.IsActive))
            {
                var op = condition.Operator ?? DefaultOperatorFor(column);
                if (op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
                {
                    values.AddRange(condition.Values ?? Array.Empty<string>());
                }
                else if (condition.Value is not null)
                {
                    values.Add(condition.Value);
                }
            }

            next.Add(new DataTableColumnFilter(column.Id, values)
            {
                Operator = conditions.FirstOrDefault(condition => condition.IsActive)?.Operator ??
                    conditions[0].Operator,
                Conditions = conditions,
                LogicalOperator = logical,
            });
        }

        await SelectedChanged.InvokeAsync(next);
    }
}
