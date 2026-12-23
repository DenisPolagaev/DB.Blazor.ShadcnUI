using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The active-filter chips of a <see cref="DataTable{TItem}"/>: one removable chip per active filter
/// (a simple text or faceted filter) or per active condition (an advanced filter), plus a "Clear all"
/// action. Clicking a chip removes exactly that filter or condition.
/// </summary>
/// <remarks>
/// <para>
/// The component is controlled and shares the bar's and the menu's contract: <see cref="Selected"/>
/// is the source of truth, a removal raises <see cref="SelectedChanged"/> with the complete next
/// list, and "Clear all" raises <see cref="OnReset"/> when it has a delegate (otherwise
/// <see cref="SelectedChanged"/> with an empty list). <see cref="DataTable{TItem}"/> wires both, so a
/// chip reports through the same <c>ColumnFiltersChanged</c> path as the toolbar.
/// </para>
/// <para>
/// A filter that does not change the row set renders no chip: a blank text term, an empty facet list
/// or an advanced group whose conditions all have no value are skipped through
/// <see cref="DataTableFilterRules.IsActive"/>, so a controlled editor that keeps an empty slot
/// (the second condition row, a cleared text input) never adds an empty chip.
/// </para>
/// <para>
/// The summary is short by design: the operator is prefixed only when it differs from the column
/// default (so "Starts with Al" but a plain "Al"), null checks render their label ("Is empty"), and a
/// faceted filter with more than two values renders the localized "SelectedCount" text instead of a
/// long list. The full text stays available as the chip's <c>title</c>.
/// </para>
/// </remarks>
/// <typeparam name="TItem">The row type of the table.</typeparam>
public partial class DataTableFilterChips<TItem> : ShadcnComponent
{
    /// <summary>
    /// The table's columns; used to resolve the header of a filtered column. A filter whose column is
    /// not in the list (a column that is no longer part of the table) still renders, using its id as
    /// the header, so a stale entry in a restored state stays removable.
    /// </summary>
    [Parameter]
    public IReadOnlyList<DataTableColumn<TItem>> Columns { get; set; } = Array.Empty<DataTableColumn<TItem>>();

    /// <summary>The current filter state; blank filters and blank conditions render no chip.</summary>
    [Parameter]
    public IReadOnlyList<DataTableColumnFilter> Selected { get; set; } = Array.Empty<DataTableColumnFilter>();

    /// <summary>Raised with the complete filter state after a chip removal.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<DataTableColumnFilter>> SelectedChanged { get; set; }

    /// <summary>Raised when "Clear all" is pressed. Without a delegate the chips report an empty list.</summary>
    [Parameter]
    public EventCallback OnReset { get; set; }

    private string? Classes => MergeClass("flex flex-wrap items-center gap-1.5 pb-3");

    /// <summary>The chips of the current state, in column order and then in condition order.</summary>
    private IReadOnlyList<FilterChip> Chips => BuildChips();

    /// <summary>
    /// Removes one chip: a simple filter loses the whole entry of its column, an advanced condition
    /// loses that condition only and keeps the group (with its logical operator and its remaining
    /// conditions). Removing the last active condition drops the column filter; the blank slots the
    /// editor pads with are pruned so the reported state stays clean.
    /// </summary>
    /// <param name="chip">The clicked chip.</param>
    /// <returns>A task that completes after the change callback ran.</returns>
    private async Task RemoveAsync(FilterChip chip)
    {
        var next = new List<DataTableColumnFilter>(Selected.Count);
        foreach (var filter in Selected)
        {
            if (!string.Equals(filter.ColumnId, chip.FilterColumnId, StringComparison.Ordinal))
            {
                next.Add(filter);
                continue;
            }

            if (chip.ConditionIndex is not { } index)
            {
                // A simple filter: the column's whole entry goes away.
                continue;
            }

            var conditions = new List<DataTableFilterCondition>(filter.Conditions.Count);
            for (var position = 0; position < filter.Conditions.Count; position++)
            {
                if (position == index || !filter.Conditions[position].IsActive)
                {
                    continue;
                }

                conditions.Add(filter.Conditions[position]);
            }

            if (conditions.Count > 0)
            {
                next.Add(Rebuild(filter, conditions));
            }
        }

        await SelectedChanged.InvokeAsync(next);
    }

    /// <summary>Clears every filter, through <see cref="OnReset"/> when the consumer supplied it.</summary>
    /// <returns>A task that completes after the reset callback ran.</returns>
    private async Task ClearAsync()
    {
        if (OnReset.HasDelegate)
        {
            await OnReset.InvokeAsync();
            return;
        }

        await SelectedChanged.InvokeAsync(Array.Empty<DataTableColumnFilter>());
    }

