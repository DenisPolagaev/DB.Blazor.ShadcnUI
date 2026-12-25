using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The spreadsheet-style grid half of <see cref="DataTable{TItem}"/>: cell range selection,
/// clipboard copy/paste, the fill handle and the undo/redo history of cell edits.
/// </summary>
public partial class DataTable<TItem>
{
    private readonly Stack<DataTableHistoryEntry<TItem>> _undoStack = new();
    private readonly Stack<DataTableHistoryEntry<TItem>> _redoStack = new();
    private bool _cellRangeBound;
    private string? _boundCellRangeSignature;

    /// <summary>
    /// Enables spreadsheet-style cell range selection on the body cells: drag or Shift+click to
    /// select a rectangle, Ctrl/Cmd+C copies it as TSV, Ctrl/Cmd+V raises <see cref="CellsPasted"/>,
    /// and the bottom-right fill handle raises <see cref="CellsFilled"/>. Off by default so the
    /// plain table keeps its normal text selection and copy behaviour.
    /// </summary>
    [Parameter]
    public bool EnableCellRangeSelection { get; set; }

    /// <summary>Raised when content is pasted into a selected cell range (already resolved to cells).</summary>
    [Parameter]
    public EventCallback<DataTableCellsPasteEventArgs> CellsPasted { get; set; }

    /// <summary>Raised when the fill handle drag is released (already resolved to cells).</summary>
    [Parameter]
    public EventCallback<DataTableCellsFillEventArgs> CellsFilled { get; set; }

    /// <summary>
    /// Records inline cell edits and binds Ctrl/Cmd+Z (undo) and Ctrl/Cmd+Shift+Z / Ctrl/Cmd+Y
    /// (redo). Undo/redo replays the value through <see cref="OnCellEdit"/>, so the consumer's
    /// existing edit handler applies it; the table never mutates <see cref="Items"/> itself. Off by
    /// default.
    /// </summary>
    [Parameter]
    public bool EnableUndoRedo { get; set; }

    /// <summary>Whether the undo history has an entry.</summary>
    public bool CanUndo => _undoStack.Count > 0;

    /// <summary>Whether the redo history has an entry.</summary>
    public bool CanRedo => _redoStack.Count > 0;

    /// <summary>The number of entries currently undoable.</summary>
    public int UndoCount => _undoStack.Count;

    /// <summary>The number of entries currently redoable.</summary>
    public int RedoCount => _redoStack.Count;

