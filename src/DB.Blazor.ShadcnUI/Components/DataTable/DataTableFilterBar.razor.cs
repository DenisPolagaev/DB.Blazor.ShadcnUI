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
/// The editor of one column is <see cref="DataTableFilterColumnEditor{TItem}"/>, shared with
/// <see cref="DataTableFilterMenu{TItem}"/>: the operator defaults, the two-condition group and the
/// facet toggles live in one place, and this component owns the triggers, their badges and Reset.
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

    private bool HasFilters => DataTableFilterRules.ActiveFilterCount(Selected) > 0;

    private IReadOnlyList<DataTableColumn<TItem>> FilterColumns =>
        DataTableFilterRules<TItem>.Filterable(Columns, Mode);

    private async Task ResetAsync()
    {
        if (OnReset.HasDelegate)
        {
            await OnReset.InvokeAsync();
            return;
        }

        await SelectedChanged.InvokeAsync(Array.Empty<DataTableColumnFilter>());
    }
}
