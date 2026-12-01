using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The formula errors the compact spreadsheet engine reports. The strings are the Excel spellings,
/// so a value copied out of the grid or written into a CSV/XLSX file round-trips unchanged.
/// </summary>
public static class SpreadsheetErrors
{
    /// <summary>Division by zero (<c>#DIV/0!</c>).</summary>
    public const string DivideByZero = "#DIV/0!";

    /// <summary>An invalid, out-of-range or circular reference (<c>#REF!</c>).</summary>
    public const string Reference = "#REF!";

    /// <summary>A value of the wrong type (<c>#VALUE!</c>).</summary>
    public const string Value = "#VALUE!";

    /// <summary>An unknown function or name (<c>#NAME?</c>).</summary>
    public const string Name = "#NAME?";

    /// <summary>No value is available (<c>#N/A</c>).</summary>
    public const string NotAvailable = "#N/A";
}

/// <summary>Horizontal alignment of a cell.</summary>
public enum SpreadsheetAlignment
{
    /// <summary>Use the browser's default (numbers right, text left).</summary>
    Default,

    /// <summary>Align the content to the left.</summary>
    Left,

    /// <summary>Centre the content.</summary>
    Center,

    /// <summary>Align the content to the right.</summary>
    Right,
}

/// <summary>The optional formatting of a <see cref="SpreadsheetCell"/>.</summary>
/// <remarks>
/// Formatting is deliberately a small immutable record: the UI toolbar toggles bold and alignment,
/// and <see cref="NumberFormat"/> accepts any .NET numeric format string (<c>N2</c>, <c>0.00</c>,
/// <c>P0</c>, …). The compact port does not export styles to XLSX.
/// </remarks>
public sealed record SpreadsheetFormat
{
    /// <summary>The unformatted value.</summary>
    public static SpreadsheetFormat Default { get; } = new();

    /// <summary>Renders the cell in a bold font.</summary>
    public bool Bold { get; init; }

    /// <summary>Horizontal alignment.</summary>
    public SpreadsheetAlignment Alignment { get; init; }

    /// <summary>A .NET numeric format string, applied to numbers only.</summary>
    public string? NumberFormat { get; init; }

    /// <summary>An optional CSS colour used as the cell background.</summary>
    public string? Background { get; init; }
}

/// <summary>An optional constraint applied to a cell before an edit is committed.</summary>
/// <remarks>
/// A validation failure keeps the cell editor open and marks the input as invalid; the value is not
/// written and no <c>Changed</c> event is raised.
/// </remarks>
public sealed class SpreadsheetValidation
{
    /// <summary>Rejects <see langword="null"/>, empty strings and whitespace-only strings.</summary>
    public bool Required { get; init; }

    /// <summary>The smallest accepted numeric value.</summary>
    public double? Minimum { get; init; }

    /// <summary>The largest accepted numeric value.</summary>
    public double? Maximum { get; init; }

    /// <summary>The message shown when validation fails; a built-in message is used when omitted.</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>Validates a parsed value.</summary>
    /// <param name="value">The value that is about to be written.</param>
    /// <returns><see langword="null"/> when valid; otherwise the message to show.</returns>
    public string? Validate(object? value)
    {
        var empty = value is null || (value is string text && string.IsNullOrWhiteSpace(text));
        if (Required && empty)
        {
            return ErrorMessage ?? "A value is required.";
        }

        if (empty || (Minimum is null && Maximum is null))
        {
            return null;
        }

        if (!TryNumber(value, out var number))
        {
            return ErrorMessage ?? "A number is required.";
        }

        if (Minimum is { } minimum && number < minimum)
        {
            return ErrorMessage ?? $"The value must be at least {minimum.ToString(CultureInfo.InvariantCulture)}.";
        }

        if (Maximum is { } maximum && number > maximum)
        {
            return ErrorMessage ?? $"The value must be at most {maximum.ToString(CultureInfo.InvariantCulture)}.";
        }

        return null;
    }

    private static bool TryNumber(object? value, out double number)
    {
        switch (value)
        {
            case double doubleValue:
                number = doubleValue;
                return double.IsFinite(doubleValue);
            case float floatValue:
                number = floatValue;
                return float.IsFinite(floatValue);
            case decimal decimalValue:
                number = (double)decimalValue;
                return true;
            case byte or sbyte or short or ushort or int or uint or long or ulong:
                number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return true;
            case string text when double.TryParse(
                text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsed):
                number = parsed;
                return true;
            default:
                number = 0;
                return false;
        }
    }
}

