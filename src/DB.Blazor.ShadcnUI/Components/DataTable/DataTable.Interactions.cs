using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The interactive half of <see cref="DataTable{TItem}"/>: column resizing, HTML5 row
/// drag-and-drop and inline cell editing. Every feature is opt-in and adds no markup when it is
/// off, so a plain table keeps the exact <c>Table</c> slot contract.
/// </summary>
/// <remarks>
/// <para>
/// Column resizing keeps one module per table root (<c>dp-datatable.js</c>). The pointer drag runs
/// in JS — the width is written to the <c>col</c>/cells directly, so there is no .NET round trip
/// per frame — and only the final width comes back through <see cref="OnColumnResize"/>.
/// Keyboard resizing (ArrowLeft/ArrowRight, RTL aware) lives in the same module.
/// </para>
/// <para>
/// Row reordering uses the browser's HTML5 drag-and-drop, exactly like
/// <see cref="EnableColumnReorder"/>: <c>dragstart</c> remembers the row id and <c>drop</c> moves
/// it in front of the target and reports the new id list. The table never mutates
/// <see cref="Items"/>; the consumer applies the order.
/// </para>
/// <para>
/// Inline editing replaces one cell with <see cref="DataTableColumn{TItem}.CellEditor"/> after a
/// double click or Enter. Enter/blur commits, Escape cancels. Because the editor is a render
/// fragment, the table listens to the cell's bubbled <c>input</c>/<c>change</c> events for the
/// committed value.
/// </para>
/// </remarks>
public partial class DataTable<TItem> : IAsyncDisposable
{
    private const string ResizeModulePath = "./_content/DB.Blazor.ShadcnUI/dp-datatable.js";
    private const double DefaultMinColumnWidth = 48d;

    private readonly Dictionary<string, double> _columnWidths = new(StringComparer.Ordinal);

    private ElementReference _rootElement;
    private IJSObjectReference? _resizeModule;
    private DotNetObjectReference<DataTable<TItem>>? _resizeReference;
    private string? _boundResizeSignature;
    private bool _resizeBound;
    private bool _disposed;

    private string? _dragRowId;
    private string? _editingRowKey;
    private string? _editingColumnId;
    private string? _editingValue;

    /// <summary>
    /// Enables pointer/keyboard resizing of the visible columns. Individual columns opt out through
    /// <see cref="DataTableColumn{TItem}.Resizable"/>; the widths are clamped to
    /// <see cref="DataTableColumn{TItem}.MinWidth"/> and <see cref="DataTableColumn{TItem}.MaxWidth"/>.
    /// </summary>
    [Parameter]
    public bool EnableColumnResize { get; set; }

    /// <summary>
    /// Raised after a resize with the effective widths, keyed by column id. The dictionary contains
    /// every column that has a width, either from a drag/keyboard resize or from
    /// <see cref="DataTableColumn{TItem}.Width"/>.
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyDictionary<string, double>> ColumnWidthsChanged { get; set; }

    /// <summary>
    /// Enables HTML5 drag-and-drop reordering of the body rows. Requires <see cref="RowId"/> so the
    /// new order can be reported; grouping disables it because a flat id list cannot describe a
    /// nested group tree.
    /// </summary>
    [Parameter]
    public bool EnableRowReorder { get; set; }

    /// <summary>Raised after a row drop with every displayed item id, in the new order.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<string>> RowOrderChanged { get; set; }

    /// <summary>
    /// Whether one row participates in drag-and-drop (<c>getRowCanDrag</c>). All rows are draggable
    /// when omitted.
    /// </summary>
    [Parameter]
    public Func<TItem, bool>? RowDraggable { get; set; }

    /// <summary>
    /// Raised when an inline edit commits (Enter or blur) with the row item, column id and the
    /// value captured from the editor.
    /// </summary>
    [Parameter]
    public EventCallback<DataTableCellEdit<TItem>> OnCellEdit { get; set; }

    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Columns render a <c>&lt;colgroup&gt;</c> once a width is involved.</summary>
    private bool ShowColumnGroup => EnableColumnResize || HasColumnWidthStyles;

