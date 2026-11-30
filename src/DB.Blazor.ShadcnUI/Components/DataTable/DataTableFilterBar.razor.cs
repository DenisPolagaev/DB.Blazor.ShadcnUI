using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The toolbar filter controls of a <see cref="DataTable{TItem}"/>, extracted so a consumer can
/// place them outside the table (for example in a page header). It renders the same text inputs and
/// faceted popovers as the table toolbar and reports the complete filter state through
/// <see cref="SelectedChanged"/>.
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
/// </remarks>
public partial class DataTableFilterBar<TItem> : ShadcnComponent
{
    private static readonly IReadOnlySet<string> EmptyValues = new HashSet<string>(StringComparer.Ordinal);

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

    private string? Classes => MergeClass("flex flex-1 items-center gap-2");

    private bool HasFilters => Selected.Count > 0;

    private IReadOnlyList<DataTableColumn<TItem>> FilterColumns
    {
        get
        {
            var filters = new List<DataTableColumn<TItem>>();
            foreach (var column in Columns)
            {
                if (HasColumnTextFilter(column) || HasColumnFacetedFilter(column))
                {
                    filters.Add(column);
                }
            }

            return filters;
        }
    }

    private static bool HasColumnTextFilter(DataTableColumn<TItem> column) =>
        column.FilterKind == DataTableColumnFilterKind.Text &&
        (column.FilterText is not null || column.SearchText is not null);

    private static bool HasColumnFacetedFilter(DataTableColumn<TItem> column) =>
        column.FilterKind == DataTableColumnFilterKind.Faceted && column.FacetKey is not null;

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
}