/// <summary>One cell of a <see cref="SpreadsheetSheet"/>.</summary>
/// <remarks>
/// <see cref="Formula"/> stores the expression <em>without</em> the leading <c>=</c>; the editor and
/// the formula bar add it back. A cell with both a formula and a value keeps the value as the last
/// cached result, but the formula always wins when the grid renders or exports.
/// </remarks>
public sealed class SpreadsheetCell
{
    /// <summary>Creates an empty cell at <c>A1</c>; the owning row/sheet assigns the real position.</summary>
    public SpreadsheetCell()
    {
    }

    /// <summary>Creates a cell with a literal value at <c>A1</c>.</summary>
    /// <param name="value">The initial value.</param>
    public SpreadsheetCell(object? value) => Value = value;

    internal SpreadsheetCell(int row, int column, object? value = null)
    {
        Row = row;
        Column = column;
        Value = value;
    }

    /// <summary>The zero-based row index.</summary>
    public int Row { get; internal set; }

    /// <summary>The zero-based column index.</summary>
    public int Column { get; internal set; }

    /// <summary>The A1 reference derived from <see cref="Row"/> and <see cref="Column"/>.</summary>
    public string Reference => SpreadsheetReference.ToReference(Row, Column);

    /// <summary>The literal value, or the last known result of <see cref="Formula"/>.</summary>
    public object? Value { get; set; }

    /// <summary>The formula text without the leading <c>=</c>; <see langword="null"/> for a literal cell.</summary>
    public string? Formula { get; set; }

    /// <summary>Bold/alignment/number formatting.</summary>
    public SpreadsheetFormat Format { get; set; } = SpreadsheetFormat.Default;

    /// <summary>Prevents editing this cell even when the component is editable.</summary>
    public bool ReadOnly { get; set; }

    /// <summary>An optional value constraint checked before a commit.</summary>
    public SpreadsheetValidation? Validation { get; set; }

    /// <summary>Whether the cell carries a formula.</summary>
    public bool HasFormula => !string.IsNullOrWhiteSpace(Formula);
}

/// <summary>One row of a <see cref="SpreadsheetSheet"/>.</summary>
public sealed class SpreadsheetRow
{
    private readonly List<SpreadsheetCell> _cells = [];

    /// <summary>Creates an empty row; the owning sheet assigns the real index.</summary>
    public SpreadsheetRow()
    {
    }

    /// <summary>Creates a row from literal values, one per column.</summary>
    /// <param name="values">The cell values in column order.</param>
    public SpreadsheetRow(params object?[] values)
    {
        for (var column = 0; column < values.Length; column++)
        {
            _cells.Add(new SpreadsheetCell(Index, column, values[column]));
        }
    }

    internal SpreadsheetRow(int index) => Index = index;

    /// <summary>The zero-based row index.</summary>
    public int Index { get; internal set; }

    /// <summary>The cells in column order; a missing cell is an empty cell.</summary>
    public IReadOnlyList<SpreadsheetCell> Cells => _cells;

    /// <summary>Gets or creates the cell at <paramref name="column"/>.</summary>
    /// <param name="column">The zero-based column index.</param>
    public SpreadsheetCell this[int column]
    {
        get => EnsureCell(column);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            var cell = EnsureCell(column);
            cell.Value = value.Value;
            cell.Formula = value.Formula;
            cell.Format = value.Format;
            cell.ReadOnly = value.ReadOnly;
            cell.Validation = value.Validation;
        }
    }

    internal SpreadsheetCell? Find(int column) =>
        column >= 0 && column < _cells.Count ? _cells[column] : null;

    internal SpreadsheetCell EnsureCell(int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        while (_cells.Count <= column)
        {
            _cells.Add(new SpreadsheetCell(Index, _cells.Count));
        }

        var cell = _cells[column];
        cell.Row = Index;
        return cell;
    }

    internal void ClearCells() => _cells.Clear();
}

