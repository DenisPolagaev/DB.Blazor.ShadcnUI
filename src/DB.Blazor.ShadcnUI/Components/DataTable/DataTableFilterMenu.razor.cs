using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A compact, Linear-style filter surface for a <see cref="DataTable{TItem}"/>: an outline "Filter"
/// button carrying the number of active filters, a popover that searches the filterable columns,
/// the chosen column's editor and a "Clear all" action.
/// </summary>
/// <remarks>
/// <para>
/// The component is controlled exactly like <see cref="DataTableFilterBar{TItem}"/>:
/// <see cref="Selected"/> is the source of truth and every change raises
/// <see cref="SelectedChanged"/> with the complete list. <see cref="DataTable{TItem}"/> feeds both
/// surfaces from the same table state, so enabling <see cref="DataTable{TItem}.ShowFilterMenu"/>
/// never duplicates a filter.
/// </para>
/// <para>
/// The editor is <see cref="DataTableFilterColumnEditor{TItem}"/>, the same component the bar uses,
/// so the operator defaults, the two-condition AND/OR group and the facet toggles behave identically
/// in both surfaces. <see cref="Mode"/> and <see cref="ConditionMode"/> pick the editor shape the
/// same way the bar's parameters do.
/// </para>
/// <para>
/// <see cref="OnReset"/> wins when it has a delegate; otherwise "Clear all" raises
/// <see cref="SelectedChanged"/> with an empty list, so the menu also works without a table.
/// </para>
/// </remarks>
/// <typeparam name="TItem">The row type of the table.</typeparam>
public partial class DataTableFilterMenu<TItem> : ShadcnComponent
{
    private string _search = string.Empty;
    private string? _selectedColumnId;

    /// <summary>The columns the menu may offer; only the filterable ones are listed.</summary>
    [Parameter]
    public IReadOnlyList<DataTableColumn<TItem>> Columns { get; set; } = Array.Empty<DataTableColumn<TItem>>();

    /// <summary>The active column filters; the menu never keeps its own copy.</summary>
    [Parameter]
    public IReadOnlyList<DataTableColumnFilter> Selected { get; set; } = Array.Empty<DataTableColumnFilter>();

    /// <summary>Raised with the complete filter state after an edit or "Clear all".</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<DataTableColumnFilter>> SelectedChanged { get; set; }

    /// <summary>Raised when "Clear all" is pressed. Without a delegate the menu reports an empty list.</summary>
    [Parameter]
    public EventCallback OnReset { get; set; }

    /// <summary>Facet option source; when omitted the column's <see cref="DataTableColumn{TItem}.Facets"/> is used.</summary>
    [Parameter]
    public Func<DataTableColumn<TItem>, IReadOnlyList<DataTableFacetOption>>? FacetOptions { get; set; }

    /// <summary>Facet count source; when omitted the facet options render without a count.</summary>
    [Parameter]
    public Func<DataTableColumn<TItem>, string, int>? FacetCount { get; set; }

    /// <summary>
    /// The editor shape: <see cref="DataTableFilterMode.Simple"/> (the default) edits the compact
    /// text/facet filter, <see cref="DataTableFilterMode.Advanced"/> the operator and condition rows.
    /// </summary>
    [Parameter]
    public DataTableFilterMode Mode { get; set; } = DataTableFilterMode.Simple;

    /// <summary>How many advanced condition rows the editor offers; ignored by the simple mode.</summary>
    [Parameter]
    public DataTableFilterMode ConditionMode { get; set; } = DataTableFilterMode.Advanced;

    /// <summary>The trigger label; defaults to the localized "Filter".</summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>The search placeholder; defaults to the localized "Search filters…".</summary>
    [Parameter]
    public string? SearchPlaceholder { get; set; }

    private string? Classes => MergeClass("inline-flex");

    private string EffectiveLabel => Label ?? ShadcnLocalizer.Get("Filter");

    private string EffectiveSearchPlaceholder => SearchPlaceholder ?? ShadcnLocalizer.Get("Search filters…");

    /// <summary>The filterable columns of <see cref="Mode"/>, in display order.</summary>
    private IReadOnlyList<DataTableColumn<TItem>> FilterColumns =>
        DataTableFilterRules<TItem>.Filterable(Columns, Mode);

    /// <summary>The distinct columns with an active filter (the trigger badge).</summary>
    private int ActiveFilterCount => DataTableFilterRules.ActiveFilterCount(Selected);

    /// <summary>The filterable columns whose header or id contains the search term.</summary>
    private IReadOnlyList<DataTableColumn<TItem>> MatchingColumns
    {
        get
        {
            var term = _search.Trim();
            if (term.Length == 0)
            {
                return FilterColumns;
            }

            var matches = new List<DataTableColumn<TItem>>();
            foreach (var column in FilterColumns)
            {
                if (column.Header.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    column.Id.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(column);
                }
            }

            return matches;
        }
    }

    /// <summary>The column whose editor is open, or <see langword="null"/> for the column list.</summary>
    private DataTableColumn<TItem>? SelectedColumn
    {
        get
        {
            if (_selectedColumnId is null)
            {
                return null;
            }

            foreach (var column in FilterColumns)
            {
                if (string.Equals(column.Id, _selectedColumnId, StringComparison.Ordinal))
                {
                    return column;
                }
            }

            return null;
        }
    }

    /// <summary>The badge of one column row: active conditions (advanced) or selected facet values.</summary>
    private int BadgeFor(DataTableColumn<TItem> column)
    {
        var state = new DataTableFilterColumnState<TItem>(
            column, Selected, Mode, ConditionMode, SelectedChanged);
        return state.BadgeCount;
    }

    private Task OnSearchChangedAsync(string? value)
    {
        _search = value ?? string.Empty;
        return Task.CompletedTask;
    }

    /// <summary>Opens the editor of <paramref name="column"/>.</summary>
    private void ShowEditor(DataTableColumn<TItem> column) => _selectedColumnId = column.Id;

    /// <summary>Returns from the editor to the searched column list.</summary>
    private void ShowColumnList() => _selectedColumnId = null;

    private async Task ClearAllAsync()
    {
        if (OnReset.HasDelegate)
        {
            await OnReset.InvokeAsync();
            return;
        }

        await SelectedChanged.InvokeAsync(Array.Empty<DataTableColumnFilter>());
    }
}