    private bool HasColumnWidthStyles
    {
        get
        {
            foreach (var column in VisibleColumns)
            {
                if (column.Width is not null || column.MinWidth is not null || column.MaxWidth is not null ||
                    _columnWidths.ContainsKey(column.Id))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Whether the header of <paramref name="column"/> carries a resize handle.</summary>
    private bool ShowResizeHandle(DataTableColumn<TItem> column) => EnableColumnResize && column.Resizable;

    /// <summary>The lower bound a drag may shrink the column to.</summary>
    private double ResizeMinWidth(DataTableColumn<TItem> column) => column.MinWidth ?? DefaultMinColumnWidth;

    /// <summary>The effective width of a column: a drag result wins over the declared one.</summary>
    private double? EffectiveColumnWidth(DataTableColumn<TItem> column) =>
        _columnWidths.TryGetValue(column.Id, out var width) ? width : column.Width;

    /// <summary>
    /// Inline style of a column: the width and its <c>--data-table-column-width</c> variable (the
    /// module writes the variable while dragging), plus the optional bounds.
    /// </summary>
    private string? ColumnStyle(DataTableColumn<TItem> column)
    {
        var width = EffectiveColumnWidth(column);
        var min = column.MinWidth;
        var max = column.MaxWidth;
        if (width is null && min is null && max is null)
        {
            return null;
        }

        var builder = new StringBuilder();
        if (width is { } value)
        {
            var pixels = Pixels(value);
            builder.Append("--data-table-column-width: ").Append(pixels)
                .Append("; width: ").Append(pixels).Append(';');
        }

        if (min is { } minWidth)
        {
            builder.Append(" min-width: ").Append(Pixels(minWidth)).Append(';');
        }

        if (max is { } maxWidth)
        {
            builder.Append(" max-width: ").Append(Pixels(maxWidth)).Append(';');
        }

        return builder.ToString();
    }

    private static string Pixels(double value) =>
        value.ToString("0.###", CultureInfo.InvariantCulture) + "px";

    /// <summary>
    /// Applies a width to a column (a resize drag, a keyboard resize or a programmatic call) and
    /// raises <see cref="ColumnWidthsChanged"/>.
    /// </summary>
    /// <param name="columnId">The column to resize.</param>
    /// <param name="width">The requested width in pixels; clamped to the column's bounds.</param>
    public async Task SetColumnWidthAsync(string columnId, double width)
    {
        var column = FindColumn(columnId);
        if (column is null || !double.IsFinite(width))
        {
            return;
        }

        var min = ResizeMinWidth(column);
        var max = column.MaxWidth is { } maxWidth ? Math.Max(min, maxWidth) : double.PositiveInfinity;
        var clamped = Math.Clamp(width, min, max);

        var current = EffectiveColumnWidth(column);
        if (current is { } value && Math.Abs(value - clamped) < 0.001d)
        {
            return;
        }

        _columnWidths[columnId] = clamped;
        _cellStyles = null;
        _headerStyles = null;
        StateHasChanged();
        await ColumnWidthsChanged.InvokeAsync(SnapshotColumnWidths());
        await RaiseStateChangedAsync();
    }

    /// <summary>
    /// Measures the natural content width of a column in the browser and commits it through
    /// <see cref="SetColumnWidthAsync"/>. A no-op when the column is unknown, not resizable or the
    /// module is unavailable (prerender / a disconnected circuit).
    /// </summary>
    /// <param name="columnId">The id of the column to autosize.</param>
    public async Task AutosizeColumnAsync(string columnId)
    {
        var column = FindColumn(columnId);
        if (column is null || !column.Resizable)
        {
            return;
        }

        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is null)
            {
                return;
            }

            var width = await _resizeModule.InvokeAsync<double>("measureColumnWidth", _rootElement, columnId);
            if (double.IsFinite(width) && width > 0d)
            {
                await SetColumnWidthAsync(columnId, Math.Ceiling(width));
            }
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            // Prerendering or a disconnected circuit has no layout to measure; next render retries.
        }
    }

    /// <summary>
    /// Called by <c>dp-datatable.js</c> when a pointer or keyboard resize ends. Public because the
    /// interop call targets it by name.
    /// </summary>
    /// <param name="columnId">The resized column id.</param>
    /// <param name="width">The new width in pixels.</param>
    [JSInvokable]
    public Task OnColumnResize(string? columnId, double width) =>
        string.IsNullOrEmpty(columnId) ? Task.CompletedTask : SetColumnWidthAsync(columnId, width);

    private IReadOnlyDictionary<string, double> SnapshotColumnWidths()
    {
        var widths = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var column in Columns)
        {
            if (EffectiveColumnWidth(column) is { } width)
            {
                widths[column.Id] = width;
            }
        }

        return widths;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        await AfterRenderSettingsAsync(firstRender);
        await AfterRenderLoadDataAsync();
        AfterRenderChildren();
        AfterRenderDetails();
        await PublishColumnWindowAsync();

        var signature = ResizeSignature();
        if (!string.Equals(signature, _boundResizeSignature, StringComparison.Ordinal))
        {
            if (!EnableColumnResize)
            {
                await UnbindColumnResizeAsync();
                _boundResizeSignature = signature;
            }
            else if (await BindColumnResizeAsync())
            {
                _boundResizeSignature = signature;
            }
        }

        await SyncDetailResizeAsync();
        await SyncCellRangeAsync();
        await AfterRenderShortcutsAsync();
    }

    private string ResizeSignature()
    {
        if (!EnableColumnResize)
        {
            return "0";
        }

        var builder = new StringBuilder("1");
        foreach (var column in VisibleColumns)
        {
            if (column.Resizable)
            {
                builder.Append('|').Append(column.Id);
            }
        }

        return builder.ToString();
    }

    private async Task<bool> BindColumnResizeAsync()
    {
        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is null)
            {
                // A prerendered page (or a bUnit loose runtime) has no module yet: try again on the
                // next render instead of remembering a broken binding.
                return false;
            }