    private IReadOnlyList<FilterChip> BuildChips()
    {
        var columns = new Dictionary<string, DataTableColumn<TItem>>(StringComparer.Ordinal);
        foreach (var column in Columns)
        {
            columns[column.Id] = column;
        }

        var chips = new List<FilterChip>();
        foreach (var filter in Selected)
        {
            if (!DataTableFilterRules.IsActive(filter))
            {
                continue;
            }

            columns.TryGetValue(filter.ColumnId, out var column);
            var defaultOperator = DefaultOperator(column);
            var active = 0;
            for (var index = 0; index < filter.Conditions.Count; index++)
            {
                var condition = filter.Conditions[index];
                if (!condition.IsActive)
                {
                    continue;
                }

                active++;
                var conditionColumnId = condition.ColumnId ?? filter.ColumnId;
                chips.Add(new FilterChip(
                    filter.ColumnId,
                    HeaderFor(columns, conditionColumnId),
                    ConditionSummary(condition, defaultOperator),
                    index));
            }

            if (active == 0)
            {
                chips.Add(new FilterChip(
                    filter.ColumnId,
                    HeaderFor(columns, filter.ColumnId),
                    FilterSummary(filter, defaultOperator),
                    null));
            }
        }

        return chips;
    }

    private static string HeaderFor(
        IReadOnlyDictionary<string, DataTableColumn<TItem>> columns,
        string columnId) =>
        columns.TryGetValue(columnId, out var column) && !string.IsNullOrWhiteSpace(column.Header)
            ? column.Header
            : columnId;

    private static DataTableFilterOperator DefaultOperator(DataTableColumn<TItem>? column) =>
        column?.EffectiveFilterKind switch
        {
            DataTableColumnFilterKind.Faceted => DataTableFilterOperator.In,
            DataTableColumnFilterKind.NumberRange or DataTableColumnFilterKind.DateRange =>
                DataTableFilterOperator.GreaterThanOrEquals,
            _ => DataTableFilterOperator.Contains,
        };

    /// <summary>The short text of one advanced condition.</summary>
    private string ConditionSummary(DataTableFilterCondition condition, DataTableFilterOperator defaultOperator)
    {
        var op = condition.Operator ?? defaultOperator;
        if (DataTableFilterColumnState<TItem>.IsNullOperator(op))
        {
            return DataTableFilterColumnState<TItem>.OperatorLabel(op);
        }

        var text = DataTableFilterColumnState<TItem>.ValueText(condition, op);
        if (text.Length == 0 && condition.Values is { Count: > 0 } values)
        {
            text = string.Join(", ", values);
        }

        return op == defaultOperator
            ? text
            : DataTableFilterColumnState<TItem>.OperatorLabel(op) + " " + text;
    }

    /// <summary>The short text of a simple filter: its term, its facets, or its null check.</summary>
    private string FilterSummary(DataTableColumnFilter filter, DataTableFilterOperator defaultOperator)
    {
        var values = filter.Values;
        var text = values.Count > 2
            ? ShadcnLocalizer.Format("SelectedCount", values.Count)
            : string.Join(", ", values);
        if (filter.Operator is not { } op)
        {
            return text;
        }

        if (DataTableFilterColumnState<TItem>.IsNullOperator(op))
        {
            return DataTableFilterColumnState<TItem>.OperatorLabel(op);
        }

        return op == defaultOperator
            ? text
            : DataTableFilterColumnState<TItem>.OperatorLabel(op) + " " + text;
    }

    /// <summary>
    /// Rebuilds the column filter of a group that lost one condition: the values mirror the remaining
    /// active conditions, and the first remaining operator and the original logical operator are kept.
    /// </summary>
    private static DataTableColumnFilter Rebuild(
        DataTableColumnFilter filter,
        IReadOnlyList<DataTableFilterCondition> conditions)
    {
        var values = new List<string>();
        foreach (var condition in conditions)
        {
            if (condition.Operator is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
            {
                values.AddRange(condition.Values ?? Array.Empty<string>());
            }
            else if (condition.Value is not null)
            {
                values.Add(condition.Value);
            }
        }

        return new DataTableColumnFilter(filter.ColumnId, values)
        {
            Operator = conditions[0].Operator,
            Conditions = conditions,
            LogicalOperator = filter.LogicalOperator,
        };
    }

    /// <summary>One rendered chip: the filter it belongs to and the condition it removes.</summary>
    /// <param name="FilterColumnId">The filtered column id (the removal key).</param>
    /// <param name="Header">The column header, or the column id when the column is unknown.</param>
    /// <param name="Summary">The short value summary; empty for a null check without a term.</param>
    /// <param name="ConditionIndex">The condition slot of an advanced filter, or <c>null</c> for a simple filter.</param>
    private sealed record FilterChip(
        string FilterColumnId,
        string Header,
        string Summary,
        int? ConditionIndex)
    {
        /// <summary>The chip text with the full summary, used as the tooltip.</summary>
        public string FullText => Summary.Length == 0 ? Header : Header + " " + Summary;
    }
}
