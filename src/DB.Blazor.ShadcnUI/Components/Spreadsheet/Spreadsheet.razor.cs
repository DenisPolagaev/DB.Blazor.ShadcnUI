using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A compact, dependency-free spreadsheet: a scrollable A1 grid, a formula bar, range selection,
/// keyboard navigation, copy/paste over TSV, undo/redo, and CSV/XLSX import and export.
/// </summary>
/// <remarks>
/// <para>
/// The port keeps the essential Radzen Spreadsheet behaviour (worksheets, cells with a value or a
/// formula, formulas, selection, toolbar and file round-trip) but not its full feature set. There is
/// one editable grid per worksheet, no charts, images, merged cells, conditional formatting or
/// pivot tables, and the formula engine supports the documented subset only.
/// </para>
/// <para>
/// The component can be data-bound through <see cref="Sheets"/> / <see cref="Worksheet"/> or used
/// uncontrolled with <see cref="Rows"/> and <see cref="Columns"/>. <see cref="Values"/> seeds cells by
/// A1 reference, which is the shortest way to put a few values on the grid without building rows.
/// </para>
/// </remarks>
public partial class Spreadsheet : ShadcnComponent
{
    private const int UndoLimit = 50;
    private const double DefaultColumnWidth = 112;

    private readonly List<SpreadsheetSheet> _sheets = [new SpreadsheetSheet("Sheet1")];
    private readonly List<SpreadsheetEdit> _undo = [];
    private readonly List<SpreadsheetEdit> _redo = [];
    private readonly Dictionary<string, ElementReference> _cellReferences = new(StringComparer.Ordinal);

    private readonly SpreadsheetSheet _fallbackSheet = new("Sheet1");

    private IReadOnlyList<SpreadsheetSheet>? _sheetsReference;
    private SpreadsheetSheet? _worksheetReference;
    private IReadOnlyDictionary<string, object?>? _valuesReference;
    private SpreadsheetSelection? _selectionParameter;
    private string? _activeCellParameter;
    private object? _lastExternalValue;
    private object? _lastValueParameter;
    private bool _initialized;
    private int _activeSheet;
    private SpreadsheetSelection _selection;
    private SpreadsheetFormulaEngine? _engine;
    private bool _editing;
    private int _editRow;
    private int _editColumn;
    private string _editText = string.Empty;
    private string? _editError;
    private string _formulaBarText = string.Empty;
    private bool _focusEditor;
    private bool _focusCell;
    private string _clipboard = string.Empty;
    private ElementReference _editorReference;
    private int _lastClickRow = -1;
    private int _lastClickColumn = -1;
    private long _lastClickAt;
    private readonly KeyedHandlers<(int Row, int Column), MouseEventArgs> _cellClickHandlers = new();
    private readonly KeyedHandlers<(int Row, int Column), MouseEventArgs> _cellDoubleClickHandlers = new();
    private readonly KeyedHandlers<(int Row, int Column), KeyboardEventArgs> _cellKeyDownHandlers = new();
    private Func<(int Row, int Column), MouseEventArgs, Task>? _cellClickDelegate;
    private Func<(int Row, int Column), MouseEventArgs, Task>? _cellDoubleClickDelegate;
    private Func<(int Row, int Column), KeyboardEventArgs, Task>? _cellKeyDownDelegate;
    private int _dataVersion;
    private int _renderCacheVersion = -1;
    private Dictionary<(int Row, int Column), CellRender>? _cellRenders;
    private int _baseClassesVersion = -1;
    private Dictionary<(int Row, int Column), string>? _cellBaseClasses;
    private string[][]? _cellReferenceGrid;
    private int _referenceRows = -1;
    private int _referenceColumns = -1;
    private string[]? _columnNames;
    private int _columnNamesCount = -1;
    private string[]? _columnWidths;
    private int _columnWidthsSheet = -1;
    private int _columnWidthsVersion = -1;

    /// <summary>The JS runtime used for the optional system clipboard calls.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The workbook tabs. Ignored when <see cref="Worksheet"/> is set and this is empty.</summary>
    [Parameter]
    public IReadOnlyList<SpreadsheetSheet>? Sheets { get; set; }

    /// <summary>A single worksheet; a shorthand for a one-tab <see cref="Sheets"/> list.</summary>
    [Parameter]
    public SpreadsheetSheet? Worksheet { get; set; }

    /// <summary>The minimum number of rows to render; <c>100</c> by default.</summary>
    [Parameter]
    public int Rows { get; set; } = 100;

    /// <summary>The minimum number of columns to render; <c>26</c> (A–Z) by default.</summary>
    [Parameter]
    public int Columns { get; set; } = 26;

    /// <summary>Shows the toolbar with undo/redo, bold, alignment and number formatting.</summary>
    [Parameter]
    public bool ShowToolbar { get; set; } = true;

    /// <summary>Shows the name box and the formula input above the grid.</summary>
    [Parameter]
    public bool ShowFormulaBar { get; set; } = true;

    /// <summary>Disables editing, formatting and paste; navigation and copy stay available.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>The accessible name of the grid; <c>Spreadsheet</c> by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>An optional controlled selection; a new value moves the active cell.</summary>
    [Parameter]
    public SpreadsheetSelection? Selection { get; set; }

    /// <summary>Raised when the selection changes through a click, the keyboard or a toolbar action.</summary>
    [Parameter]
    public EventCallback<SpreadsheetSelection> SelectionChanged { get; set; }

    /// <summary>An optional controlled active cell, for example <c>B3</c>.</summary>
    [Parameter]
    public string? ActiveCell { get; set; }

    /// <summary>Raised with the new A1 reference when the active cell changes.</summary>
    [Parameter]
    public EventCallback<string?> ActiveCellChanged { get; set; }

