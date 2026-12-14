using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The horizontal (column) virtualization half of <see cref="DataTable{TItem}"/>: a bounded,
/// consumer-driven window over the visible columns.
/// </summary>
/// <remarks>
/// <para>
/// The window is a pure render decision: <see cref="ColumnWindow"/> is the index of the first
/// non-pinned visible column to render and <see cref="VisibleColumnCount"/> bounds how many of them
/// render. <see cref="DataTableColumn{TItem}.Pinning"/> columns always render — start-pinned ones
/// first, end-pinned ones last — because a sticky cell that stops existing is worse than a wide
/// table. Everything that spans the row (the empty/loading rows, the group rows, the footer, the
/// expanded detail row and the custom <c>RowRender</c> body) spans the rendered
/// columns, so <c>colspan</c> stays exactly one table wide in both modes.
/// </para>
/// <para>
/// The bounded window is deliberately preferred over <c>content-visibility: auto</c> on the cells.
/// On a table cell that property applies size containment when the cell is skipped, which removes
/// the cell's intrinsic contribution from the table's auto layout: the browser collapses the column
/// to <c>contain-intrinsic-size</c> while scrolling and widens it again on the way back, sticky
/// pinned cells (whose offsets depend on the resolved widths) jump with it, and a <c>colspan</c>
/// group/footer cell spans cells whose widths are still being guessed. There is no way to prove
/// those three interactions safe, so the port windows the rendered columns in C# instead and lets a
/// consumer drive the window from its own scroll handler.
/// </para>
/// <para>
/// The table never owns a scroll position: it renders the requested window, clamps it to the
/// available columns and reports the clamped value through <see cref="ColumnWindowChanged"/>, so a
/// consumer can keep its scroll offset and its window in sync.
/// </para>
/// </remarks>
public partial class DataTable<TItem>
{
    private IReadOnlyList<DataTableColumn<TItem>>? _renderedColumns;
    private int _columnWindowStart;
    private bool _columnWindowed;
    private bool _columnWindowNotify;
    private bool _virtualizeColumnsSnapshot;
    private int _visibleColumnCountSnapshot;
    private int _columnWindowSnapshot;

    /// <summary>
    /// Renders a bounded window of the visible columns instead of all of them. Off by default, so a
    /// table that does not set it renders exactly as before.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="VisibleColumnCount"/> non-pinned columns render, starting at
    /// <see cref="ColumnWindow"/>; <see cref="DataTableColumn{TItem}.Pinning"/> columns always
    /// render. The window is the lower-risk alternative to CSS <c>content-visibility</c>: see the
    /// remarks on this partial class for why the CSS approach was rejected (it breaks the table's
    /// auto layout, the pinned offsets and the <c>colspan</c> spans).
    /// </para>
    /// <para>
    /// A window wider than the column set, a count below 1 or a column set that fits render every
    /// visible column, so the parameter is safe to combine with column visibility, column order,
    /// pinning, grouping, row virtualization, resize, export and the footer.
    /// </para>
    /// </remarks>
    [Parameter]
    public bool VirtualizeColumns { get; set; }

    /// <summary>
    /// How many non-pinned visible columns <see cref="VirtualizeColumns"/> renders at once. Defaults
    /// to <c>8</c>; a value below <c>1</c> renders every visible column.
    /// </summary>
    [Parameter]
    public int VisibleColumnCount { get; set; } = 8;

    /// <summary>
    /// The index of the first non-pinned visible column in the <see cref="VirtualizeColumns"/>
    /// window. The table clamps it to the available columns and reports the clamped value through
    /// <see cref="ColumnWindowChanged"/>; it never reads or writes a horizontal scroll position.
    /// </summary>
    [Parameter]
    public int ColumnWindow { get; set; }

    /// <summary>
    /// Raised with the effective window start when the table had to move or clamp
    /// <see cref="ColumnWindow"/> (for example after a column was hidden, ordered, pinned or a new
    /// column set arrived). A consumer that keeps its own scroll offset updates that offset here.
    /// </summary>
    [Parameter]
    public EventCallback<int> ColumnWindowChanged { get; set; }