/// <summary>A worksheet: a named rectangular grid of <see cref="SpreadsheetRow"/> values.</summary>
/// <remarks>
/// A sheet is the data contract of <see cref="Spreadsheet"/>. The component adopts the rows and
/// cells by reference, so an editor can mutate the same objects and read the changes back. A missing
/// cell is rendered as empty and is created on the first edit.
/// </remarks>
public sealed class SpreadsheetSheet
{
    private readonly List<SpreadsheetRow> _rows = [];

    /// <summary>Creates an empty sheet named <c>Sheet1</c>.</summary>
    public SpreadsheetSheet()
        : this("Sheet1")
    {
    }

    /// <summary>Creates an empty sheet with a name.</summary>
    /// <param name="name">The tab name; it is normalised to a valid XLSX sheet name on export.</param>
    public SpreadsheetSheet(string name) => Name = string.IsNullOrWhiteSpace(name) ? "Sheet1" : name;

    /// <summary>Creates a sheet from existing rows.</summary>
    /// <param name="name">The tab name.</param>
    /// <param name="rows">The rows, in display order.</param>
    public SpreadsheetSheet(string name, IReadOnlyList<SpreadsheetRow> rows)
        : this(name)
    {
        _rows.AddRange(rows);
        Normalize();
    }

    /// <summary>The worksheet/tab name.</summary>
    public string Name { get; set; }

    /// <summary>The rows in display order.</summary>
    public IReadOnlyList<SpreadsheetRow> Rows => _rows;

    /// <summary>Optional column widths in CSS pixels; a missing entry uses the default width.</summary>
    public IReadOnlyList<double> ColumnWidths { get; set; } = [];

    /// <summary>The number of frozen data rows below the sticky column header; UI metadata only.</summary>
    public int FrozenRows { get; set; } = 1;

    /// <summary>The number of frozen data columns after the sticky row header; UI metadata only.</summary>
    public int FrozenColumns { get; set; } = 1;

    /// <summary>Creates a sheet from a rectangular set of literal values.</summary>
    /// <param name="name">The tab name.</param>
    /// <param name="rows">The values, one array per row.</param>
    /// <returns>The populated sheet.</returns>
    public static SpreadsheetSheet FromValues(string name, params object?[][] rows) =>
        FromValues(name, (IEnumerable<IEnumerable<object?>>)rows);

    /// <summary>Creates a sheet from a sequence of rows of literal values.</summary>
    /// <param name="name">The tab name.</param>
    /// <param name="rows">The values, one sequence per row.</param>
    /// <returns>The populated sheet.</returns>
    public static SpreadsheetSheet FromValues(string name, IEnumerable<IEnumerable<object?>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var sheet = new SpreadsheetSheet(name);
        var rowIndex = 0;
        foreach (var values in rows)
        {
            var row = new SpreadsheetRow(rowIndex);
            var column = 0;
            foreach (var value in values)
            {
                row.EnsureCell(column++).Value = value;
            }

            sheet._rows.Add(row);
            rowIndex++;
        }

        return sheet;
    }

    /// <summary>Gets the cell at the given position, or <see langword="null"/> when it has not been created.</summary>
    /// <param name="row">The zero-based row index.</param>
    /// <param name="column">The zero-based column index.</param>
    public SpreadsheetCell? Find(int row, int column)
    {
        if (row < 0 || row >= _rows.Count)
        {
            return null;
        }

        return _rows[row].Find(column);
    }

    /// <summary>Gets or creates the cell at the given position.</summary>
    /// <param name="row">The zero-based row index.</param>
    /// <param name="column">The zero-based column index.</param>
    public SpreadsheetCell EnsureCell(int row, int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        while (_rows.Count <= row)
        {
            _rows.Add(new SpreadsheetRow(_rows.Count));
        }

        var rowModel = _rows[row];
        rowModel.Index = row;
        return rowModel.EnsureCell(column);
    }

    /// <summary>Creates the row if it does not exist and returns it.</summary>
    /// <param name="row">The zero-based row index.</param>
    public SpreadsheetRow EnsureRow(int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        while (_rows.Count <= row)
        {
            _rows.Add(new SpreadsheetRow(_rows.Count));
        }

        var rowModel = _rows[row];
        rowModel.Index = row;
        return rowModel;
    }

    /// <summary>The number of rows that contain at least one non-empty cell.</summary>
    public int UsedRowCount
    {
        get
        {
            for (var row = _rows.Count - 1; row >= 0; row--)
            {
                if (RowHasValue(_rows[row]))
                {
                    return row + 1;
                }
            }

            return 0;
        }
    }