    /// <summary>The current active-cell value; setting it writes the active cell.</summary>
    [Parameter]
    public object? Value { get; set; }

    /// <summary>Raised when the active-cell value changes.</summary>
    [Parameter]
    public EventCallback<object?> ValueChanged { get; set; }

    /// <summary>Seeds cells from A1 references on first render; a missing key is left untouched.</summary>
    [Parameter]
    public IReadOnlyDictionary<string, object?>? Values { get; set; }

    /// <summary>Raised after a cell changes; kept as the documented Radzen event name.</summary>
    [Parameter]
    public EventCallback<SpreadsheetCellChanged> Changed { get; set; }

    /// <summary>Raised after a cell changes; an alias of <see cref="Changed"/>.</summary>
    [Parameter]
    public EventCallback<SpreadsheetCellChanged> CellChanged { get; set; }

    /// <summary>The worksheets the component currently renders.</summary>
    public IReadOnlyList<SpreadsheetSheet> CurrentSheets => _sheets;

    /// <summary>The active worksheet.</summary>
    public SpreadsheetSheet ActiveSheet => _sheets.Count == 0
        ? _fallbackSheet
        : _sheets[Math.Clamp(_activeSheet, 0, _sheets.Count - 1)];

    /// <summary>The current selection.</summary>
    public SpreadsheetSelection CurrentSelection => _selection;

    /// <summary>The A1 reference of the active cell.</summary>
    public string ActiveReference => _selection.ActiveReference;

    /// <summary>The number of rendered rows.</summary>
    public int RowCount => Math.Max(1, Math.Max(Rows, ActiveSheet.Rows.Count));

    /// <summary>The number of rendered columns.</summary>
    public int ColumnCount =>
        Math.Max(1, Math.Max(Columns, Math.Max(ActiveSheet.UsedColumnCount, ActiveSheet.ColumnWidths.Count)));

    /// <summary>Whether <see cref="UndoAsync"/> can revert an edit.</summary>
    public bool CanUndo => _undo.Count > 0;

    /// <summary>Whether <see cref="RedoAsync"/> can replay an edit.</summary>
    public bool CanRedo => _redo.Count > 0;

    /// <inheritdoc />
    protected override string SlotName => "spreadsheet";

    private string EffectiveAriaLabel => AriaLabel ?? "Spreadsheet";

    private string? Classes => MergeClass(
        "cn-spreadsheet flex w-full flex-col gap-2 rounded-md border border-border bg-background text-foreground");

    private string ToolbarClasses => "cn-spreadsheet-toolbar flex flex-wrap items-center gap-1 border-b border-border bg-muted/40 px-1 py-1";

    private string FormulaBarClasses => "cn-spreadsheet-formula-bar flex items-center gap-1 border-b border-border px-1 py-1";

    private string ViewportClasses => "cn-spreadsheet-viewport relative w-full overflow-auto";

    private string TableClasses => "cn-spreadsheet-grid w-max min-w-full border-separate border-spacing-0 text-sm";

    private bool IsEditing(int row, int column) => _editing && row == _editRow && column == _editColumn;

    private SpreadsheetCell? ActiveCellModel => FindCell(_selection.FocusRow, _selection.FocusColumn);

    private SpreadsheetFormat ActiveFormat => ActiveCellModel?.Format ?? SpreadsheetFormat.Default;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        InvalidateCellCaches();
        var sheetsChanged = !ReferenceEquals(Sheets, _sheetsReference) ||
                            !ReferenceEquals(Worksheet, _worksheetReference);
        if (!_initialized || sheetsChanged)
        {
            RebuildSheets();
        }
        else
        {
            // A consumer can mutate the adopted cells between renders; drop cached results so the
            // next read sees the new values without requiring an edit event.
            _engine?.Invalidate();
        }

        if (!ReferenceEquals(Values, _valuesReference))
        {
            _valuesReference = Values;
            ApplySeedValues(Values);
        }

        if (Selection is { } parameterSelection && parameterSelection != _selectionParameter)
        {
            _selection = Clamp(parameterSelection);
            RememberSelection();
            _editing = false;
            SyncFormulaBar();
        }

        if (!string.IsNullOrWhiteSpace(ActiveCell) &&
            !string.Equals(ActiveCell, _activeCellParameter, StringComparison.OrdinalIgnoreCase) &&
            SpreadsheetSelection.TryParse(ActiveCell, _activeSheet, out var activeSelection))
        {
            _selection = Clamp(activeSelection);
            RememberSelection();
            _editing = false;
            SyncFormulaBar();
        }