    /// <summary>Clears the undo and redo history.</summary>
    public void ClearHistory()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        StateHasChanged();
    }

    /// <summary>
    /// Reverts the latest inline cell edit by invoking <see cref="OnCellEdit"/> with the previous
    /// value and moves the entry to the redo stack.
    /// </summary>
    public async Task UndoAsync()
    {
        if (_undoStack.Count == 0)
        {
            return;
        }

        var entry = _undoStack.Pop();
        _redoStack.Push(entry);
        await OnCellEdit.InvokeAsync(new DataTableCellEdit<TItem>(entry.Item, entry.ColumnId, entry.OldValue));
        Invalidate();
        StateHasChanged();
    }

    /// <summary>
    /// Reapplies the latest undone inline cell edit by invoking <see cref="OnCellEdit"/> with the
    /// new value and moves the entry back to the undo stack.
    /// </summary>
    public async Task RedoAsync()
    {
        if (_redoStack.Count == 0)
        {
            return;
        }

        var entry = _redoStack.Pop();
        _undoStack.Push(entry);
        await OnCellEdit.InvokeAsync(new DataTableCellEdit<TItem>(entry.Item, entry.ColumnId, entry.NewValue));
        Invalidate();
        StateHasChanged();
    }

    /// <summary>The plain-text value of one cell for clipboard copy, paste and fill.</summary>
    private static string CellClipboardValue(DataTableColumn<TItem> column, TItem item) =>
        ExportText(AggregateSource(column, item));

    /// <summary>Records one committed inline cell edit in the undo history.</summary>
    private void RecordCellEdit(DataTableColumn<TItem> column, DataTableLeaf leaf, string oldValue, string? newValue)
    {
        if (!EnableUndoRedo || newValue is null || string.Equals(oldValue, newValue, StringComparison.Ordinal))
        {
            return;
        }

        _undoStack.Push(new DataTableHistoryEntry<TItem>(leaf.Item, column.Id, oldValue, newValue));
        _redoStack.Clear();
    }

    private string CellRangeSignature() => EnableCellRangeSelection ? "1" : "0";

    private async Task SyncCellRangeAsync()
    {
        var signature = CellRangeSignature();
        if (string.Equals(signature, _boundCellRangeSignature, StringComparison.Ordinal))
        {
            return;
        }

        if (!EnableCellRangeSelection)
        {
            await UnbindCellRangeAsync();
            _boundCellRangeSignature = signature;
            return;
        }

        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is null)
            {
                return;
            }

            _resizeReference ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(
                _resizeModule,
                "bindCellRange",
                _rootElement,
                _resizeReference,
                new { copy = true, paste = true, fill = true });
            _cellRangeBound = true;
            _boundCellRangeSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _cellRangeBound = false;
        }
    }

    private async Task UnbindCellRangeAsync()
    {
        if (!_cellRangeBound || _resizeModule is null)
        {
            _cellRangeBound = false;
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_resizeModule, "unbindCellRange", _rootElement);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            // A disconnected circuit must not break disposal.
        }

        _cellRangeBound = false;
    }

    private static string? ReadGridJsonString(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                _ => property.Value.GetRawText(),
            };
        }

        return null;
    }

    private static IReadOnlyList<DataTableCellValue> ParseGridCells(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<DataTableCellValue>();
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<DataTableCellValue>();
            }

            var result = new List<DataTableCellValue>();
            foreach (var item in document.RootElement.EnumerateArray())
            {
                var rowKey = ReadGridJsonString(item, "rowKey");
                var columnId = ReadGridJsonString(item, "columnId");
                if (rowKey is not null && columnId is not null)
                {
                    result.Add(new DataTableCellValue(
                        rowKey,
                        columnId,
                        ReadGridJsonString(item, "value") ?? string.Empty));
                }
            }

            return result;
        }
        catch (JsonException)
        {
            return Array.Empty<DataTableCellValue>();
        }
    }

    /// <summary>Called by <c>dp-datatable.js</c> when a clipboard paste gesture resolves to cells.</summary>
    [JSInvokable]
    public async Task OnPasteCellsAsync(string? startRowKey, string? startColumnId, string? json)
    {
        var cells = ParseGridCells(json);
        if (cells.Count == 0)
        {
            return;
        }

        await CellsPasted.InvokeAsync(new DataTableCellsPasteEventArgs(
            startRowKey ?? string.Empty,
            startColumnId ?? string.Empty,
            cells));
        Invalidate();
        StateHasChanged();
    }

    /// <summary>Called by <c>dp-datatable.js</c> when a fill-handle drag resolves to cells.</summary>
    [JSInvokable]
    public async Task OnFillCellsAsync(string? startRowKey, string? startColumnId, string? json)
    {
        var cells = ParseGridCells(json);
        if (cells.Count == 0)
        {
            return;
        }

        await CellsFilled.InvokeAsync(new DataTableCellsFillEventArgs(
            startRowKey ?? string.Empty,
            startColumnId ?? string.Empty,
            cells));
        Invalidate();
        StateHasChanged();
    }

    /// <summary>The number of selected cells, for tests and tooling.</summary>
    public async Task<int> SelectedCellCountAsync()
    {
        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is null)
            {
                return 0;
            }

            return await _resizeModule.InvokeAsync<int>("selectedCellCount", _rootElement);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            return 0;
        }
    }

    /// <summary>
    /// Copies the current cell-range selection to the clipboard as TSV from .NET. Returns
    /// <c>false</c> when no range is selected.
    /// </summary>
    public async Task<bool> CopySelectionAsync()
    {
        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is null)
            {
                return false;
            }

            return await _resizeModule.InvokeAsync<bool>("copySelection", _rootElement);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            return false;
        }
    }
}
