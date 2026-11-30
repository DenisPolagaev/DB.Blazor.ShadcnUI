using System.Globalization;
using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The export half of <see cref="DataTable{TItem}"/>: RFC 4180 CSV and an Office Open XML
/// (<c>.xlsx</c>) workbook, both produced without a NuGet package.
/// </summary>
/// <remarks>
/// <para>
/// Both methods return the file content instead of writing a file or starting a browser download:
/// the consumer owns the transport (a controller route, a JS download helper, a data URI in the
/// docs). The library also has no way to read a cell back from its <c>RenderFragment</c>, so the
/// value comes from <see cref="DataTableColumn{TItem}.ExportValue"/> and, when that is not set,
/// from <see cref="DataTableColumn{TItem}.SortKey"/>, <see cref="DataTableColumn{TItem}.SearchText"/>
/// or <see cref="DataTableColumn{TItem}.FilterText"/>. A column with only a <c>Cell</c> template
/// exports an empty value unless it also declares one of those accessors. The header row uses
/// <see cref="DataTableColumn{TItem}.Header"/>; <c>HeaderTemplate</c> is a render fragment and is
/// not read.
/// </para>
/// <para>
/// The workbook is a real ZIP package (<c>[Content_Types].xml</c>, <c>_rels/.rels</c>,
/// <c>xl/workbook.xml</c>, <c>xl/_rels/workbook.xml.rels</c>, <c>xl/worksheets/sheet1.xml</c>) with
/// inline strings and typed numeric/boolean cells, so Excel, LibreOffice and an
/// <see cref="ZipArchive"/>-based reader can open it. It is not SpreadsheetML 2003 (<c>.xls</c>),
/// which would need the legacy MIME type and no ZIP container.
/// </para>
/// <para>
/// In <c>LoadData</c> mode the table never re-queries the server. <see cref="DataTableExportScope.Page"/>
/// exports the supplied page and <see cref="DataTableExportScope.All"/> exports exactly the supplied
/// <see cref="Items"/>; the consumer is responsible for fetching the full server data set.
/// </para>
/// </remarks>
public partial class DataTable<TItem>
{
    private const int ExportProgressInterval = 50;

    /// <summary>
    /// Raised while an export runs: once per page/chunk, periodically while rows are converted, and
    /// once when the content is complete. Attach a progress bar to it, or ignore it entirely.
    /// </summary>
    [Parameter]
    public EventCallback<DataTableExportProgress> ExportProgress { get; set; }

    /// <summary>
    /// Exports the visible columns as RFC 4180 CSV text: a header row, <c>\r\n</c> row separators,
    /// doubled quotes and invariant-culture numbers/dates.
    /// </summary>
    /// <param name="options">Scope, headers, delimiter and file-name hint. <c>null</c> uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the conversion between rows.</param>
    /// <returns>The complete CSV document.</returns>
    public async Task<string> ExportToCsvAsync(
        DataTableExportOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var plan = BuildExportPlan(options);
        if (plan.Options.Delimiter is '"' or '\r' or '\n')
        {
            throw new ArgumentException(
                "The CSV delimiter cannot be a double quote or a line break.",
                nameof(options));
        }

        var builder = new StringBuilder();

        if (plan.Options.IncludeHeaders)
        {
            AppendCsvRow(
                builder,
                plan.Columns.Select(column => column.Header).ToList(),
                plan.Options.Delimiter);
        }

        var processed = 0;
        for (var pageIndex = 0; pageIndex < plan.Pages.Count; pageIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ReportExportProgressAsync(
                DataTableExportPhase.Page,
                pageIndex + 1,
                plan.Pages.Count,
                DataTableExportFormat.Csv,
                plan.Options,
                cancellationToken);

            foreach (var item in plan.Pages[pageIndex])
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (processed > 0 && processed % ExportProgressInterval == 0)
                {
                    await ReportExportProgressAsync(
                        DataTableExportPhase.Row,
                        processed,
                        plan.RowCount,
                        DataTableExportFormat.Csv,
                        plan.Options,
                        cancellationToken);
                }

                var values = new List<string>(plan.Columns.Count);
                foreach (var column in plan.Columns)
                {
                    values.Add(ExportText(AggregateSource(column, item)));
                }

                AppendCsvRow(builder, values, plan.Options.Delimiter);
                processed++;
            }

            await ReportExportProgressAsync(
                DataTableExportPhase.Row,
                processed,
                plan.RowCount,
                DataTableExportFormat.Csv,
                plan.Options,
                cancellationToken);

            // Let the circuit breathe between pages; an export of thousands of rows otherwise
            // monopolises the renderer until it finishes.
            await Task.Yield();
        }