        if (!Equals(Value, _lastExternalValue))
        {
            var external = Value;
            _lastExternalValue = external;
            var cell = ActiveCellModel ?? EnsureCell(_selection.FocusRow, _selection.FocusColumn);
            if (!ReadOnly && !cell.ReadOnly)
            {
                ApplyCell(cell.Row, cell.Column, external, null, recordUndo: true);
                _lastValueParameter = GetCellValue(cell);
            }
        }
    }

    /// <summary>Selects a cell by A1 reference, optionally extending the current range.</summary>
    /// <param name="reference">The A1 reference.</param>
    /// <param name="extend">Keeps the anchor and moves the focus.</param>
    public Task SelectCellAsync(string reference, bool extend = false)
    {
        if (!SpreadsheetReference.TryParse(reference, out var row, out var column))
        {
            throw new ArgumentException("The reference is not a valid A1 cell reference.", nameof(reference));
        }

        return SelectAsync(row, column, extend);
    }

    /// <summary>Writes a literal value to a cell.</summary>
    /// <param name="reference">The A1 reference.</param>
    /// <param name="value">The literal value; a formula string is treated as text.</param>
    public async Task SetCellAsync(string reference, object? value)
    {
        if (!SpreadsheetReference.TryParse(reference, out var row, out var column))
        {
            throw new ArgumentException("The reference is not a valid A1 cell reference.", nameof(reference));
        }

        await ApplyCellAsync(row, column, value, null);
    }

    /// <summary>Writes a formula to a cell. The leading <c>=</c> is optional.</summary>
    /// <param name="reference">The A1 reference.</param>
    /// <param name="formula">The formula text.</param>
    public async Task SetFormulaAsync(string reference, string formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        if (!SpreadsheetReference.TryParse(reference, out var row, out var column))
        {
            throw new ArgumentException("The reference is not a valid A1 cell reference.", nameof(reference));
        }

        var text = formula.Trim();
        if (text.StartsWith('='))
        {
            text = text[1..].Trim();
        }

        await ApplyCellAsync(row, column, null, text.Length == 0 ? null : text);
    }

    /// <summary>Gets the literal value or the computed value of a cell.</summary>
    /// <param name="reference">The A1 reference.</param>
    public object? GetCellValue(string reference)
    {
        if (!SpreadsheetReference.TryParse(reference, out var row, out var column))
        {
            throw new ArgumentException("The reference is not a valid A1 cell reference.", nameof(reference));
        }

        var cell = FindCell(row, column);
        return cell is null ? null : GetCellValue(cell);
    }

    /// <summary>Gets the display text of a cell (the formula result, formatted).</summary>
    /// <param name="reference">The A1 reference.</param>
    public string GetCellText(string reference)
    {
        if (!SpreadsheetReference.TryParse(reference, out var row, out var column))
        {
            throw new ArgumentException("The reference is not a valid A1 cell reference.", nameof(reference));
        }

        var cell = FindCell(row, column);
        return cell is null ? string.Empty : GetDisplayValue(cell);
    }

    /// <summary>Reverts the most recent cell edit.</summary>
    public async Task UndoAsync()
    {
        if (ReadOnly || _undo.Count == 0)
        {
            return;
        }

        var edit = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        ApplyEdit(edit, undo: true);
        _redo.Add(edit);
        await ValueChanged.InvokeAsync(_lastValueParameter);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Replays the most recently undone edit.</summary>
    public async Task RedoAsync()
    {
        if (ReadOnly || _redo.Count == 0)
        {
            return;
        }

        var edit = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        ApplyEdit(edit, undo: false);
        _undo.Add(edit);
        await ValueChanged.InvokeAsync(_lastValueParameter);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Toggles bold on every cell of the selection.</summary>
    public async Task ToggleBoldAsync()
    {
        if (ReadOnly)
        {
            return;
        }

        var bold = !ActiveFormat.Bold;
        await ApplyFormatAsync(format => format with { Bold = bold });
    }

    /// <summary>Sets the horizontal alignment of every cell of the selection.</summary>
    /// <param name="alignment">The new alignment.</param>
    public async Task SetAlignmentAsync(SpreadsheetAlignment alignment)
    {
        if (ReadOnly)
        {
            return;
        }

        await ApplyFormatAsync(format => format with { Alignment = alignment });
    }

    /// <summary>Cycles the active cell's number format through the toolbar presets.</summary>
    public async Task CycleNumberFormatAsync()
    {
        if (ReadOnly)
        {
            return;
        }

        var next = ActiveFormat.NumberFormat switch
        {
            null => "N2",
            "N2" => "0.00",
            "0.00" => "P0",
            "P0" => "C2",
            _ => null,
        };
        await ApplyFormatAsync(format => format with { NumberFormat = next });
    }

    /// <summary>Clears every cell of the selection.</summary>
    public async Task ClearSelectionAsync()
    {
        if (ReadOnly)
        {
            return;
        }

        for (var row = _selection.MinRow; row <= _selection.MaxRow; row++)
        {
            for (var column = _selection.MinColumn; column <= _selection.MaxColumn; column++)
            {
                var cell = FindCell(row, column);
                if (cell is not null && (cell.HasFormula || cell.Value is not null))
                {
                    await ApplyCellAsync(row, column, null, null);
                }
            }
        }
    }

    /// <summary>Copies the selection as tab-separated values and formulas.</summary>
    /// <returns>The clipboard text.</returns>
    public async Task<string> CopySelectionAsync()
    {
        _clipboard = BuildSelectionText();
        try
        {
            await Js.InvokeVoidAsync("navigator.clipboard.writeText", _clipboard);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            // A prerendered page or a denied clipboard permission still keeps the in-memory copy.
        }

        return _clipboard;
    }

    /// <summary>Pastes tab-separated text at the active cell.</summary>
    /// <param name="text">The TSV payload; quoted CSV with commas is accepted as a fallback.</param>
    public async Task PasteTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (ReadOnly || text.Length == 0)
        {
            return;
        }

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Contains('\t')
            ? normalized.TrimEnd('\n').Split('\n')
            : ParseCsv(normalized).Select(row => string.Join('\t', row)).ToArray();
        var startRow = _selection.FocusRow;
        var startColumn = _selection.FocusColumn;
        var lastRow = startRow;
        var lastColumn = startColumn;
        foreach (var line in lines)
        {
            var values = line.Split('\t');
            for (var index = 0; index < values.Length; index++)
            {
                var row = startRow + (lastRow - startRow);
                var column = startColumn + index;
                if (row >= RowCount || column >= ColumnCount)
                {
                    continue;
                }

                var (value, formula) = ParseInput(values[index]);
                await ApplyCellAsync(row, column, value, formula);
                lastColumn = Math.Max(lastColumn, column);
            }

            lastRow++;
            if (lastRow >= RowCount)
            {
                break;
            }
        }

        _selection = new SpreadsheetSelection(
            _activeSheet,
            startRow,
            startColumn,
            Math.Min(lastRow - 1, RowCount - 1),
            Math.Min(lastColumn, ColumnCount - 1));
        _editing = false;
        SyncFormulaBar();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Reads the system clipboard and pastes it at the active cell.</summary>
    public async Task PasteFromClipboardAsync()
    {
        if (ReadOnly)
        {
            return;
        }

        string? text = null;
        try
        {
            text = await Js.InvokeAsync<string>("navigator.clipboard.readText");
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }

        await PasteTextAsync(string.IsNullOrEmpty(text) ? _clipboard : text);
    }

    /// <summary>Selects the whole used range of the active sheet.</summary>
    public Task SelectUsedRangeAsync()
    {
        var rows = Math.Max(1, ActiveSheet.UsedRowCount);
        var columns = Math.Max(1, ActiveSheet.UsedColumnCount);
        return SelectAsync(rows - 1, columns - 1, false, anchorRow: 0, anchorColumn: 0);
    }

    /// <summary>Switches to a worksheet by index.</summary>
    /// <param name="index">The zero-based tab index.</param>
    public async Task SwitchSheetAsync(int index)
    {
        if (index < 0 || index >= _sheets.Count || index == _activeSheet)
        {
            return;
        }

        _activeSheet = index;
        _selection = new SpreadsheetSelection(index, 0, 0);
        _editing = false;
        _cellReferences.Clear();
        InvalidateCellCaches();
        _engine?.Invalidate();
        RememberSelection();
        SyncFormulaBar();
        await NotifySelectionAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusEditor)
        {
            _focusEditor = false;
            try
            {
                await _editorReference.FocusAsync();
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }

            return;
        }

        if (_focusCell)
        {
            _focusCell = false;
            if (_cellReferences.TryGetValue(_selection.ActiveReference, out var cellReference))
            {
                try
                {
                    await cellReference.FocusAsync();
                }
                catch (Exception exception) when (IsInteropFailure(exception))
                {
                }
            }
        }
    }

    internal SpreadsheetCell? FindCell(int row, int column) => ActiveSheet.Find(row, column);

    internal SpreadsheetCell EnsureCell(int row, int column) => ActiveSheet.EnsureCell(row, column);

    internal object? GetCellValue(SpreadsheetCell cell) => cell.HasFormula ? GetComputedValue(cell) : cell.Value;

    internal string GetDisplayValue(SpreadsheetCell cell) =>
        FormatDisplay(GetCellValue(cell), cell.Format);

    internal string GetCellDisplayValue(int row, int column)
    {
        var cell = FindCell(row, column);
        return cell is null ? string.Empty : GetDisplayValue(cell);
    }

    internal object? GetComputedValue(SpreadsheetCell cell)
    {
        _engine ??= CreateEngine();
        return _engine.GetValue(cell.Row, cell.Column);
    }

    internal SpreadsheetFormulaEngine CreateEngine() =>
        new(() => ActiveSheet, () => RowCount, () => ColumnCount);

    internal SpreadsheetFormulaEngine CreateEngine(SpreadsheetSheet sheet) =>
        new(
            () => sheet,
            () => Math.Max(1, Math.Max(Rows, sheet.Rows.Count)),
            () => Math.Max(1, Math.Max(Columns, Math.Max(sheet.UsedColumnCount, sheet.ColumnWidths.Count))));

    private void RebuildSheets()
    {
        _cellReferences.Clear();
        InvalidateCellCaches();
        _sheets.Clear();
        if (Sheets is { Count: > 0 })
        {
            _sheets.AddRange(Sheets);
        }
        else if (Worksheet is not null)
        {
            _sheets.Add(Worksheet);
        }

        if (_sheets.Count == 0)
        {
            _sheets.Add(new SpreadsheetSheet("Sheet1"));
        }

        foreach (var sheet in _sheets)
        {
            sheet.Normalize();
        }

        _sheetsReference = Sheets;
        _worksheetReference = Worksheet;
        _activeSheet = Math.Clamp(_activeSheet, 0, _sheets.Count - 1);
        _selection = Selection is { } controlledSelection
            ? Clamp(controlledSelection)
            : SpreadsheetSelection.TryParse(ActiveCell, _activeSheet, out var controlledCell)
                ? Clamp(controlledCell)
                : new SpreadsheetSelection(_activeSheet, 0, 0);
        _engine = CreateEngine();
        RememberSelection();
        _lastValueParameter = ActiveCellValue();
        _undo.Clear();
        _redo.Clear();
        _editing = false;
        _initialized = true;
        SyncFormulaBar();
    }

    private void ApplySeedValues(IReadOnlyDictionary<string, object?>? values)
    {
        if (values is null)
        {
            return;
        }

        foreach (var pair in values)
        {
            if (!SpreadsheetReference.TryParse(pair.Key, out var row, out var column))
            {
                continue;
            }

            EnsureCell(row, column).Value = pair.Value;
        }

        _engine?.Invalidate();
        InvalidateCellCaches();
        SyncFormulaBar();
    }

    private void RememberSelection()
    {
        _selectionParameter = _selection;
        _activeCellParameter = _selection.ActiveReference;
        Selection = _selection;
        ActiveCell = _selection.ActiveReference;
    }

    private SpreadsheetSelection Clamp(SpreadsheetSelection selection)
    {
        if (selection.Sheet != _activeSheet)
        {
            _activeSheet = Math.Clamp(selection.Sheet, 0, _sheets.Count - 1);
            _engine?.Invalidate();
        }

        return new SpreadsheetSelection(
            _activeSheet,
            Math.Clamp(selection.AnchorRow, 0, Math.Max(0, RowCount - 1)),
            Math.Clamp(selection.AnchorColumn, 0, Math.Max(0, ColumnCount - 1)),
            Math.Clamp(selection.FocusRow, 0, Math.Max(0, RowCount - 1)),
            Math.Clamp(selection.FocusColumn, 0, Math.Max(0, ColumnCount - 1)));
    }

    private async Task SelectAsync(
        int row,
        int column,
        bool extend = false,
        int? anchorRow = null,
        int? anchorColumn = null,
        bool focusCell = true)
    {
        row = Math.Clamp(row, 0, RowCount - 1);
        column = Math.Clamp(column, 0, ColumnCount - 1);
        _selection = extend || anchorRow is not null || anchorColumn is not null
            ? new SpreadsheetSelection(
                _activeSheet,
                anchorRow ?? _selection.AnchorRow,
                anchorColumn ?? _selection.AnchorColumn,
                row,
                column)
            : new SpreadsheetSelection(_activeSheet, row, column);
        RememberSelection();
        _editing = false;
        _editError = null;
        _focusCell = focusCell;
        SyncFormulaBar();
        await NotifySelectionAsync();
        await InvokeAsync(StateHasChanged);
    }

    private async Task MoveSelectionAsync(int rowDelta, int columnDelta, bool extend)
    {
        var row = Math.Clamp(_selection.FocusRow + rowDelta, 0, RowCount - 1);
        var column = Math.Clamp(_selection.FocusColumn + columnDelta, 0, ColumnCount - 1);
        await SelectAsync(row, column, extend);
    }

    private async Task NotifySelectionAsync()
    {
        await SelectionChanged.InvokeAsync(_selection);
        await ActiveCellChanged.InvokeAsync(_selection.ActiveReference);
        var value = ActiveCellValue();
        if (!Equals(value, _lastValueParameter))
        {
            _lastValueParameter = value;
            Value = value;
            await ValueChanged.InvokeAsync(value);
        }
    }

    private async Task OnCellClickAsync(int row, int column, MouseEventArgs args)
    {
        if (IsEditing(row, column))
        {
            return;
        }

        var now = Environment.TickCount64;
        var isSecondClick = row == _lastClickRow && column == _lastClickColumn && now - _lastClickAt < 500;
        _lastClickRow = row;
        _lastClickColumn = column;
        _lastClickAt = now;

        if (isSecondClick)
        {
            // A re-render between the two clicks replaces the cell element, so the browser does not
            // raise `dblclick`; the second click on the same cell is the edit gesture instead.
            BeginEdit(row, column);
            return;
        }

        await SelectAsync(row, column, args.ShiftKey, focusCell: false);
    }

    private Task OnCellDoubleClickAsync(int row, int column, MouseEventArgs args)
    {
        BeginEdit(row, column);
        return Task.CompletedTask;
    }

    private async Task OnCellKeyDownAsync(int row, int column, KeyboardEventArgs args)
    {
        if (_editing)
        {
            return;
        }

        if (args.CtrlKey || args.MetaKey)
        {
            switch (args.Key.ToLowerInvariant())
            {
                case "c":
                    await CopySelectionAsync();
                    return;
                case "x":
                    await CopySelectionAsync();
                    await ClearSelectionAsync();
                    return;
                case "v":
                    await PasteFromClipboardAsync();
                    return;
                case "z":
                    await UndoAsync();
                    return;
                case "y":
                    await RedoAsync();
                    return;
                case "a":
                    await SelectUsedRangeAsync();
                    return;
            }
        }

        switch (args.Key)
        {
            case "ArrowUp":
                await MoveSelectionAsync(-1, 0, args.ShiftKey);
                return;
            case "ArrowDown":
                await MoveSelectionAsync(1, 0, args.ShiftKey);
                return;
            case "ArrowLeft":
                await MoveSelectionAsync(0, -1, args.ShiftKey);
                return;
            case "ArrowRight":
                await MoveSelectionAsync(0, 1, args.ShiftKey);
                return;
            case "Tab":
                await MoveSelectionAsync(0, args.ShiftKey ? -1 : 1, false);
                return;
            case "Enter":
                if (ReadOnly)
                {
                    await MoveSelectionAsync(1, 0, false);
                }
                else
                {
                    BeginEdit(row, column);
                }

                return;
            case "F2":
                BeginEdit(row, column);
                return;
            case "Home":
                await SelectAsync(args.CtrlKey ? 0 : row, 0);
                return;
            case "End":
                await SelectAsync(row, ColumnCount - 1);
                return;
            case "PageUp":
                await MoveSelectionAsync(-10, 0, args.ShiftKey);
                return;
            case "PageDown":
                await MoveSelectionAsync(10, 0, args.ShiftKey);
                return;
            case "Delete":
            case "Backspace":
                await ClearSelectionAsync();
                return;
            case "Escape":
                _editing = false;
                _editError = null;
                SyncFormulaBar();
                await InvokeAsync(StateHasChanged);
                return;
        }

        if (!ReadOnly && args.Key.Length == 1 && !char.IsControl(args.Key[0]))
        {
            BeginEdit(row, column, args.Key);
        }
    }

    private void BeginEdit(int row, int column, string? initial = null)
    {
        if (ReadOnly)
        {
            return;
        }

        var cell = FindCell(row, column) ?? EnsureCell(row, column);
        if (cell.ReadOnly)
        {
            return;
        }

        _selection = new SpreadsheetSelection(_activeSheet, row, column);
        RememberSelection();
        _formulaBarText = BuildEditText(cell);
        _editing = true;
        _editRow = row;
        _editColumn = column;
        _editText = initial ?? BuildEditText(cell);
        _editError = null;
        _focusEditor = true;
        StateHasChanged();
    }

    private void OnEditorInput(ChangeEventArgs args)
    {
        _editText = args.Value?.ToString() ?? string.Empty;
    }

    private async Task OnEditorKeyDownAsync(KeyboardEventArgs args)
    {
        switch (args.Key)
        {
            case "Enter":
                await CommitEditAsync();
                if (!_editing)
                {
                    await MoveSelectionAsync(1, 0, false);
                }

                return;
            case "Tab":
                await CommitEditAsync();
                if (!_editing)
                {
                    await MoveSelectionAsync(0, args.ShiftKey ? -1 : 1, false);
                }

                return;
            case "Escape":
                _editing = false;
                _editError = null;
                _focusCell = true;
                SyncFormulaBar();
                await InvokeAsync(StateHasChanged);
                return;
        }
    }

    private async Task OnEditorBlurAsync(FocusEventArgs args)
    {
        if (_editing)
        {
            await CommitEditAsync();
        }
    }

    private async Task CommitEditAsync()
    {
        if (!_editing)
        {
            return;
        }

        var row = _editRow;
        var column = _editColumn;
        var (value, formula) = ParseInput(_editText);
        var cell = FindCell(row, column);
        var validationError = cell?.Validation?.Validate(value);
        if (validationError is not null)
        {
            _editError = validationError;
            _focusEditor = true;
            await InvokeAsync(StateHasChanged);
            return;
        }

        _editing = false;
        _editError = null;
        await ApplyCellAsync(row, column, value, formula);
        SyncFormulaBar();
        await InvokeAsync(StateHasChanged);
    }

    private async Task OnFormulaBarInput(ChangeEventArgs args)
    {
        _formulaBarText = args.Value?.ToString() ?? string.Empty;
        await Task.CompletedTask;
    }

    private async Task OnFormulaBarKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
        {
            SyncFormulaBar();
            await InvokeAsync(StateHasChanged);
            return;
        }

        if (args.Key is not ("Enter" or "Tab"))
        {
            return;
        }

        if (ReadOnly)
        {
            return;
        }

        var (value, formula) = ParseInput(_formulaBarText);
        var cell = ActiveCellModel;
        var validationError = cell?.Validation?.Validate(value);
        if (validationError is not null)
        {
            _formulaBarText = BuildEditText(cell!);
            await InvokeAsync(StateHasChanged);
            return;
        }

        await ApplyCellAsync(_selection.FocusRow, _selection.FocusColumn, value, formula);
        await MoveSelectionAsync(args.Key == "Tab" ? 0 : 1, args.Key == "Tab" ? (args.ShiftKey ? -1 : 1) : 0, false);
    }

    private async Task ApplyCellAsync(int row, int column, object? value, string? formula)
    {
        var changed = ApplyCell(row, column, value, formula, recordUndo: true);
        if (changed is not null)
        {
            await RaiseChangedAsync(changed);
        }

        SyncFormulaBar();
        await InvokeAsync(StateHasChanged);
    }

    private SpreadsheetCellChanged? ApplyCell(int row, int column, object? value, string? formula, bool recordUndo)
    {
        if (ReadOnly)
        {
            return null;
        }

        var cell = EnsureCell(row, column);
        if (cell.ReadOnly)
        {
            return null;
        }

        var newFormula = string.IsNullOrWhiteSpace(formula) ? null : formula.Trim();
        if (Equals(cell.Value, value) && string.Equals(cell.Formula, newFormula, StringComparison.Ordinal))
        {
            return null;
        }

        var oldValue = cell.Value;
        var oldFormula = cell.Formula;
        cell.Value = value;
        cell.Formula = newFormula;
        _engine?.Invalidate();
        InvalidateCellCaches();
        if (recordUndo)
        {
            PushUndo(new SpreadsheetEdit(_activeSheet, row, column, oldValue, oldFormula, value, newFormula));
        }

        if (row == _selection.FocusRow && column == _selection.FocusColumn)
        {
            _lastValueParameter = GetCellValue(cell);
            Value = _lastValueParameter;
        }

        return new SpreadsheetCellChanged(
            ActiveSheet,
            _activeSheet,
            cell,
            cell.Reference,
            oldValue,
            value,
            oldFormula,
            newFormula);
    }

    private async Task RaiseChangedAsync(SpreadsheetCellChanged changed)
    {
        await Changed.InvokeAsync(changed);
        await CellChanged.InvokeAsync(changed);
        await ValueChanged.InvokeAsync(_lastValueParameter);
    }

    private void PushUndo(SpreadsheetEdit edit)
    {
        _undo.Add(edit);
        if (_undo.Count > UndoLimit)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
    }

    private void ApplyEdit(SpreadsheetEdit edit, bool undo)
    {
        if (edit.SheetIndex < 0 || edit.SheetIndex >= _sheets.Count)
        {
            return;
        }

        _activeSheet = edit.SheetIndex;
        _selection = new SpreadsheetSelection(edit.SheetIndex, edit.Row, edit.Column);
        RememberSelection();
        var cell = EnsureCell(edit.Row, edit.Column);
        cell.Value = undo ? edit.OldValue : edit.NewValue;
        cell.Formula = undo ? edit.OldFormula : edit.NewFormula;
        _engine?.Invalidate();
        InvalidateCellCaches();
        _lastValueParameter = GetCellValue(cell);
        Value = _lastValueParameter;
        SyncFormulaBar();
    }

    private async Task ApplyFormatAsync(Func<SpreadsheetFormat, SpreadsheetFormat> update)
    {
        for (var row = _selection.MinRow; row <= _selection.MaxRow; row++)
        {
            for (var column = _selection.MinColumn; column <= _selection.MaxColumn; column++)
            {
                var cell = EnsureCell(row, column);
                cell.Format = update(cell.Format);
            }
        }

        InvalidateCellCaches();
        await InvokeAsync(StateHasChanged);
    }

    private string BuildSelectionText()
    {
        var builder = new System.Text.StringBuilder();
        for (var row = _selection.MinRow; row <= _selection.MaxRow; row++)
        {
            if (row > _selection.MinRow)
            {
                builder.Append('\n');
            }

            for (var column = _selection.MinColumn; column <= _selection.MaxColumn; column++)
            {
                if (column > _selection.MinColumn)
                {
                    builder.Append('\t');
                }

                var cell = FindCell(row, column);
                if (cell is not null)
                {
                    builder.Append(BuildEditText(cell));
                }
            }
        }

        return builder.ToString();
    }

    private static (object? Value, string? Formula) ParseInput(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.StartsWith('='))
        {
            var formula = trimmed[1..].Trim();
            return (null, formula.Length == 0 ? null : formula);
        }

        if (trimmed.Length == 0)
        {
            return (null, null);
        }

        if (bool.TryParse(trimmed, out var flag))
        {
            return (flag, null);
        }

        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
            double.IsFinite(number))
        {
            return (number, null);
        }

        return (trimmed, null);
    }

    private string BuildEditText(SpreadsheetCell cell) =>
        cell.HasFormula ? "=" + cell.Formula : SpreadsheetFormula.ToText(cell.Value);

    private static string FormatDisplay(object? value, SpreadsheetFormat format)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (SpreadsheetFormula.IsError(value))
        {
            return SpreadsheetFormula.ToText(value);
        }

        if (value is bool flag)
        {
            return flag ? "TRUE" : "FALSE";
        }

        if ((value is double or float or decimal or byte or sbyte or short or ushort or int or uint or long or ulong) &&
            !string.IsNullOrWhiteSpace(format.NumberFormat) &&
            SpreadsheetFormula.TryToNumber(value, out var number))
        {
            try
            {
                return number.ToString(format.NumberFormat, CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                return SpreadsheetFormula.ToText(value);
            }
        }

        return SpreadsheetFormula.ToText(value);
    }

    private object? ActiveCellValue()
    {
        var cell = ActiveCellModel;
        return cell is null ? null : GetCellValue(cell);
    }

    private void SyncFormulaBar()
    {
        if (_editing)
        {
            return;
        }

        var cell = ActiveCellModel;
        _formulaBarText = cell is null ? string.Empty : BuildEditText(cell);
    }

    private const string BaseCellClasses =
        "cn-spreadsheet-cell relative border-e border-b border-border/60 px-2 py-1 text-start align-middle transition-colors motion-reduce:transition-none";

    private const string ReadOnlyCellClasses =
        "cn-spreadsheet-cell relative border-e border-b border-border/60 px-2 py-1 text-start align-middle transition-colors motion-reduce:transition-none text-muted-foreground";

    private const string SelectedCellSuffix = " bg-primary/10";

    private const string ActiveCellSuffix = " bg-primary/15 ring-2 ring-inset ring-ring outline-none";

    private const string DefaultCellTextClasses = "cn-spreadsheet-cell-value block min-h-5 truncate";

    private const string ErrorCellTextClasses = "cn-spreadsheet-cell-value block min-h-5 truncate text-destructive";

    private readonly record struct CellRender(string Display, bool IsError);

    private void InvalidateCellCaches()
    {
        _dataVersion++;
        _cellRenders = null;
        _cellBaseClasses = null;
        _columnWidths = null;
    }

    private string CellReference(int row, int column)
    {
        var rows = RowCount;
        var columns = ColumnCount;
        if (_cellReferenceGrid is null || _referenceRows != rows || _referenceColumns != columns)
        {
            var grid = new string[rows][];
            for (var rowIndex = 0; rowIndex < rows; rowIndex++)
            {
                var references = new string[columns];
                for (var columnIndex = 0; columnIndex < columns; columnIndex++)
                {
                    references[columnIndex] = SpreadsheetReference.ToReference(rowIndex, columnIndex);
                }

                grid[rowIndex] = references;
            }

            _cellReferenceGrid = grid;
            _referenceRows = rows;
            _referenceColumns = columns;
        }

        return _cellReferenceGrid[row][column];
    }

    private string ColumnName(int column)
    {
        var count = ColumnCount;
        if (_columnNames is null || _columnNamesCount != count)
        {
            var names = new string[count];
            for (var index = 0; index < count; index++)
            {
                names[index] = SpreadsheetReference.ToColumnName(index);
            }

            _columnNames = names;
            _columnNamesCount = count;
        }

        return _columnNames[column];
    }

    private string ColumnWidth(int column)
    {
        var count = ColumnCount;
        if (_columnWidths is null
            || _columnWidthsSheet != _activeSheet
            || _columnWidthsVersion != _dataVersion
            || _columnWidths.Length != count)
        {
            var widths = new string[count];
            var sheet = ActiveSheet;
            var fallback = $"{DefaultColumnWidth.ToString(CultureInfo.InvariantCulture)}px";
            for (var index = 0; index < count; index++)
            {
                widths[index] = index < sheet.ColumnWidths.Count && sheet.ColumnWidths[index] > 0
                    ? $"{sheet.ColumnWidths[index].ToString(CultureInfo.InvariantCulture)}px"
                    : fallback;
            }

            _columnWidths = widths;
            _columnWidthsSheet = _activeSheet;
            _columnWidthsVersion = _dataVersion;
        }

        return _columnWidths[column];
    }

    private string BaseClassesFor(int row, int column, SpreadsheetCell cell)
    {
        if (_cellBaseClasses is null || _baseClassesVersion != _dataVersion)
        {
            _cellBaseClasses = new Dictionary<(int Row, int Column), string>();
            _baseClassesVersion = _dataVersion;
        }

        if (_cellBaseClasses.TryGetValue((row, column), out var cached))
        {
            return cached;
        }

        var classes = new System.Text.StringBuilder(BaseCellClasses);
        if (cell.Format.Bold == true)
        {
            classes.Append(" font-semibold");
        }

        classes.Append(cell.Format.Alignment switch
        {
            SpreadsheetAlignment.Center => " text-center",
            SpreadsheetAlignment.Right => " text-right",
            SpreadsheetAlignment.Left => " text-left",
            _ => " text-left",
        });
        if (ReadOnly || cell.ReadOnly)
        {
            classes.Append(" text-muted-foreground");
        }

        var value = classes.ToString();
        _cellBaseClasses[(row, column)] = value;
        return value;
    }

    private string CellClasses(int row, int column, SpreadsheetCell? cell)
    {
        var selected = _selection.Contains(row, column);
        var active = row == _selection.FocusRow && column == _selection.FocusColumn;
        var baseClasses = cell is null
            ? ReadOnly ? ReadOnlyCellClasses : BaseCellClasses
            : BaseClassesFor(row, column, cell);
        if (!selected && !active)
        {
            return baseClasses;
        }

        if (selected && active)
        {
            return string.Concat(baseClasses, SelectedCellSuffix, ActiveCellSuffix);
        }

        return string.Concat(baseClasses, selected ? SelectedCellSuffix : ActiveCellSuffix);
    }

    private string? CellStyle(SpreadsheetCell? cell) =>
        string.IsNullOrWhiteSpace(cell?.Format.Background)
            ? null
            : $"background: {cell.Format.Background}";

    private CellRender GetCellRender(int row, int column, SpreadsheetCell cell)
    {
        if (_cellRenders is null || _renderCacheVersion != _dataVersion)
        {
            _cellRenders = new Dictionary<(int Row, int Column), CellRender>();
            _renderCacheVersion = _dataVersion;
        }

        if (_cellRenders.TryGetValue((row, column), out var cached))
        {
            return cached;
        }

        var value = GetCellValue(cell);
        var render = new CellRender(FormatDisplay(value, cell.Format), SpreadsheetFormula.IsError(value));
        _cellRenders[(row, column)] = render;
        return render;
    }

    private static string CellTextClasses(bool isError) =>
        isError ? ErrorCellTextClasses : DefaultCellTextClasses;

    private Func<MouseEventArgs, Task> CellClickHandler(int row, int column) =>
        _cellClickHandlers.ForAsync((row, column), _cellClickDelegate ??= HandleCellClickAsync);

    private Task HandleCellClickAsync((int Row, int Column) cell, MouseEventArgs args) =>
        OnCellClickAsync(cell.Row, cell.Column, args);

    private Func<MouseEventArgs, Task> CellDoubleClickHandler(int row, int column) =>
        _cellDoubleClickHandlers.ForAsync((row, column), _cellDoubleClickDelegate ??= HandleCellDoubleClickAsync);

    private Task HandleCellDoubleClickAsync((int Row, int Column) cell, MouseEventArgs args) =>
        OnCellDoubleClickAsync(cell.Row, cell.Column, args);

    private Func<KeyboardEventArgs, Task> CellKeyDownHandler(int row, int column) =>
        _cellKeyDownHandlers.ForAsync((row, column), _cellKeyDownDelegate ??= HandleCellKeyDownAsync);

    private Task HandleCellKeyDownAsync((int Row, int Column) cell, KeyboardEventArgs args) =>
        OnCellKeyDownAsync(cell.Row, cell.Column, args);

    private string ToolbarButtonClasses =>
        "cn-spreadsheet-toolbar-button inline-flex size-7 items-center justify-center rounded-sm border border-transparent text-sm text-muted-foreground transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-40 motion-reduce:transition-none";

    private string SheetTabClasses(int index) =>
        Cx(
            "cn-spreadsheet-sheet-tab rounded-t-sm border border-b-0 border-border px-3 py-1 text-xs text-muted-foreground transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring motion-reduce:transition-none",
            index == _activeSheet ? "bg-muted font-medium text-foreground" : "bg-background")!;

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    private sealed record SpreadsheetEdit(
        int SheetIndex,
        int Row,
        int Column,
        object? OldValue,
        string? OldFormula,
        object? NewValue,
        string? NewFormula);
}

