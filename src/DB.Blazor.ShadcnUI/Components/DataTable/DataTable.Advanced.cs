using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The deep-data-table additions: persisted settings, shift/range selection, typed-column
/// defaults and the opt-in responsive card mode. Every member is additive and off by default, so a
/// table that does not set them keeps rendering exactly as before.
/// </summary>
public partial class DataTable<TItem>
{
    private bool _settingsReady;
    private bool _loadSettingsApplied;

    /// <summary>
    /// Loads the persisted table state once, after the first render. The returned state is applied
    /// exactly like <see cref="State"/> through <see cref="LoadState"/>'s private path, without
    /// raising <see cref="StateChanged"/> or <see cref="SaveSettings"/>. Ignored when
    /// <see cref="State"/> is supplied.
    /// </summary>
    /// <remarks>
    /// The callback runs once per table instance. An exception propagates through the renderer like
    /// any other lifecycle callback; it is not retried in a loop.
    /// </remarks>
    [Parameter]
    public Func<Task<DataTableState?>>? LoadSettings { get; set; }

    /// <summary>
    /// Saves the current state after every state change (sort, filter, page, page size, column
    /// visibility, ordered columns, widths and selection). Not called while the initial
    /// <see cref="LoadSettings"/> is still in flight, so a slow load cannot be overwritten by the
    /// default state.
    /// </summary>
    [Parameter]
    public Func<DataTableState, Task>? SaveSettings { get; set; }

    /// <summary>
    /// Opt-in card layout for narrow viewports. When <c>true</c> the table also renders one stacked
    /// card per visible item row and a media query hides the table below
    /// <see cref="ResponsiveBreakpoint"/> (and hides the cards above it). Off by default, so the
    /// table markup is unchanged.
    /// </summary>
    [Parameter]
    public bool Responsive { get; set; }

    /// <summary>
    /// The viewport width, in CSS pixels, at which <see cref="Responsive"/> switches from cards to
    /// the table. Defaults to <c>640</c> (the common <c>sm</c> breakpoint).
    /// </summary>
    [Parameter]
    public int ResponsiveBreakpoint { get; set; } = 640;

    /// <summary>
    /// Card content used by <see cref="Responsive"/> instead of the default label/value list. When
    /// omitted the table falls back to <see cref="RowRender"/> and then to one row per visible
    /// column.
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? CardTemplate { get; set; }

    /// <summary>
    /// Opt-in horizontal column virtualization. The parameters are reserved for the JS-assisted
    /// windowing mode: without a scroll-position signal the table cannot know which columns are
    /// visible, so the current implementation renders every visible column (a documented limited
    /// mode) and preserves column order and pinning exactly. Off by default.
    /// </summary>
    [Parameter]
    public bool AllowColumnVirtualization { get; set; }

    /// <summary>
    /// Extra columns the future <see cref="AllowColumnVirtualization"/> window would render on each
    /// side of the viewport. Defaults to <c>1</c>; it has no effect in the current limited mode,
    /// which always renders the full column set.
    /// </summary>
    [Parameter]
    public int ColumnVirtualizationOverscanCount { get; set; } = 1;

    /// <summary>The sanitized breakpoint used by <see cref="ResponsiveCss"/>.</summary>
    private int EffectiveResponsiveBreakpoint => Math.Max(1, ResponsiveBreakpoint);

    /// <summary>
    /// The media queries of the responsive card mode, emitted only when <see cref="Responsive"/> is
    /// on. The selectors are scoped by the breakpoint value so two responsive tables with different
    /// breakpoints do not fight over each other.
    /// </summary>
    private string ResponsiveCss
    {
        get
        {
            var breakpoint = EffectiveResponsiveBreakpoint;
            var value = breakpoint.ToString(CultureInfo.InvariantCulture);
            var below = (breakpoint - 0.02d).ToString("0.##", CultureInfo.InvariantCulture);
            var selector =
                "[data-slot='data-table'][data-responsive='true'][data-responsive-breakpoint='" + value + "']";

            return
                "@media (max-width: " + below + "px) { " + selector +
                " [data-slot='data-table-table-wrapper'] { display: none; } } " +
                "@media (min-width: " + value + "px) { " + selector +
                " [data-slot='data-table-cards'] { display: none; } }";
        }
    }

    /// <summary>Loads <see cref="LoadSettings"/> once, before the first <see cref="LoadData"/> request.</summary>
    private async Task AfterRenderSettingsAsync(bool firstRender)
    {
        if (!firstRender || _loadSettingsApplied)
        {
            return;
        }

        _loadSettingsApplied = true;
        if (State is not null || LoadSettings is null)
        {
            _settingsReady = true;
            return;
        }

        try
        {
            var state = await LoadSettings();
            if (state is not null)
            {
                ApplyState(state);
                _stateSnapshot = State;
                Invalidate();
                StateHasChanged();
                await RequestLoadDataAsync();
            }
        }
        finally
        {
            _settingsReady = true;
        }
    }