        await ReportExportProgressAsync(
            DataTableExportPhase.Completed,
            plan.RowCount,
            plan.RowCount,
            DataTableExportFormat.Csv,
            plan.Options,
            cancellationToken);

        return builder.ToString();
    }

    /// <summary>
    /// Exports the visible columns as an Office Open XML workbook. Numbers and booleans stay typed;
    /// everything else is an inline string.
    /// </summary>
    /// <param name="options">Scope, headers and worksheet name. <c>null</c> uses the defaults.</param>
    /// <param name="cancellationToken">Cancels the conversion between rows.</param>
    /// <returns>The complete <c>.xlsx</c> package.</returns>
    public async Task<byte[]> ExportToExcelAsync(
        DataTableExportOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var plan = BuildExportPlan(options);
        if (string.IsNullOrWhiteSpace(plan.Options.SheetName))
        {
            throw new ArgumentException("The worksheet name cannot be empty.", nameof(options));
        }

        var rows = new List<object?[]>(plan.RowCount + 1);

        if (plan.Options.IncludeHeaders)
        {
            var headers = new object?[plan.Columns.Count];
            for (var index = 0; index < plan.Columns.Count; index++)
            {
                headers[index] = plan.Columns[index].Header;
            }

            rows.Add(headers);
        }

        var processed = 0;
        for (var pageIndex = 0; pageIndex < plan.Pages.Count; pageIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ReportExportProgressAsync(
                DataTableExportPhase.Page,
                pageIndex + 1,
                plan.Pages.Count,
                DataTableExportFormat.Excel,
                plan.Options,
                cancellationToken);

            foreach (var item in plan.Pages[pageIndex])
            {
                cancellationToken.ThrowIfCancellationRequested();

                var values = new object?[plan.Columns.Count];
                for (var index = 0; index < plan.Columns.Count; index++)
                {
                    values[index] = AggregateSource(plan.Columns[index], item);
                }

                rows.Add(values);
                processed++;

                if (processed % ExportProgressInterval == 0)
                {
                    await ReportExportProgressAsync(
                        DataTableExportPhase.Row,
                        processed,
                        plan.RowCount,
                        DataTableExportFormat.Excel,
                        plan.Options,
                        cancellationToken);
                }
            }

            await ReportExportProgressAsync(
                DataTableExportPhase.Row,
                processed,
                plan.RowCount,
                DataTableExportFormat.Excel,
                plan.Options,
                cancellationToken);

            await Task.Yield();
        }

        cancellationToken.ThrowIfCancellationRequested();
        var bytes = BuildWorkbook(rows, plan.Options.SheetName, Math.Max(1, plan.Columns.Count));

        await ReportExportProgressAsync(
            DataTableExportPhase.Completed,
            plan.RowCount,
            plan.RowCount,
            DataTableExportFormat.Excel,
            plan.Options,
            cancellationToken);

        return bytes;
    }

    private ExportPlan BuildExportPlan(DataTableExportOptions? options)
    {
        var effective = options ?? new DataTableExportOptions();
        var view = View;
        var rows = effective.Scope == DataTableExportScope.Page
            ? view.PageItems
            : IsServerMode ? Items : view.FilteredItems;

        var pages = new List<IReadOnlyList<TItem>>();
        if (rows.Count == 0)
        {
            pages.Add(Array.Empty<TItem>());
        }
        else
        {
            var pageSize = Math.Max(1, _pageSize);
            for (var index = 0; index < rows.Count; index += pageSize)
            {
                var page = new List<TItem>(Math.Min(pageSize, rows.Count - index));
                for (var offset = index; offset < rows.Count && offset < index + pageSize; offset++)
                {
                    page.Add(rows[offset]);
                }

                pages.Add(page);
            }
        }

        return new ExportPlan(VisibleColumns.ToList(), pages, rows.Count, effective);
    }

    private async Task ReportExportProgressAsync(
        DataTableExportPhase phase,
        int current,
        int total,
        DataTableExportFormat format,
        DataTableExportOptions options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ExportProgress.HasDelegate)
        {
            return;
        }

        await ExportProgress.InvokeAsync(
            new DataTableExportProgress(phase, current, total, options.Scope, format));
    }

    private static void AppendCsvRow(StringBuilder builder, IReadOnlyList<string> values, char delimiter)
    {
        for (var index = 0; index < values.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(delimiter);
            }

            AppendCsvField(builder, values[index], delimiter);
        }

        builder.Append("\r\n");
    }

    private static void AppendCsvField(StringBuilder builder, string value, char delimiter)
    {
        var quote = value.IndexOfAny(new[] { delimiter, '"', '\r', '\n' }) >= 0;
        if (!quote)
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

    /// <summary>The plain-text export form of a cell; invariant so the file is machine-readable.</summary>
    private static string ExportText(object? value) => value switch
    {
        null => string.Empty,
        DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset offset => offset.ToString("O", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("O", CultureInfo.InvariantCulture),
        TimeOnly time => time.ToString("O", CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static byte[] BuildWorkbook(IReadOnlyList<object?[]> rows, string sheetName, int columnCount)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteXmlEntry(
                archive,
                "[Content_Types].xml",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);

            WriteXmlEntry(
                archive,
                "_rels/.rels",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);

            var safeSheetName = XmlEscape(SanitizeSheetName(sheetName));
            WriteXmlEntry(
                archive,
                "xl/workbook.xml",
                $$"""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets>
                    <sheet name="{{safeSheetName}}" sheetId="1" r:id="rId1"/>
                  </sheets>
                </workbook>
                """);

            WriteXmlEntry(
                archive,
                "xl/_rels/workbook.xml.rels",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                </Relationships>
                """);

            var sheet = new StringBuilder();
            sheet.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sheet.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            sheet.Append("<dimension ref=\"A1:")
                .Append(ColumnReference(columnCount))
                .Append(Math.Max(1, rows.Count).ToString(CultureInfo.InvariantCulture))
                .Append("\"/>");
            sheet.Append("<sheetData>");
            for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
            {
                var rowNumber = rowIndex + 1;
                sheet.Append("<row r=\"").Append(rowNumber.ToString(CultureInfo.InvariantCulture)).Append("\">");
                var row = rows[rowIndex];
                for (var columnIndex = 0; columnIndex < row.Length; columnIndex++)
                {
                    AppendCell(sheet, row[columnIndex], ColumnReference(columnIndex + 1), rowNumber);
                }

                sheet.Append("</row>");
            }

            sheet.Append("</sheetData></worksheet>");
            WriteXmlEntry(archive, "xl/worksheets/sheet1.xml", sheet.ToString());
        }

        return buffer.ToArray();
    }

    private static void AppendCell(StringBuilder builder, object? value, string column, int rowNumber)
    {
        if (value is null)
        {
            return;
        }

        var reference = column + rowNumber.ToString(CultureInfo.InvariantCulture);
        if (TryFormatNumber(value, out var number))
        {
            builder.Append("<c r=\"").Append(reference).Append("\"><v>")
                .Append(number)
                .Append("</v></c>");
            return;
        }

        if (value is bool flag)
        {
            builder.Append("<c r=\"").Append(reference).Append("\" t=\"b\"><v>")
                .Append(flag ? '1' : '0')
                .Append("</v></c>");
            return;
        }

        builder.Append("<c r=\"").Append(reference).Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
            .Append(XmlEscape(ExportText(value)))
            .Append("</t></is></c>");
    }

    private static bool TryFormatNumber(object value, out string text)
    {
        if (value is double doubleValue)
        {
            text = double.IsFinite(doubleValue)
                ? doubleValue.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            return double.IsFinite(doubleValue);
        }

        if (value is float floatValue)
        {
            text = float.IsFinite(floatValue)
                ? floatValue.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            return float.IsFinite(floatValue);
        }

        if (value is byte or sbyte or short or ushort or int or uint or long or ulong or decimal)
        {
            text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            return text.Length > 0;
        }

        text = string.Empty;
        return false;
    }

    private static string ColumnReference(int index)
    {
        var builder = new StringBuilder(2);
        var value = index;
        while (value > 0)
        {
            value--;
            builder.Insert(0, (char)('A' + (value % 26)));
            value /= 26;
        }

        return builder.ToString();
    }

    private static string SanitizeSheetName(string name)
    {
        var builder = new StringBuilder(name.Length);
        foreach (var character in name)
        {
            builder.Append(character is '\\' or '/' or '?' or '*' or '[' or ']' or ':' ? '_' : character);
        }

        var sanitized = builder.ToString().Trim('\'').Trim();
        if (sanitized.Length == 0)
        {
            return "Data";
        }

        return sanitized.Length <= 31 ? sanitized : sanitized[..31];
    }

    private static string XmlEscape(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            switch (character)
            {
                case '&':
                    builder.Append("&amp;");
                    break;
                case '<':
                    builder.Append("&lt;");
                    break;
                case '>':
                    builder.Append("&gt;");
                    break;
                case '"':
                    builder.Append("&quot;");
                    break;
                case '\'':
                    builder.Append("&apos;");
                    break;
                default:
                    builder.Append(character);
                    break;
            }
        }

        return builder.ToString();
    }

    private static void WriteXmlEntry(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    private sealed record ExportPlan(
        IReadOnlyList<DataTableColumn<TItem>> Columns,
        IReadOnlyList<IReadOnlyList<TItem>> Pages,
        int RowCount,
        DataTableExportOptions Options);
}