            _resizeReference ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_resizeModule, "bindColumnResize", _rootElement, _resizeReference);
            _resizeBound = true;
            return true;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _resizeBound = false;
            return false;
        }
    }

    private async Task UnbindColumnResizeAsync()
    {
        if (!_resizeBound || _resizeModule is null)
        {
            _resizeBound = false;
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_resizeModule, "unbindColumnResize", _rootElement);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            // A circuit that is already gone must not break disposal.
        }

        _resizeBound = false;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await UnbindShortcutsAsync();
        await UnbindColumnResizeAsync();
        await UnbindDetailResizeAsync();
        await UnbindCellRangeAsync();
        _resizeReference?.Dispose();
        GC.SuppressFinalize(this);
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    /// <summary>Whether rows can be dragged at all.</summary>
    private bool CanReorderRows => EnableRowReorder && RowId is not null && GroupColumns.Count == 0;

    /// <summary>Whether one row is draggable; <see cref="RowDraggable"/> can opt individual rows out.</summary>
    private bool IsRowDraggable(TItem item) =>
        CanReorderRows && GetRowId(item) is not null && (RowDraggable?.Invoke(item) ?? true);

    private bool IsRowDragging(DataTableLeaf leaf) =>
        _dragRowId is not null && string.Equals(leaf.RowId, _dragRowId, StringComparison.Ordinal);

    private void OnRowDragStart(DataTableLeaf leaf)
    {
        if (CanReorderRows)
        {
            _dragRowId = leaf.RowId;
        }
    }

    private void OnRowDragEnd() => _dragRowId = null;

    private async Task MoveRowAsync(DataTableLeaf target)
    {
        var sourceId = _dragRowId;
        _dragRowId = null;
        if (!CanReorderRows || sourceId is null || target.RowId is null ||
            string.Equals(sourceId, target.RowId, StringComparison.Ordinal))
        {
            return;
        }

        var order = new List<string>();
        foreach (var row in View.DisplayRows)
        {
            if (row is DataTableItemRow itemRow && itemRow.Leaf.RowId is { } id)
            {
                order.Add(id);
            }
        }

        if (!order.Contains(sourceId) || !order.Contains(target.RowId))
        {
            return;
        }

        // The source takes the target's slot: measure the target before the removal shifts the
        // indices, otherwise dropping a row on its immediate neighbour is a silent no-op.
        var targetIndex = order.IndexOf(target.RowId);
        order.Remove(sourceId);
        order.Insert(targetIndex, sourceId);
        await RowOrderChanged.InvokeAsync(order);
        // The consumer usually applies the order to the same Items list; drop the cached view so
        // the next render reflects that in-place mutation.
        Invalidate();
    }

    /// <summary>Whether the column can enter inline-edit mode.</summary>
    private bool CanEditColumn(DataTableColumn<TItem> column) =>
        EditMode != DataTableEditMode.None && column.Editable && column.CellEditor is not null;

    private bool IsEditingCell(DataTableLeaf leaf, DataTableColumn<TItem> column) =>
        _editingRowKey is not null &&
        string.Equals(_editingRowKey, leaf.Key, StringComparison.Ordinal) &&
        string.Equals(_editingColumnId, column.Id, StringComparison.Ordinal);

    private void StartCellEdit(DataTableLeaf leaf, DataTableColumn<TItem> column)
    {
        if (!CanEditColumn(column) || IsEditingCell(leaf, column))
        {
            return;
        }

        _editingRowKey = leaf.Key;
        _editingColumnId = column.Id;
        _editingValue = null;
    }

    private void OnCellDoubleClick(DataTableLeaf leaf, DataTableColumn<TItem> column) => StartCellEdit(leaf, column);

    private void OnCellEditorInput(ChangeEventArgs args) => _editingValue = args.Value?.ToString();

    private async Task OnCellKeyDownAsync(KeyboardEventArgs args, DataTableLeaf leaf, DataTableColumn<TItem> column)
    {
        if (!CanEditColumn(column))
        {
            return;
        }

        if (!IsEditingCell(leaf, column))
        {
            if (string.Equals(args.Key, "Enter", StringComparison.Ordinal))
            {
                StartCellEdit(leaf, column);
            }

            return;
        }

        if (string.Equals(args.Key, "Enter", StringComparison.Ordinal))
        {
            await CommitCellEditAsync(leaf, column);
        }
        else if (string.Equals(args.Key, "Escape", StringComparison.Ordinal))
        {
            CancelCellEdit();
        }
    }

    private async Task CommitCellEditAsync(DataTableLeaf leaf, DataTableColumn<TItem> column)
    {
        if (!IsEditingCell(leaf, column))
        {
            return;
        }

        var previousValue = CellClipboardValue(column, leaf.Item);
        var value = _editingValue;
        _editingRowKey = null;
        _editingColumnId = null;
        _editingValue = null;
        RecordCellEdit(column, leaf, previousValue, value);
        await OnCellEdit.InvokeAsync(new DataTableCellEdit<TItem>(leaf.Item, column.Id, value));
        Invalidate();
    }

    private void CancelCellEdit()
    {
        _editingRowKey = null;
        _editingColumnId = null;
        _editingValue = null;
    }
}
