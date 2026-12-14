using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The filter editor of one column, shared by <see cref="DataTableFilterBar{TItem}"/> and
/// <see cref="DataTableFilterMenu{TItem}"/>: the advanced operator/condition rows in
/// <see cref="DataTableFilterMode.Advanced"/>, otherwise the compact text input or the faceted
/// multi-select of the column.
/// </summary>
/// <remarks>
/// <para>
/// The component is controlled exactly like the bar: <see cref="Selected"/> is the source of truth
/// and every toggle reports the next complete list through <see cref="SelectedChanged"/>. The
/// operator defaults, the two-condition group merge and the facet toggles live in one place
/// (<c>DataTableFilterColumnState&lt;TItem&gt;</c>), so the bar and the menu cannot drift apart.
/// </para>
/// <para>
/// It renders no root element: the caller supplies the surrounding popover, panel or row. That
/// keeps the bar's <c>PopoverContent</c> spacing and the menu's panel padding unchanged.
/// </para>
/// </remarks>
/// <typeparam name="TItem">The row type of the table.</typeparam>
public partial class DataTableFilterColumnEditor<TItem> : ComponentBase
{
    private DataTableFilterColumnState<TItem> _state = default!;

    /// <summary>The column whose filter is edited.</summary>
    [Parameter, EditorRequired]
    public DataTableColumn<TItem> Column { get; set; } = default!;

    /// <summary>The active column filters; the editor never keeps its own copy.</summary>
    [Parameter]
    public IReadOnlyList<DataTableColumnFilter> Selected { get; set; } = Array.Empty<DataTableColumnFilter>();

    /// <summary>Raised with the complete filter state after a term, operator, condition or facet change.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<DataTableColumnFilter>> SelectedChanged { get; set; }

    /// <summary>Facet option source; when omitted the column's <see cref="DataTableColumn{TItem}.Facets"/> is used.</summary>
    [Parameter]
    public Func<DataTableColumn<TItem>, IReadOnlyList<DataTableFacetOption>>? FacetOptions { get; set; }

    /// <summary>Facet count source; when omitted the options render without a count.</summary>
    [Parameter]
    public Func<DataTableColumn<TItem>, string, int>? FacetCount { get; set; }

    /// <summary>
    /// The shape of the editor: <see cref="DataTableFilterMode.Advanced"/> renders the operator and
    /// condition rows, <see cref="DataTableFilterMode.Simple"/> the compact text or facet control.
    /// </summary>
    [Parameter]
    public DataTableFilterMode Mode { get; set; }

    /// <summary>How many advanced condition rows the editor offers (one for <see cref="DataTableFilterMode.Simple"/>).</summary>
    [Parameter]
    public DataTableFilterMode ConditionMode { get; set; } = DataTableFilterMode.Advanced;

    private DataTableFilterColumnState<TItem> State => _state;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _state = new DataTableFilterColumnState<TItem>(Column, Selected, Mode, ConditionMode, SelectedChanged);
    }
}
