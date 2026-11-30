namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Which rows a <c>DataTable&lt;TItem&gt;</c> export includes.</summary>
public enum DataTableExportScope
{
    /// <summary>
    /// The rows of the current page only. In <c>LoadData</c> mode this is the page the consumer
    /// supplied; the table cannot ask for another one during an export.
    /// </summary>
    Page,

    /// <summary>
    /// Every filtered and sorted row, not just the current page. In <c>LoadData</c> mode the table
    /// only has the page it was given, so "all" means exactly the supplied <c>Items</c>: the
    /// consumer owns the server data set.
    /// </summary>
    All,
}

/// <summary>The file format an export produces.</summary>
public enum DataTableExportFormat
{
    /// <summary>RFC 4180 comma-separated values, returned as text.</summary>
    Csv,

    /// <summary>A SpreadsheetML (Office Open XML, <c>.xlsx</c>) workbook, returned as bytes.</summary>
    Excel,
}

/// <summary>The step an export is currently performing, reported through <c>ExportProgress</c>.</summary>
public enum DataTableExportPhase
{
    /// <summary>The next page/chunk of rows is about to be converted.</summary>
    Page,

    /// <summary>Rows are being converted; <c>Current</c> counts converted rows.</summary>
    Row,

    /// <summary>The file content has been produced.</summary>
    Completed,
}

/// <summary>
/// Options for <c>DataTable&lt;TItem&gt;.ExportToCsvAsync</c> and
/// <c>ExportToExcelAsync</c>. Both methods return the file content; the consumer decides how to
/// save or stream it (a Blazor page typically hands the bytes/string to a JS download helper or a
/// controller route).
/// </summary>
public sealed class DataTableExportOptions
{
    /// <summary>The MIME type of a CSV export.</summary>
    public const string CsvContentType = "text/csv; charset=utf-8";

    /// <summary>The MIME type of an <c>.xlsx</c> export.</summary>
    public const string ExcelContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>Which rows to export. Defaults to <see cref="DataTableExportScope.All"/>.</summary>
    public DataTableExportScope Scope { get; init; } = DataTableExportScope.All;

    /// <summary>
    /// Suggested file name for the consumer's download link. The table never writes a file, so the
    /// value is informational only. When omitted the docs use <c>data-table.csv</c>/<c>.xlsx</c>.
    /// </summary>
    public string? FileName { get; init; }

    /// <summary>Whether the first CSV/Excel row carries the column headers. Defaults to <c>true</c>.</summary>
    public bool IncludeHeaders { get; init; } = true;

    /// <summary>
    /// CSV field delimiter. Defaults to a comma (RFC 4180). A field that contains the delimiter, a
    /// double quote, CR or LF is quoted and its quotes are doubled.
    /// </summary>
    public char Delimiter { get; init; } = ',';

    /// <summary>Worksheet name of the Excel export. Defaults to <c>Data</c>.</summary>
    public string SheetName { get; init; } = "Data";
}

/// <summary>
/// One progress notification of <c>DataTable&lt;TItem&gt;.ExportProgress</c>. The table reports the
/// page phase once per page/chunk, the row phase periodically while it converts cells, and a final
/// <see cref="DataTableExportPhase.Completed"/> event.
/// </summary>
/// <param name="Phase">The export step that just started or finished.</param>
/// <param name="Current">
/// Completed pages for <see cref="DataTableExportPhase.Page"/> (1-based), converted rows for
/// <see cref="DataTableExportPhase.Row"/>, and the total row count when the export completes.
/// </param>
/// <param name="Total">
/// Total pages for the page phase, total rows for the row phase, and the total row count for the
/// completion event.
/// </param>
/// <param name="Scope">The scope the export was requested with.</param>
/// <param name="Format">The produced file format.</param>
public sealed record DataTableExportProgress(
    DataTableExportPhase Phase,
    int Current,
    int Total,
    DataTableExportScope Scope,
    DataTableExportFormat Format)
{
    /// <summary>The fraction completed, from 0 to 1 (1 when <see cref="Total"/> is zero).</summary>
    public double Fraction => Total <= 0 ? 1d : Math.Clamp(Current / (double)Total, 0d, 1d);
}