    /// <summary>The number of columns that contain at least one non-empty cell.</summary>
    public int UsedColumnCount
    {
        get
        {
            var used = 0;
            foreach (var row in _rows)
            {
                for (var column = row.Cells.Count - 1; column >= used; column--)
                {
                    if (CellHasValue(row.Cells[column]))
                    {
                        used = column + 1;
                        break;
                    }
                }
            }

            return used;
        }
    }

    internal void Clear()
    {
        _rows.Clear();
    }

    internal void Normalize()
    {
        for (var rowIndex = 0; rowIndex < _rows.Count; rowIndex++)
        {
            var row = _rows[rowIndex];
            row.Index = rowIndex;
            for (var column = 0; column < row.Cells.Count; column++)
            {
                row.Cells[column].Row = rowIndex;
                row.Cells[column].Column = column;
            }
        }
    }

    private static bool RowHasValue(SpreadsheetRow row)
    {
        foreach (var cell in row.Cells)
        {
            if (CellHasValue(cell))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CellHasValue(SpreadsheetCell cell) =>
        cell.HasFormula || cell.Value is not null && !(cell.Value is string text && text.Length == 0);
}

/// <summary>An A1 reference helper shared by the grid, the formula engine and the file formats.</summary>
public static class SpreadsheetReference
{
    /// <summary>Converts zero-based indices to an A1 reference (for example <c>0, 1</c> → <c>B1</c>).</summary>
    /// <param name="row">The zero-based row.</param>
    /// <param name="column">The zero-based column.</param>
    public static string ToReference(int row, int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        return ToColumnName(column) + (row + 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Converts a zero-based column index to its letters (<c>0</c> → <c>A</c>).</summary>
    /// <param name="column">The zero-based column.</param>
    public static string ToColumnName(int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        Span<char> buffer = stackalloc char[8];
        var position = buffer.Length;
        var value = column + 1;
        while (value > 0)
        {
            value--;
            buffer[--position] = (char)('A' + (value % 26));
            value /= 26;
        }

        return new string(buffer[position..]);
    }

    /// <summary>Parses an A1 reference, accepting optional <c>$</c> markers.</summary>
    /// <param name="reference">The text to parse, for example <c>$B$3</c>.</param>
    /// <param name="row">The zero-based row on success; otherwise <c>-1</c>.</param>
    /// <param name="column">The zero-based column on success; otherwise <c>-1</c>.</param>
    /// <returns><see langword="true"/> when the text is a valid reference.</returns>
    public static bool TryParse(string? reference, out int row, out int column)
    {
        row = -1;
        column = -1;
        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        var text = reference.Trim();
        var index = 0;
        if (text[index] == '$')
        {
            index++;
        }

        var lettersStart = index;
        var columnValue = 0;
        while (index < text.Length && char.IsAsciiLetter(text[index]))
        {
            var letter = char.ToUpperInvariant(text[index]);
            columnValue = (columnValue * 26) + (letter - 'A' + 1);
            index++;
        }

        if (index == lettersStart || columnValue <= 0)
        {
            return false;
        }

        if (index < text.Length && text[index] == '$')
        {
            index++;
        }

        var digitsStart = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        if (index == digitsStart || index != text.Length)
        {
            return false;
        }

        if (!int.TryParse(
            text.AsSpan(digitsStart, index - digitsStart),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var rowNumber) ||
            rowNumber <= 0)
        {
            return false;
        }

        row = rowNumber - 1;
        column = columnValue - 1;
        return true;
    }
}

/// <summary>A rectangular selection inside one worksheet.</summary>
/// <remarks>
/// <see cref="FocusRow"/> / <see cref="FocusColumn"/> identify the active cell (the one the formula
/// bar edits); the anchor is the corner a Shift-click or Shift-arrow started from.
/// </remarks>
public readonly record struct SpreadsheetSelection
{
    /// <summary>Creates a single-cell selection.</summary>
    /// <param name="sheet">The zero-based sheet index.</param>
    /// <param name="row">The zero-based row.</param>
    /// <param name="column">The zero-based column.</param>
    public SpreadsheetSelection(int sheet, int row, int column)
        : this(sheet, row, column, row, column)
    {
    }

    /// <summary>Creates a range selection.</summary>
    /// <param name="sheet">The zero-based sheet index.</param>
    /// <param name="anchorRow">The anchor row.</param>
    /// <param name="anchorColumn">The anchor column.</param>
    /// <param name="focusRow">The active row.</param>
    /// <param name="focusColumn">The active column.</param>
    public SpreadsheetSelection(int sheet, int anchorRow, int anchorColumn, int focusRow, int focusColumn)
    {
        Sheet = Math.Max(0, sheet);
        AnchorRow = Math.Max(0, anchorRow);
        AnchorColumn = Math.Max(0, anchorColumn);
        FocusRow = Math.Max(0, focusRow);
        FocusColumn = Math.Max(0, focusColumn);
    }

    /// <summary>The zero-based sheet index.</summary>
    public int Sheet { get; init; }

    /// <summary>The row the selection was started from.</summary>
    public int AnchorRow { get; init; }

    /// <summary>The column the selection was started from.</summary>
    public int AnchorColumn { get; init; }

    /// <summary>The active row.</summary>
    public int FocusRow { get; init; }

    /// <summary>The active column.</summary>
    public int FocusColumn { get; init; }

    /// <summary>The smallest selected row.</summary>
    public int MinRow => Math.Min(AnchorRow, FocusRow);

    /// <summary>The largest selected row.</summary>
    public int MaxRow => Math.Max(AnchorRow, FocusRow);

    /// <summary>The smallest selected column.</summary>
    public int MinColumn => Math.Min(AnchorColumn, FocusColumn);

    /// <summary>The largest selected column.</summary>
    public int MaxColumn => Math.Max(AnchorColumn, FocusColumn);

    /// <summary>The number of selected rows.</summary>
    public int RowCount => MaxRow - MinRow + 1;

    /// <summary>The number of selected columns.</summary>
    public int ColumnCount => MaxColumn - MinColumn + 1;

    /// <summary>The A1 reference of the active cell.</summary>
    public string ActiveReference => SpreadsheetReference.ToReference(FocusRow, FocusColumn);

    /// <summary>The A1 reference of the anchor cell.</summary>
    public string AnchorReference => SpreadsheetReference.ToReference(AnchorRow, AnchorColumn);

    /// <summary>A cell reference for a single cell, or an <c>A1:B3</c> range for a block.</summary>
    public string Reference => RowCount == 1 && ColumnCount == 1
        ? ActiveReference
        : $"{SpreadsheetReference.ToReference(MinRow, MinColumn)}:{SpreadsheetReference.ToReference(MaxRow, MaxColumn)}";

    /// <summary>Whether the given cell is inside the selected rectangle on the active sheet.</summary>
    /// <param name="row">The zero-based row.</param>
    /// <param name="column">The zero-based column.</param>
    public bool Contains(int row, int column) =>
        row >= MinRow && row <= MaxRow && column >= MinColumn && column <= MaxColumn;

    /// <summary>Creates a single-cell selection at <paramref name="reference"/>.</summary>
    /// <param name="reference">An A1 reference.</param>
    /// <param name="sheet">The zero-based sheet index.</param>
    /// <param name="selection">The resulting selection.</param>
    /// <returns><see langword="false"/> when the reference is invalid.</returns>
    public static bool TryParse(string? reference, int sheet, out SpreadsheetSelection selection)
    {
        if (SpreadsheetReference.TryParse(reference, out var row, out var column))
        {
            selection = new SpreadsheetSelection(sheet, row, column);
            return true;
        }

        selection = default;
        return false;
    }
}

/// <summary>Reported after a cell value or formula changes.</summary>
/// <param name="Sheet">The worksheet that owns the cell.</param>
/// <param name="SheetIndex">The zero-based index of that worksheet.</param>
/// <param name="Cell">The edited cell.</param>
/// <param name="Reference">Its A1 reference.</param>
/// <param name="OldValue">The previous literal value.</param>
/// <param name="NewValue">The new literal value.</param>
/// <param name="OldFormula">The previous formula (without <c>=</c>).</param>
/// <param name="NewFormula">The new formula (without <c>=</c>).</param>
public sealed record SpreadsheetCellChanged(
    SpreadsheetSheet Sheet,
    int SheetIndex,
    SpreadsheetCell Cell,
    string Reference,
    object? OldValue,
    object? NewValue,
    string? OldFormula,
    string? NewFormula);