    /// <summary>Runs <see cref="SaveSettings"/> after a user state change, unless the load is still running.</summary>
    private async Task SaveSettingsAsync(DataTableState state)
    {
        if (!_settingsReady || SaveSettings is not { } save)
        {
            return;
        }

        await save(state);
    }

    /// <summary>
    /// Selects or clears every row between two ids in the current filtered/sorted order. Used by the
    /// shift-click range of <see cref="DataTableSelectionMode.Multiple"/> and
    /// <see cref="DataTableSelectionMode.CheckBox"/>.
    /// </summary>
    private bool SelectRange(string fromId, string toId, bool select)
    {
        var ids = new List<string>();
        foreach (var item in View.FilteredItems)
        {
            if (GetRowId(item) is { } id)
            {
                ids.Add(id);
            }
        }

        var start = ids.IndexOf(fromId);
        var end = ids.IndexOf(toId);
        if (start < 0 || end < 0)
        {
            return false;
        }

        if (start > end)
        {
            (start, end) = (end, start);
        }

        var changed = false;
        for (var index = start; index <= end; index++)
        {
            changed |= select ? _selected.Add(ids[index]) : _selected.Remove(ids[index]);
        }

        return changed;
    }

    /// <summary>
    /// The shift-click handler of the checkbox cell. A plain click only records the range anchor
    /// (the checkbox itself performs the toggle); a shift-click selects the range from the anchor to
    /// the clicked row, so the header/footer counts span the filtered rows.
    /// </summary>
    private async Task OnSelectionCellClickAsync(MouseEventArgs args, DataTableLeaf leaf)
    {
        if (!CanSelectCheckBox || leaf.RowId is null)
        {
            return;
        }

        if (args.ShiftKey != true)
        {
            _selectionAnchorId = leaf.RowId;
            return;
        }

        if (_selectionAnchorId is not { } anchor ||
            string.Equals(anchor, leaf.RowId, StringComparison.Ordinal))
        {
            _selectionAnchorId = leaf.RowId;
            return;
        }

        if (!SelectRange(anchor, leaf.RowId, select: true))
        {
            return;
        }

        Invalidate();
        await SelectedIdsChanged.InvokeAsync(new HashSet<string>(_selected, StringComparer.Ordinal));
        await RaiseStateChangedAsync();
    }

    /// <summary>Whether the responsive card of <paramref name="item"/> is in the selection.</summary>
    private bool IsCardSelected(TItem item) =>
        CanSelect && GetRowId(item) is { } id && _selected.Contains(id);

    /// <summary>
    /// The default text of a column with a <see cref="DataTableColumn{TItem}.Type"/> and no custom
    /// <see cref="DataTableColumn{TItem}.Cell"/>. The raw value comes from the export/sort/search/
    /// filter accessors, in that order (the same source the footer and export use).
    /// </summary>
    private static string DefaultCellText(DataTableColumn<TItem> column, TItem item)
    {
        var raw = AggregateSource(column, item);
        if (raw is null)
        {
            return string.Empty;
        }

        return column.Type switch
        {
            DataTableColumnType.Number or DataTableColumnType.Date when raw is IFormattable formattable =>
                formattable.ToString(column.Format, ShadcnLocalizer.CurrentCulture),
            DataTableColumnType.Number or DataTableColumnType.Date => raw.ToString() ?? string.Empty,
            DataTableColumnType.Boolean => IsTrue(raw) ? "true" : "false",
            DataTableColumnType.Select => LookupLabel(column, raw),
            _ => raw.ToString() ?? string.Empty,
        };
    }

    /// <summary>Interprets a raw boolean as a checkbox value (accepts <c>true</c>/<c>1</c>/<c>yes</c>).</summary>
    private static bool IsTrue(object raw) => raw switch
    {
        bool value => value,
        string text => bool.TryParse(text, out var parsed)
            ? parsed
            : text.Equals("1", StringComparison.Ordinal) ||
              text.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
              text.Equals("on", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    /// <summary>The display label of a lookup value, falling back to the raw text.</summary>
    private static string LookupLabel(DataTableColumn<TItem> column, object raw)
    {
        var text = raw.ToString() ?? string.Empty;
        if (column.FilterLookup is { } lookup)
        {
            foreach (var option in lookup)
            {
                if (string.Equals(option.Value, text, StringComparison.Ordinal))
                {
                    return option.DisplayLabel;
                }
            }
        }

        return text;
    }
}
