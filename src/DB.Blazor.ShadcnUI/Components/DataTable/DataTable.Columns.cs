using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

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
/// consumer drive the window from its own scroll handler, the built-in
/// <see cref="ShowColumnWindowControls"/> buttons or the table's own gestures
/// (<c>Shift</c>+wheel and <c>Alt</c>+arrow move the window by one column).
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

    /// <summary>The largest start the current column set allows (an unpinned count minus the window).</summary>
    private int _columnWindowMaximum;

    /// <summary>
    /// The position the built-in controls navigated to; <see langword="null"/> means the
    /// <see cref="ColumnWindow"/> parameter owns the window.
    /// </summary>
    private int? _internalColumnWindow;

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
    /// While <see cref="ShowColumnWindowControls"/> navigates the window itself the table keeps the
    /// position internally until this parameter changes, so binding it stays optional.
    /// </summary>
    [Parameter]
    public int ColumnWindow { get; set; }

    /// <summary>
    /// Raised with the effective window start when the table had to move or clamp
    /// <see cref="ColumnWindow"/> (for example after a column was hidden, ordered, pinned or a new
    /// column set arrived), and when <see cref="ShowColumnWindowControls"/> navigates the window. A
    /// consumer that keeps its own scroll offset updates that offset here.
    /// </summary>
    [Parameter]
    public EventCallback<int> ColumnWindowChanged { get; set; }

    /// <summary>
    /// Renders a pair of previous/next controls that move the <see cref="VirtualizeColumns"/> window
    /// without a consumer scroll handler. Off by default, so a table that does not set it renders
    /// exactly as before.
    /// </summary>
    /// <remarks>
    /// The controls only render while a bounded window is active (a window that fits the column set
    /// is never paged) and they are disabled at the bounds. A click moves the window, raises
    /// <see cref="ColumnWindowChanged"/> with the new start and re-renders; a consumer that does not
    /// bind <see cref="ColumnWindow"/> still gets the built-in navigation because the table keeps the
    /// window internally until the parameter changes. The clamping contract is unchanged: a
    /// parameter outside the available range is still reported back through
    /// <see cref="ColumnWindowChanged"/>.
    /// </remarks>
    [Parameter]
    public bool ShowColumnWindowControls { get; set; }

    /// <summary>
    /// The visible columns the table actually renders: every one of them unless
    /// <see cref="VirtualizeColumns"/> is on and the non-pinned columns do not fit the window.
    /// </summary>
    private IReadOnlyList<DataTableColumn<TItem>> RenderedColumns => _renderedColumns ??= BuildRenderedColumns();

    /// <summary>Whether the current render is a bounded column window.</summary>
    private bool IsColumnWindowed => RenderedColumns.Count > 0 && _columnWindowed;

    /// <summary>The clamped index of the first non-pinned visible column in the window.</summary>
    private int ColumnWindowStart => IsColumnWindowed ? _columnWindowStart : 0;

    /// <summary>
    /// The window start the table should render: the built-in controls' own position while it is
    /// active, otherwise the <see cref="ColumnWindow"/> parameter.
    /// </summary>
    private int RequestedColumnWindow => _internalColumnWindow ?? ColumnWindow;

    /// <summary>Whether the built-in controls can move the window towards the first column.</summary>
    private bool CanMoveColumnWindowBack => IsColumnWindowed && ColumnWindowStart > 0;

    /// <summary>Whether the built-in controls can move the window towards the last column.</summary>
    private bool CanMoveColumnWindowForward =>
        IsColumnWindowed && ColumnWindowStart < _columnWindowMaximum;

    /// <summary>The localized accessible label of the previous-columns control.</summary>
    private string ColumnWindowBackLabel => ShadcnLocalizer.Get("Previous");

    /// <summary>The localized accessible label of the next-columns control.</summary>
    private string ColumnWindowForwardLabel => ShadcnLocalizer.Get("Next");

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
        var parameterChanged = _columnWindowSnapshot != ColumnWindow;
        if (_virtualizeColumnsSnapshot == VirtualizeColumns &&
            _visibleColumnCountSnapshot == VisibleColumnCount &&
            !parameterChanged)
        {
            return;
        }

        if (parameterChanged)
        {
            // The consumer handed over a new window, so it owns the position again.
            _internalColumnWindow = null;
        }

        _virtualizeColumnsSnapshot = VirtualizeColumns;
        _visibleColumnCountSnapshot = VisibleColumnCount;
        _columnWindowSnapshot = ColumnWindow;
        _renderedColumns = null;
    }

    /// <summary>
    /// Moves the bounded column window by <paramref name="delta"/> columns for the built-in
    /// controls, clamps it to the available columns, re-renders and raises
    /// <see cref="ColumnWindowChanged"/> with the new start.
    /// </summary>
    /// <param name="delta">The signed number of columns to move (negative moves back).</param>
    private async Task MoveColumnWindowAsync(int delta)
    {
        if (!IsColumnWindowed)
        {
            return;
        }

        var target = Math.Clamp(_columnWindowStart + delta, 0, _columnWindowMaximum);
        if (target == _columnWindowStart)
        {
            return;
        }

        _internalColumnWindow = target;
        _renderedColumns = null;
        StateHasChanged();
        await ColumnWindowChanged.InvokeAsync(target);
    }

    /// <summary>
    /// One wheel notch over the table root: with <c>Shift</c> held it moves the
    /// <see cref="VirtualizeColumns"/> window by exactly one column, through the same clamped
    /// <see cref="MoveColumnWindowAsync"/> path as the built-in controls. Without <c>Shift</c> the
    /// handler returns before touching any state, so the wheel keeps its normal page (or table)
    /// scroll, and with <see cref="VirtualizeColumns"/> off it never runs either.
    /// </summary>
    /// <remarks>
    /// The vertical delta is used when the browser reports one and the horizontal delta of a
    /// shift-wheel gesture otherwise (some platforms swap them); a zero delta is ignored. The table
    /// deliberately does not set <c>@onwheel:preventDefault</c>: Blazor can only decide that per
    /// listener, not per event, so a flag that is "on" for the window would also swallow the plain
    /// wheel over the table. The windowed wrapper has no horizontal scroll of its own, so there is
    /// no default scroll to cancel anyway.
    /// </remarks>
    /// <param name="args">The wheel event, including the modifier keys.</param>
    /// <returns>A task that completes after the window callback ran.</returns>
    private async Task OnColumnWindowWheelAsync(WheelEventArgs args)
    {
        if (!args.ShiftKey || !IsColumnWindowed)
        {
            return;
        }

        var delta = args.DeltaY != 0d ? args.DeltaY : args.DeltaX;
        if (delta == 0d)
        {
            return;
        }

        await MoveColumnWindowAsync(delta > 0d ? 1 : -1);
    }

    /// <summary>
    /// The keyboard counterpart of <see cref="OnColumnWindowWheelAsync"/>: <c>Alt+ArrowLeft</c> and
    /// <c>Alt+ArrowRight</c> move the <see cref="VirtualizeColumns"/> window when the table root (or
    /// an element inside it) has focus. Plain arrows, and every key while
    /// <see cref="VirtualizeColumns"/> is off, are left to the table's own behaviour.
    /// </summary>
    /// <param name="args">The key event, including the modifier keys.</param>
    /// <returns>A task that completes after the window callback ran.</returns>
    private async Task OnColumnWindowKeyDownAsync(KeyboardEventArgs args)
    {
        if (!args.AltKey || !IsColumnWindowed)
        {
            return;
        }

        if (string.Equals(args.Key, "ArrowLeft", StringComparison.Ordinal))
        {
            await MoveColumnWindowAsync(-1);
        }
        else if (string.Equals(args.Key, "ArrowRight", StringComparison.Ordinal))
        {
            await MoveColumnWindowAsync(1);
        }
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
            switch (PinningOf(column))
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

        var start = Math.Clamp(RequestedColumnWindow, 0, unpinned.Count - windowSize);
        _columnWindowed = true;
        _columnWindowStart = start;
        _columnWindowMaximum = unpinned.Count - windowSize;
        if (start != RequestedColumnWindow)
        {
            // The consumer asked for a window the table cannot render (a column was hidden, the
            // column set shrank, ...). Report the effective value once the render is done; an
            // internally navigated window keeps the effective value so the notice cannot repeat.
            if (_internalColumnWindow is not null)
            {
                _internalColumnWindow = start;
            }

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
        _columnWindowMaximum = 0;
        _internalColumnWindow = null;
        return visible;
    }
}
