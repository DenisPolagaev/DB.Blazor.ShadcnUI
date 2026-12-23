using System.Text;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The server-side half of <see cref="DataTable{TItem}"/>: the <see cref="LoadData"/> callback and
/// the <see cref="TotalCount"/> that drives the footer page count.
/// </summary>
/// <remarks>
/// <para>
/// Setting <see cref="LoadData"/> switches the table into server mode. In that mode
/// <see cref="Items"/> is rendered exactly as supplied — the table does not filter, sort or slice
/// it — and every change of page, page size, sorting, global filter or column filters raises one
/// <see cref="LoadData"/> request carrying the complete state. The callback is raised once after
/// the first render, then only when that state actually changes, so an unrelated parent re-render
/// does not hit the server.
/// </para>
/// <para>
/// Exceptions thrown by a <see cref="LoadData"/> handler are not swallowed: they propagate through
/// the Blazor renderer like any other event-handler exception, so the host's error boundary / circuit
/// policy decides what happens. The table deliberately has no hidden error state that would leave a
/// broken page looking healthy.
/// </para>
/// </remarks>
public partial class DataTable<TItem>
{
    private string? _lastLoadState;

    private int? _loadedTotalCount;

    /// <summary>
    /// Raised for server-side data. When set, the table stops applying its in-memory filter, sort and
    /// paging pipeline, renders <see cref="Items"/> as the current page, and requests the next page
    /// through this callback. <see cref="ManualPagination"/>, <see cref="ManualSorting"/> and
    /// <see cref="ManualFiltering"/> are ignored in this mode.
    /// </summary>
    /// <remarks>
    /// The callback runs once after the first render and then after a page, page-size, sort, global
    /// filter or column filter change. It may be asynchronous. A handler reports the total matching
    /// row count by setting <see cref="DataTableLoadDataArgs.TotalCount"/> on the argument or by
    /// setting <see cref="TotalCount"/> on the next render.
    /// </remarks>
    [Parameter]
    public EventCallback<DataTableLoadDataArgs> LoadData { get; set; }

    /// <summary>
    /// The total number of rows matching the current server-side filter, used to derive the footer
    /// page count (<c>ceil(TotalCount / PageSize)</c>) in <see cref="LoadData"/> mode. When omitted,
    /// the current page is kept as the last page until a handler sets
    /// <see cref="DataTableLoadDataArgs.TotalCount"/>.
    /// </summary>
    [Parameter]
    public int? TotalCount { get; set; }

    /// <summary>Whether the table is driven by a server callback.</summary>
    private bool IsServerMode => LoadData.HasDelegate;

    /// <summary>The page count contract: the parameter wins over the value a handler reported.</summary>
    private int? EffectiveTotalCount => TotalCount ?? _loadedTotalCount;

    /// <summary>
    /// Called from the table's single <c>OnAfterRenderAsync</c> override. Rendering is allowed here,
    /// while <c>OnParametersSet</c> is not the place to invoke a callback that may call
    /// <c>StateHasChanged</c>.
    /// </summary>
    private async Task AfterRenderLoadDataAsync()
    {
        if (!IsServerMode)
        {
            _lastLoadState = null;
            _loadedTotalCount = null;
            return;
        }

        await RequestLoadDataAsync();
    }

    /// <summary>
    /// Raises <see cref="LoadData"/> when the page/sort/filter/column state differs from the last
    /// request. The state is recorded before the callback runs, so a handler that triggers a
    /// re-render (or an unrelated parent render while it is in flight) cannot start a second request.
    /// </summary>
    private async Task RequestLoadDataAsync()
    {
        if (!IsServerMode)
        {
            return;
        }

        var state = BuildLoadState();
        if (string.Equals(state, _lastLoadState, StringComparison.Ordinal))
        {
            return;
        }

        _lastLoadState = state;
        _nextCursor = null;
        _infiniteHasMoreOverride = null;
        var args = CreateLoadDataArgs();
        await LoadData.InvokeAsync(args);

        if (args.TotalCount is { } total)
        {
            _loadedTotalCount = total;
        }

        _nextCursor = args.NextCursor;
        _infiniteHasMoreOverride = args.HasMore;
        Invalidate();
        StateHasChanged();
    }

    private DataTableLoadDataArgs CreateLoadDataArgs(bool append = false, string? cursor = null) => new()
    {
        Skip = append ? Items.Count : Math.Max(0, (_page - 1) * _pageSize),
        Top = _pageSize,
        Sorts = SnapshotSorting(),
        Filters = SnapshotActiveColumnFilters(),
        GlobalFilter = _filter.Length == 0 ? null : _filter,
        TotalCount = EffectiveTotalCount,
        Append = append,
        Cursor = cursor,
    };

    /// <summary>
    /// A stable textual snapshot of everything a server needs: skip/top, the column set, sorting,
    /// column filters and the global filter. Lists keep their canonical order (columns in
    /// declaration order, facet values ordinal-sorted), so two renders with the same state produce
    /// the same key.
    /// </summary>
    private string BuildLoadState()
    {
        var builder = new StringBuilder();
        builder.Append(Math.Max(0, (_page - 1) * _pageSize))
            .Append('|')
            .Append(_pageSize)
            .Append('|')
            .Append(_filter)
            .Append('|');

        foreach (var column in Columns)
        {
            builder.Append(column.Id).Append('\u001f');
        }

        builder.Append('|');
        foreach (var descriptor in SnapshotSorting())
        {
            builder.Append(descriptor.ColumnId)
                .Append(':')
                .Append((int)descriptor.Direction)
                .Append('\u001f');
        }

        builder.Append('|')
            .Append(FiltersKey(SnapshotActiveColumnFilters()));

        return builder.ToString();
    }

    /// <summary>
    /// The column filters a server should apply: text terms that are not empty, faceted selections
    /// with at least one value, and advanced groups with at least one active condition. Unlike
    /// <see cref="SnapshotColumnFilters"/> this omits the empty text entries the toolbar keeps while
    /// a filter is cleared.
    /// </summary>
    private IReadOnlyList<DataTableColumnFilter> SnapshotActiveColumnFilters()
    {
        var filters = new List<DataTableColumnFilter>();
        foreach (var column in Columns)
        {
            if (_advancedFilters.TryGetValue(column.Id, out var group))
            {
                var filter = ToColumnFilter(column.Id, group);
                if (filter.Values.Count > 0 || filter.Conditions.Any(condition => condition.IsActive))
                {
                    filters.Add(filter);
                }

                continue;
            }

            if (_columnFilterText.TryGetValue(column.Id, out var text) && text.Length > 0)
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
