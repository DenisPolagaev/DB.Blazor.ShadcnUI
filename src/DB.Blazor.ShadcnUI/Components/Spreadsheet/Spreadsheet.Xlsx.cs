using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The Office Open XML half of <see cref="Spreadsheet"/>: a real ZIP package with one worksheet per
/// tab, inline strings, typed numbers/booleans, formulas with a cached value and column widths.
/// </summary>
/// <remarks>
/// <para>
/// The writer follows the same package layout as <c>DataTable.ExportToExcelAsync</c>, so an Excel,
/// LibreOffice or <see cref="ZipArchive"/> reader can open the result. It is not SpreadsheetML 2003
/// (<c>.xls</c>) and it does not write a style table: bold/alignment/number formatting is a UI-only
/// feature in this compact port.
/// </para>
/// <para>
/// The reader understands shared strings, inline strings, booleans, errors, formula cells and
/// multiple worksheets. It ignores styles, merged cells, images, pivot tables, defined names and
/// shared-formula continuation cells (<c>t="shared"</c> without an expression); date serial numbers
/// are imported as their numeric serial because no number format is read. Those are the documented
/// limits of the port.
/// </para>
/// </remarks>
public partial class Spreadsheet
{
    private const string SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageRelationshipNamespace = "http://schemas.openxmlformats.org/package/2006/relationships";

