using System.Globalization;
using System.Text;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The RFC 4180 CSV half of <see cref="Spreadsheet"/>.</summary>
/// <remarks>
/// CSV is sheet-scoped: <see cref="ExportCsvAsync"/> writes the used range of one tab and
/// <see cref="ImportCsvAsync(string, int?, CancellationToken)"/> replaces that tab. Quoted fields, doubled quotes and embedded line
/// breaks are supported. Numbers and <c>TRUE</c>/<c>FALSE</c> are converted on import; everything
/// else is text. Formula cells export their computed display value, which is what a CSV consumer
/// expects.
/// </remarks>
public partial class Spreadsheet
{
    /// <summary>Exports one worksheet as RFC 4180 CSV text.</summary>
    /// <param name="sheetIndex">The zero-based tab index; <see langword="null"/> uses the active tab.</param>
    /// <param name="cancellationToken">Cancels the conversion.</param>
    /// <returns>The CSV document, or an empty string for an empty sheet.</returns>
    public async Task<string> ExportCsvAsync(int? sheetIndex = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Yield();
        _engine?.Invalidate();
        var sheet = SheetAt(sheetIndex);
        var rows = sheet.UsedRowCount;
        var columns = sheet.UsedColumnCount;
        if (rows == 0 || columns == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (var row = 0; row < rows; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var column = 0; column < columns; column++)
            {
                if (column > 0)
                {
                    builder.Append(',');
                }

                var cell = sheet.Find(row, column);
                AppendCsvField(builder, cell is null ? string.Empty : GetDisplayValue(cell));
            }

            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    /// <summary>Replaces one worksheet with the content of an RFC 4180 CSV document.</summary>
    /// <param name="csv">The CSV text.</param>
    /// <param name="sheetIndex">The zero-based tab index; <see langword="null"/> uses the active tab.</param>
    /// <param name="cancellationToken">Cancels the import.</param>
    public Task ImportCsvAsync(
        string csv,
        int? sheetIndex = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(csv);
        cancellationToken.ThrowIfCancellationRequested();
        ApplyCsv(csv, SheetAt(sheetIndex));
        return Task.CompletedTask;
    }

    /// <summary>Reads UTF-8 CSV from a stream and replaces one worksheet.</summary>
    /// <param name="stream">The source stream; it is left open.</param>
    /// <param name="sheetIndex">The zero-based tab index; <see langword="null"/> uses the active tab.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async Task ImportCsvAsync(
        Stream stream,
        int? sheetIndex = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var csv = await reader.ReadToEndAsync(cancellationToken);
        await ImportCsvAsync(csv, sheetIndex, cancellationToken);
    }

    private void ApplyCsv(string csv, SpreadsheetSheet sheet)
    {
        var rows = ParseCsv(csv);
        sheet.Clear();
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var values = rows[rowIndex];
            var row = sheet.EnsureRow(rowIndex);
            for (var column = 0; column < values.Count; column++)
            {
                row.EnsureCell(column).Value = ParseCsvValue(values[column]);
            }
        }

        sheet.Normalize();
        _engine?.Invalidate();
        InvalidateCellCaches();
        _cellReferences.Clear();
        _undo.Clear();
        _redo.Clear();
        _editing = false;
        _lastValueParameter = ReferenceEquals(sheet, ActiveSheet) ? ActiveCellValue() : _lastValueParameter;
        Value = _lastValueParameter;
        SyncFormulaBar();
        StateHasChanged();
    }

    private static object? ParseCsvValue(string value)
    {
        if (value.Length == 0)
        {
            return null;
        }

        if (string.Equals(value, "TRUE", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(value, "FALSE", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
               double.IsFinite(number)
            ? number
            : value;
    }

    private static void AppendCsvField(StringBuilder builder, string value)
    {
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            builder.Append(value);
            return;
        }

        builder.Append('"');
        foreach (var character in value)
        {
            if (character == '"')
            {
                builder.Append('"');
            }

            builder.Append(character);
        }

        builder.Append('"');
    }

    private static List<List<string>> ParseCsv(string csv)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var index = 0;
        while (index < csv.Length)
        {
            var character = csv[index];
            if (quoted)
            {
                if (character == '"')
                {
                    if (index + 1 < csv.Length && csv[index + 1] == '"')
                    {
                        field.Append('"');
                        index += 2;
                        continue;
                    }

                    quoted = false;
                    index++;
                    continue;
                }

                field.Append(character);
                index++;
                continue;
            }

            switch (character)
            {
                case '"' when field.Length == 0:
                    quoted = true;
                    index++;
                    continue;
                case ',':
                    row.Add(field.ToString());
                    field.Clear();
                    index++;
                    continue;
                case '\r':
                    if (index + 1 < csv.Length && csv[index + 1] == '\n')
                    {
                        index++;
                    }

                    row.Add(field.ToString());
                    field.Clear();
                    rows.Add(row);
                    row = [];
                    index++;
                    continue;
                case '\n':
                    row.Add(field.ToString());
                    field.Clear();
                    rows.Add(row);
                    row = [];
                    index++;
                    continue;
                default:
                    field.Append(character);
                    index++;
                    continue;
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        // A trailing line break is not an extra empty record; a deliberately blank last line is.
        if (rows.Count > 0 && rows[^1].Count == 1 && rows[^1][0].Length == 0 &&
            csv.EndsWith('\n'))
        {
            rows.RemoveAt(rows.Count - 1);
        }

        return rows;
    }

    private SpreadsheetSheet SheetAt(int? sheetIndex)
    {
        var index = sheetIndex ?? _activeSheet;
        if (index < 0 || index >= _sheets.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sheetIndex), index, "The worksheet index is outside the workbook.");
        }

        return _sheets[index];
    }
}