/// <summary>Evaluates formula cells for one worksheet and caches the results.</summary>
internal sealed class SpreadsheetFormulaEngine
{
    private readonly Func<SpreadsheetSheet> _sheet;
    private readonly Func<int> _rowCount;
    private readonly Func<int> _columnCount;
    private readonly Dictionary<(int Row, int Column), object?> _cache = [];
    private readonly HashSet<(int Row, int Column)> _visiting = [];
    private readonly FormulaEvaluator _evaluator;

    public SpreadsheetFormulaEngine(
        Func<SpreadsheetSheet> sheet,
        Func<int> rowCount,
        Func<int> columnCount)
    {
        _sheet = sheet;
        _rowCount = rowCount;
        _columnCount = columnCount;
        _evaluator = new FormulaEvaluator(GetValue);
    }

    public object? GetValue(int row, int column)
    {
        if (row < 0 || column < 0 || row >= _rowCount() || column >= _columnCount())
        {
            return SpreadsheetErrors.Reference;
        }

        var key = (row, column);
        if (_cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var cell = _sheet().Find(row, column);
        if (cell is null || !cell.HasFormula)
        {
            return cell?.Value;
        }

        if (!_visiting.Add(key))
        {
            return SpreadsheetErrors.Reference;
        }

        try
        {
            var result = _evaluator.Evaluate(cell.Formula);
            _cache[key] = result;
            return result;
        }
        finally
        {
            _visiting.Remove(key);
        }
    }

    public void Invalidate() => _cache.Clear();
}