    /// <summary>
    /// Exports every worksheet as an <c>.xlsx</c> workbook. Literal numbers and booleans stay typed,
    /// strings are inline strings, and a formula cell is written as <c>&lt;f&gt;</c> plus its cached
    /// result.
    /// </summary>
    /// <param name="cancellationToken">Cancels the conversion before the package is built.</param>
    /// <returns>The complete workbook as bytes.</returns>
    public async Task<byte[]> ExportXlsxAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Yield();
        _engine?.Invalidate();
        return BuildWorkbook();
    }

    /// <summary>Writes the workbook to a stream.</summary>
    /// <param name="stream">The destination stream; it is left open.</param>
    /// <param name="cancellationToken">Cancels the conversion.</param>
    public async Task ExportXlsxAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var bytes = await ExportXlsxAsync(cancellationToken);
        await stream.WriteAsync(bytes, cancellationToken);
    }

    /// <summary>Replaces all sheets with the worksheets of an <c>.xlsx</c> workbook.</summary>
    /// <param name="content">The workbook bytes.</param>
    /// <param name="cancellationToken">Cancels before the package is parsed.</param>
    public Task ImportXlsxAsync(byte[] content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();
        ApplyWorkbook(content);
        return Task.CompletedTask;
    }

    /// <summary>Reads an <c>.xlsx</c> workbook from a stream and replaces all sheets.</summary>
    /// <param name="stream">The source stream; it is left open.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async Task ImportXlsxAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        await ImportXlsxAsync(buffer.ToArray(), cancellationToken);
    }

    private byte[] BuildWorkbook()
    {
        var sheets = _sheets.Count == 0 ? [new SpreadsheetSheet("Sheet1")] : _sheets;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var safeNames = new List<string>(sheets.Count);
        foreach (var sheet in sheets)
        {
            safeNames.Add(UniqueSheetName(SanitizeSheetName(sheet.Name), names));
        }

        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var contentTypes = new StringBuilder();
            contentTypes.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            contentTypes.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
            contentTypes.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
            contentTypes.Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
            contentTypes.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
            for (var index = 0; index < sheets.Count; index++)
            {
                contentTypes.Append("<Override PartName=\"/xl/worksheets/sheet")
                    .Append((index + 1).ToString(CultureInfo.InvariantCulture))
                    .Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            }

            contentTypes.Append("</Types>");
            WriteXmlEntry(archive, "[Content_Types].xml", contentTypes.ToString());

            WriteXmlEntry(
                archive,
                "_rels/.rels",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);

            var workbook = new StringBuilder();
            workbook.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            workbook.Append("<workbook xmlns=\"")
                .Append(SpreadsheetNamespace)
                .Append("\" xmlns:r=\"")
                .Append(RelationshipNamespace)
                .Append("\"><sheets>");
            for (var index = 0; index < sheets.Count; index++)
            {
                workbook.Append("<sheet name=\"")
                    .Append(XmlEscape(safeNames[index]))
                    .Append("\" sheetId=\"")
                    .Append((index + 1).ToString(CultureInfo.InvariantCulture))
                    .Append("\" r:id=\"rId")
                    .Append((index + 1).ToString(CultureInfo.InvariantCulture))
                    .Append("\"/>");
            }

            workbook.Append("</sheets></workbook>");
            WriteXmlEntry(archive, "xl/workbook.xml", workbook.ToString());

            var relationships = new StringBuilder();
            relationships.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            relationships.Append("<Relationships xmlns=\"")
                .Append(PackageRelationshipNamespace)
                .Append("\">");
            for (var index = 0; index < sheets.Count; index++)
            {
                relationships.Append("<Relationship Id=\"rId")
                    .Append((index + 1).ToString(CultureInfo.InvariantCulture))
                    .Append("\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet")
                    .Append((index + 1).ToString(CultureInfo.InvariantCulture))
                    .Append(".xml\"/>");
            }

            relationships.Append("</Relationships>");
            WriteXmlEntry(archive, "xl/_rels/workbook.xml.rels", relationships.ToString());

            for (var index = 0; index < sheets.Count; index++)
            {
                WriteXmlEntry(
                    archive,
                    $"xl/worksheets/sheet{(index + 1).ToString(CultureInfo.InvariantCulture)}.xml",
                    BuildWorksheet(sheets[index]));
            }
        }

        return buffer.ToArray();
    }

    private string BuildWorksheet(SpreadsheetSheet sheet)
    {
        var usedRows = Math.Max(1, sheet.UsedRowCount);
        var usedColumns = Math.Max(1, sheet.UsedColumnCount);
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        builder.Append("<worksheet xmlns=\"").Append(SpreadsheetNamespace).Append("\">");
        builder.Append("<dimension ref=\"A1:")
            .Append(SpreadsheetReference.ToReference(usedRows - 1, usedColumns - 1))
            .Append("\"/>");
        builder.Append("<sheetViews><sheetView workbookViewId=\"0\"/></sheetViews>");
        builder.Append("<sheetFormatPr defaultRowHeight=\"15\"/>");

        if (sheet.ColumnWidths.Count > 0)
        {
            builder.Append("<cols>");
            for (var column = 0; column < sheet.ColumnWidths.Count; column++)
            {
                var width = sheet.ColumnWidths[column];
                if (width <= 0)
                {
                    continue;
                }

                builder.Append("<col min=\"")
                    .Append((column + 1).ToString(CultureInfo.InvariantCulture))
                    .Append("\" max=\"")
                    .Append((column + 1).ToString(CultureInfo.InvariantCulture))
                    .Append("\" width=\"")
                    .Append(Math.Round(width / 7d, 2).ToString(CultureInfo.InvariantCulture))
                    .Append("\" customWidth=\"1\"/>");
            }

            builder.Append("</cols>");
        }

        var engine = CreateEngine(sheet);
        builder.Append("<sheetData>");
        for (var row = 0; row < usedRows; row++)
        {
            var cells = new StringBuilder();
            for (var column = 0; column < usedColumns; column++)
            {
                var cell = sheet.Find(row, column);
                if (cell is null)
                {
                    continue;
                }

                AppendExportCell(cells, engine, cell, row, column);
            }

            if (cells.Length == 0)
            {
                continue;
            }

            builder.Append("<row r=\"")
                .Append((row + 1).ToString(CultureInfo.InvariantCulture))
                .Append("\">")
                .Append(cells)
                .Append("</row>");
        }

        builder.Append("</sheetData></worksheet>");
        return builder.ToString();
    }

    private static void AppendExportCell(
        StringBuilder builder,
        SpreadsheetFormulaEngine engine,
        SpreadsheetCell cell,
        int row,
        int column)
    {
        var reference = SpreadsheetReference.ToReference(row, column);
        var formula = string.IsNullOrWhiteSpace(cell.Formula) ? null : cell.Formula.Trim();
        var value = formula is null ? cell.Value : engine.GetValue(row, column);
        if (formula is null && IsEmpty(value))
        {
            return;
        }

        builder.Append("<c r=\"").Append(reference).Append('"');
        if (formula is not null)
        {
            if (SpreadsheetFormula.IsError(value))
            {
                builder.Append(" t=\"e\"");
            }
            else if (value is string)
            {
                builder.Append(" t=\"str\"");
            }
            else if (value is bool)
            {
                builder.Append(" t=\"b\"");
            }

            builder.Append("><f>").Append(XmlEscape(formula)).Append("</f>");
            AppendCachedValue(builder, value);
            builder.Append("</c>");
            return;
        }

        AppendLiteralCell(builder, value);
        builder.Append("</c>");
    }

    private static void AppendCachedValue(StringBuilder builder, object? value)
    {
        if (value is null)
        {
            return;
        }

        if (value is bool flag)
        {
            builder.Append("<v>").Append(flag ? '1' : '0').Append("</v>");
            return;
        }

        if (SpreadsheetFormula.IsError(value))
        {
            builder.Append("<v>").Append(XmlEscape(SpreadsheetFormula.ToText(value))).Append("</v>");
            return;
        }

        if (value is string text)
        {
            builder.Append("<v>").Append(XmlEscape(text)).Append("</v>");
            return;
        }

        if (SpreadsheetFormula.TryToNumber(value, out var number) && double.IsFinite(number))
        {
            builder.Append("<v>").Append(number.ToString("R", CultureInfo.InvariantCulture)).Append("</v>");
        }
    }

    private static void AppendLiteralCell(StringBuilder builder, object? value)
    {
        switch (value)
        {
            case null:
                return;
            case bool flag:
                builder.Append(" t=\"b\"><v>").Append(flag ? '1' : '0').Append("</v>");
                return;
            case string text when SpreadsheetFormula.IsError(text):
                builder.Append(" t=\"e\"><v>").Append(XmlEscape(text)).Append("</v>");
                return;
            case string text:
                builder.Append(" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
                    .Append(XmlEscape(text))
                    .Append("</t></is>");
                return;
            case DateTime dateTime:
                builder.Append(" t=\"inlineStr\"><is><t>")
                    .Append(XmlEscape(dateTime.ToString("O", CultureInfo.InvariantCulture)))
                    .Append("</t></is>");
                return;
            case DateTimeOffset offset:
                builder.Append(" t=\"inlineStr\"><is><t>")
                    .Append(XmlEscape(offset.ToString("O", CultureInfo.InvariantCulture)))
                    .Append("</t></is>");
                return;
            case char character:
                builder.Append(" t=\"inlineStr\"><is><t>")
                    .Append(XmlEscape(character.ToString()))
                    .Append("</t></is>");
                return;
        }

        if (value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal)
        {
            if (SpreadsheetFormula.TryToNumber(value, out var number) && double.IsFinite(number))
            {
                builder.Append("><v>").Append(number.ToString("R", CultureInfo.InvariantCulture)).Append("</v>");
                return;
            }
        }

        builder.Append(" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
            .Append(XmlEscape(SpreadsheetFormula.ToText(value)))
            .Append("</t></is>");
    }

    private void ApplyWorkbook(byte[] content)
    {
        using var archive = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
        var sharedStrings = ReadSharedStrings(archive);
        var workbookEntry = FindEntry(archive, "xl/workbook.xml")
            ?? throw new InvalidDataException("The file has no xl/workbook.xml part.");
        var workbook = LoadXml(workbookEntry);
        var relationships = ReadRelationships(archive);
        XNamespace main = SpreadsheetNamespace;
        XNamespace relationshipsNamespace = RelationshipNamespace;

        var imported = new List<SpreadsheetSheet>();
        foreach (var sheetElement in workbook.Descendants(main + "sheet"))
        {
            var name = (string?)sheetElement.Attribute("name") ?? $"Sheet{imported.Count + 1}";
            var relationshipId = (string?)sheetElement.Attribute(relationshipsNamespace + "id");
            if (string.IsNullOrWhiteSpace(relationshipId) ||
                !relationships.TryGetValue(relationshipId, out var target))
            {
                continue;
            }

            var path = ResolveWorksheetPath(target);
            var entry = FindEntry(archive, path);
            if (entry is null)
            {
                continue;
            }

            imported.Add(ReadWorksheet(entry, name, sharedStrings));
        }

        if (imported.Count == 0)
        {
            throw new InvalidDataException("The workbook contains no readable worksheets.");
        }

        _sheets.Clear();
        _sheets.AddRange(imported);
        _activeSheet = 0;
        _selection = new SpreadsheetSelection(0, 0, 0);
        RememberSelection();
        _initialized = true;
        _undo.Clear();
        _redo.Clear();
        _editing = false;
        _formulaBarText = string.Empty;
        _engine?.Invalidate();
        InvalidateCellCaches();
        _cellReferences.Clear();
        _lastValueParameter = ActiveCellValue();
        Value = _lastValueParameter;
        SyncFormulaBar();
        StateHasChanged();
    }

    private static SpreadsheetSheet ReadWorksheet(
        ZipArchiveEntry entry,
        string name,
        IReadOnlyList<string> sharedStrings)
    {
        var document = LoadXml(entry);
        XNamespace main = SpreadsheetNamespace;
        var sheet = new SpreadsheetSheet(name);
        var nextRow = 0;
        foreach (var rowElement in document.Descendants(main + "row"))
        {
            var rowAttribute = (string?)rowElement.Attribute("r");
            var row = int.TryParse(rowAttribute, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedRow)
                ? Math.Max(0, parsedRow - 1)
                : nextRow;
            nextRow = row + 1;
            var nextColumn = 0;
            foreach (var cellElement in rowElement.Elements(main + "c"))
            {
                var reference = (string?)cellElement.Attribute("r");
                int cellRow;
                int cellColumn;
                if (SpreadsheetReference.TryParse(reference, out var parsedCellRow, out var parsedCellColumn))
                {
                    cellRow = parsedCellRow;
                    cellColumn = parsedCellColumn;
                }
                else
                {
                    cellRow = row;
                    cellColumn = nextColumn;
                }

                nextColumn = cellColumn + 1;
                var cell = sheet.EnsureCell(cellRow, cellColumn);
                ReadCell(cellElement, cell, sharedStrings);
            }
        }

        sheet.Normalize();
        return sheet;
    }

    private static void ReadCell(XElement cellElement, SpreadsheetCell cell, IReadOnlyList<string> sharedStrings)
    {
        XNamespace main = SpreadsheetNamespace;
        var type = (string?)cellElement.Attribute("t");
        var formulaElement = cellElement.Element(main + "f");
        var formulaText = formulaElement?.Value.Trim();
        if (!string.IsNullOrWhiteSpace(formulaText))
        {
            cell.Formula = formulaText.StartsWith('=') ? formulaText[1..] : formulaText;
            cell.Value = null;
            return;
        }

        object? value = type switch
        {
            "s" => ReadSharedString(cellElement, sharedStrings),
            "inlineStr" => ReadInlineString(cellElement),
            "b" => ReadBoolean(cellElement),
            "e" => cellElement.Element(main + "v")?.Value,
            "str" => cellElement.Element(main + "v")?.Value,
            "d" => ReadDate(cellElement),
            _ => ReadNumberOrText(cellElement),
        };

        cell.Value = value;
    }

    private static object? ReadSharedString(XElement cellElement, IReadOnlyList<string> sharedStrings)
    {
        XNamespace main = SpreadsheetNamespace;
        var value = cellElement.Element(main + "v")?.Value;
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) &&
               index >= 0 &&
               index < sharedStrings.Count
            ? sharedStrings[index]
            : null;
    }

    private static string? ReadInlineString(XElement cellElement)
    {
        XNamespace main = SpreadsheetNamespace;
        var inline = cellElement.Element(main + "is");
        if (inline is null)
        {
            return null;
        }

        var parts = inline.Descendants(main + "t").Select(element => element.Value).ToArray();
        return parts.Length == 0 ? null : string.Concat(parts);
    }

    private static bool? ReadBoolean(XElement cellElement)
    {
        XNamespace main = SpreadsheetNamespace;
        var value = cellElement.Element(main + "v")?.Value;
        return value is "1" ? true : value is "0" ? false : null;
    }

    private static DateTime? ReadDate(XElement cellElement)
    {
        XNamespace main = SpreadsheetNamespace;
        var value = cellElement.Element(main + "v")?.Value;
        return DateTime.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var date)
            ? date
            : null;
    }

    private static object? ReadNumberOrText(XElement cellElement)
    {
        XNamespace main = SpreadsheetNamespace;
        var value = cellElement.Element(main + "v")?.Value;
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : value;
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var strings = new List<string>();
        var entry = FindEntry(archive, "xl/sharedStrings.xml");
        if (entry is null)
        {
            return strings;
        }

        var document = LoadXml(entry);
        XNamespace main = SpreadsheetNamespace;
        foreach (var item in document.Descendants(main + "si"))
        {
            var parts = item.Descendants(main + "t").Select(element => element.Value).ToArray();
            strings.Add(parts.Length == 0 ? string.Empty : string.Concat(parts));
        }

        return strings;
    }

    private static Dictionary<string, string> ReadRelationships(ZipArchive archive)
    {
        var relationships = new Dictionary<string, string>(StringComparer.Ordinal);
        var entry = FindEntry(archive, "xl/_rels/workbook.xml.rels");
        if (entry is null)
        {
            return relationships;
        }

        var document = LoadXml(entry);
        XNamespace package = PackageRelationshipNamespace;
        foreach (var relationship in document.Descendants(package + "Relationship"))
        {
            var id = (string?)relationship.Attribute("Id");
            var target = (string?)relationship.Attribute("Target");
            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(target))
            {
                relationships[id] = target;
            }
        }

        return relationships;
    }

    private static string ResolveWorksheetPath(string target)
    {
        var normalized = target.Replace('\\', '/');
        return normalized.StartsWith('/') ? normalized.TrimStart('/') : "xl/" + normalized;
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive archive, string path)
    {
        var entry = archive.GetEntry(path);
        if (entry is not null)
        {
            return entry;
        }

        foreach (var candidate in archive.Entries)
        {
            if (string.Equals(candidate.FullName, path, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    private static XDocument LoadXml(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        return XDocument.Load(stream, LoadOptions.None);
    }

    private static string SanitizeSheetName(string? name)
    {
        var source = string.IsNullOrWhiteSpace(name) ? "Sheet" : name;
        var builder = new StringBuilder(source.Length);
        foreach (var character in source)
        {
            builder.Append(character is '\\' or '/' or '?' or '*' or '[' or ']' or ':' ? '_' : character);
        }

        var sanitized = builder.ToString().Trim('\'').Trim();
        if (sanitized.Length == 0)
        {
            return "Sheet";
        }

        return sanitized.Length <= 31 ? sanitized : sanitized[..31];
    }

    private static string UniqueSheetName(string name, HashSet<string> names)
    {
        if (names.Add(name))
        {
            return name;
        }

        for (var suffix = 2; ; suffix++)
        {
            var candidate = name.Length <= 28 ? $"{name} {suffix}" : $"{name[..28]} {suffix}";
            if (names.Add(candidate))
            {
                return candidate;
            }
        }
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
                    if (character is '\t' or '\n' or '\r' || character >= ' ')
                    {
                        builder.Append(character);
                    }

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

    private static bool IsEmpty(object? value) =>
        value is null || (value is string text && text.Length == 0);
}