    /// <summary>
    /// The visible columns the table actually renders: every one of them unless
    /// <see cref="VirtualizeColumns"/> is on and the non-pinned columns do not fit the window.
    /// </summary>
    private IReadOnlyList<DataTableColumn<TItem>> RenderedColumns => _renderedColumns ??= BuildRenderedColumns();

    /// <summary>Whether the current render is a bounded column window.</summary>
    private bool IsColumnWindowed => RenderedColumns.Count > 0 && _columnWindowed;

    /// <summary>The clamped index of the first non-pinned visible column in the window.</summary>
    private int ColumnWindowStart => IsColumnWindowed ? _columnWindowStart : 0;

    /// <summary>The <c>data-column-window-start</c> marker of the table root.</summary>
    private string? ColumnWindowStartMarker => IsColumnWindowed
        ? _columnWindowStart.ToString(CultureInfo.InvariantCulture)
        : null;

    /// <summary>The <c>data-column-window-size</c> marker of the table root.</summary>
    private string? ColumnWindowSizeMarker => IsColumnWindowed
        ? RenderedColumns.Count.ToString(CultureInfo.InvariantCulture)
        : null;

    /// <summary>
    /// Recomputes the window when a <see cref="VirtualizeColumns"/> parameter changed. Called from
    /// <c>OnParametersSet</c>; internal state changes go through <see cref="Invalidate"/> instead.
    /// </summary>
    private void TrackColumnWindow()
    {
        if (_virtualizeColumnsSnapshot == VirtualizeColumns &&
            _visibleColumnCountSnapshot == VisibleColumnCount &&
            _columnWindowSnapshot == ColumnWindow)
        {
            return;
        }

        _virtualizeColumnsSnapshot = VirtualizeColumns;
        _visibleColumnCountSnapshot = VisibleColumnCount;
        _columnWindowSnapshot = ColumnWindow;
        _renderedColumns = null;
    }

    /// <summary>
    /// Raises the clamped <see cref="ColumnWindowChanged"/> after a render that had to move the
    /// window. Runs from <c>OnAfterRenderAsync</c> so the callback never fires mid-render.
    /// </summary>
    private async Task PublishColumnWindowAsync()
    {
        if (!_columnWindowNotify)
        {
            return;
        }

        _columnWindowNotify = false;
        await ColumnWindowChanged.InvokeAsync(_columnWindowStart);
    }

    private IReadOnlyList<DataTableColumn<TItem>> BuildRenderedColumns()
    {
        var visible = VisibleColumns;
        var windowSize = VisibleColumnCount;
        if (!VirtualizeColumns || windowSize < 1 || visible.Count <= windowSize)
        {
            return WholeColumnSet(visible);
        }

        var pinnedStart = new List<DataTableColumn<TItem>>();
        var unpinned = new List<DataTableColumn<TItem>>();
        var pinnedEnd = new List<DataTableColumn<TItem>>();
        foreach (var column in visible)
        {
            switch (column.Pinning)
            {
                case DataTableColumnPinning.Start:
                    pinnedStart.Add(column);
                    break;
                case DataTableColumnPinning.End:
                    pinnedEnd.Add(column);
                    break;
                default:
                    unpinned.Add(column);
                    break;
            }
        }

        if (unpinned.Count <= windowSize)
        {
            return WholeColumnSet(visible);
        }

        var start = Math.Clamp(ColumnWindow, 0, unpinned.Count - windowSize);
        _columnWindowed = true;
        _columnWindowStart = start;
        if (start != ColumnWindow)
        {
            // The consumer asked for a window the table cannot render (a column was hidden, the
            // column set shrank, ...). Report the effective value once the render is done.
            _columnWindowNotify = true;
        }

        var rendered = new List<DataTableColumn<TItem>>(pinnedStart.Count + windowSize + pinnedEnd.Count);
        rendered.AddRange(pinnedStart);
        for (var index = start; index < start + windowSize; index++)
        {
            rendered.Add(unpinned[index]);
        }

        rendered.AddRange(pinnedEnd);
        return rendered;
    }

    private IReadOnlyList<DataTableColumn<TItem>> WholeColumnSet(IReadOnlyList<DataTableColumn<TItem>> visible)
    {
        _columnWindowed = false;
        _columnWindowStart = 0;
        return visible;
    }
}
