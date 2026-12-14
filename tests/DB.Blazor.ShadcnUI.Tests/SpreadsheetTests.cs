using System.IO.Compression;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the compact spreadsheet port: the formula engine subset (references, ranges, functions,
/// errors and comparisons), the grid markup, editing, selection/keyboard navigation, copy/paste,
/// CSV/XLSX round-trips, multiple worksheets, undo/redo, validation and the read-only/empty states.
/// </summary>
public class SpreadsheetTests : BunitContext
{
    public SpreadsheetTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static Dictionary<string, object?> Values(params (string Reference, object? Value)[] values)
    {
        var dictionary = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (reference, value) in values)
        {
            dictionary[reference] = value;
        }

        return dictionary;
    }

    private IRenderedComponent<Spreadsheet> RenderSpreadsheet(
        SpreadsheetSheet? sheet = null,
        IReadOnlyDictionary<string, object?>? values = null,
        Action<ComponentParameterCollectionBuilder<Spreadsheet>>? configure = null,
        int rows = 8,
        int columns = 5)
    {
        return Render<Spreadsheet>(parameters =>
        {
            parameters.Add(spreadsheet => spreadsheet.Rows, rows);
            parameters.Add(spreadsheet => spreadsheet.Columns, columns);
            if (sheet is not null)
            {
                parameters.Add(spreadsheet => spreadsheet.Worksheet, sheet);
            }

            if (values is not null)
            {
                parameters.Add(spreadsheet => spreadsheet.Values, values);
            }

            configure?.Invoke(parameters);
        });
    }

    private static SpreadsheetSheet Sheet(params object?[][] rows) =>
        SpreadsheetSheet.FromValues("Data", rows);

    [Fact]
    public void Spreadsheet_RendersTheGridToolbarFormulaBarAndHeaders()
    {
        var cut = RenderSpreadsheet(Sheet(new object?[] { 1, "two", 3 }));

        var root = cut.Find("[data-slot='spreadsheet']");
        Assert.Equal("Spreadsheet", root.GetAttribute("aria-label"));
        Assert.Equal("false", cut.Find("[data-slot='spreadsheet-grid']").GetAttribute("aria-readonly"));

        Assert.NotNull(cut.Find("[data-slot='spreadsheet-toolbar']"));
        Assert.NotNull(cut.Find("[data-slot='spreadsheet-formula-bar']"));
        Assert.Equal("A1", cut.Find("[data-slot='spreadsheet-name-box']").TextContent.Trim());
        Assert.Equal(5, cut.FindAll("[data-slot='spreadsheet-column-header']").Count);
        Assert.Equal(8, cut.FindAll("[data-slot='spreadsheet-row-header']").Count);
        Assert.Equal(40, cut.FindAll("[data-slot='spreadsheet-cell']").Count);
        Assert.Contains("A", cut.Find("[data-column='0']").TextContent);
        Assert.Contains("1", cut.Find("[data-slot='spreadsheet-row-header'][data-row='0']").TextContent);
        Assert.Equal("1", cut.Find("[data-reference='A1']").TextContent.Trim());
        Assert.Equal("two", cut.Find("[data-reference='B1']").TextContent.Trim());
    }

    [Fact]
    public void Spreadsheet_EmptyWorkbookRendersAnEditableA1Grid()
    {
        var cut = RenderSpreadsheet(rows: 3, columns: 2);

        Assert.Equal(6, cut.FindAll("[data-slot='spreadsheet-cell']").Count);
        Assert.Equal("0", cut.Find("[data-reference='A1']").GetAttribute("tabindex"));
        Assert.Equal("-1", cut.Find("[data-reference='B1']").GetAttribute("tabindex"));
        Assert.Equal(string.Empty, cut.Find("[data-reference='B2']").TextContent.Trim());
    }

    [Fact]
    public void Spreadsheet_ValuesSeedCellsByReference()
    {
        var cut = RenderSpreadsheet(values: Values(("B2", 12.5), ("C3", "hello")));

        Assert.Equal(12.5d, cut.Instance.ActiveSheet.Find(1, 1)?.Value);
        Assert.Equal("12.5", cut.Instance.GetCellText("B2"));
        Assert.Equal("12.5", cut.Find("[data-reference='B2']").TextContent.Trim());
        Assert.Equal("hello", cut.Find("[data-reference='C3']").TextContent.Trim());
        Assert.Equal("12.5", cut.Find("[data-reference='B2'] [data-slot='spreadsheet-cell-value']").TextContent);
    }

    [Fact]
    public void Spreadsheet_ActiveCellParameterSelectsTheCellAndShowsItsFormula()
    {
        var sheet = new SpreadsheetSheet("Data");
        sheet.EnsureCell(1, 1).Formula = "SUM(A1:A2)";
        sheet.EnsureCell(0, 0).Value = 2d;
        sheet.EnsureCell(1, 0).Value = 3d;
        var cut = RenderSpreadsheet(sheet, configure: parameters =>
            parameters.Add(spreadsheet => spreadsheet.ActiveCell, "B2"));

        Assert.Equal("B2", cut.Find("[data-slot='spreadsheet-name-box']").TextContent.Trim());
        Assert.Equal("0", cut.Find("[data-reference='B2']").GetAttribute("tabindex"));
        Assert.Equal("=SUM(A1:A2)", cut.Find("[data-slot='spreadsheet-formula-input']").GetAttribute("value"));
    }

    [Fact]
    public void Spreadsheet_DoubleClickOpensTheEditorAndEnterCommits()
    {
        var changes = new List<SpreadsheetCellChanged>();
        var cut = RenderSpreadsheet(Sheet(new object?[] { "", "" }), configure: parameters =>
            parameters.Add(spreadsheet => spreadsheet.CellChanged, change => changes.Add(change)));

        cut.Find("[data-reference='B2']").TriggerEvent("ondblclick", new MouseEventArgs());
        var editor = cut.Find("[data-slot='spreadsheet-cell-editor']");
        editor.Input("42");
        editor.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Empty(cut.FindAll("[data-slot='spreadsheet-cell-editor']"));
        Assert.Equal("42", cut.Find("[data-reference='B2']").TextContent.Trim());
        Assert.Equal("42", cut.Instance.GetCellText("B2"));
        Assert.Single(changes);
        Assert.Equal("B2", changes[0].Reference);
        Assert.Equal(42d, changes[0].NewValue);
    }

    [Fact]
    public async Task Spreadsheet_EditorAcceptsAFormulaAndRecalculatesDependants()
    {
        var cut = RenderSpreadsheet(values: Values(("A1", 1d), ("A2", 2d), ("B1", 3d)));

        cut.Find("[data-reference='C1']").TriggerEvent("ondblclick", new MouseEventArgs());
        var editor = cut.Find("[data-slot='spreadsheet-cell-editor']");
        editor.Input("=SUM(A1:B2)");
        editor.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("6", cut.Find("[data-reference='C1']").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Instance.SetCellAsync("A1", 10d));
        Assert.Equal("15", cut.Find("[data-reference='C1']").TextContent.Trim());
    }

    [Fact]
    public void Spreadsheet_KeyboardNavigationAndShiftSelectionUseTheA1Range()
    {
        var cut = RenderSpreadsheet();

        cut.Find("[data-reference='A1']").KeyDown(new KeyboardEventArgs { Key = "ArrowRight", ShiftKey = true });
        Assert.Equal("A1:B1", cut.Instance.CurrentSelection.Reference);

        cut.Find("[data-reference='B1']").KeyDown(new KeyboardEventArgs { Key = "ArrowDown", ShiftKey = true });
        Assert.Equal("A1:B2", cut.Instance.CurrentSelection.Reference);
        Assert.Equal(4, cut.FindAll("[data-slot='spreadsheet-cell'][data-selected='true']").Count);

        cut.Find("[data-reference='B2']").KeyDown(new KeyboardEventArgs { Key = "Home" });
        Assert.Equal("A2", cut.Instance.CurrentSelection.ActiveReference);
    }

    [Fact]
    public void Spreadsheet_EnterAndF2OpenTheEditor()
    {
        var cut = RenderSpreadsheet();

        cut.Find("[data-reference='A1']").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Single(cut.FindAll("[data-slot='spreadsheet-cell-editor']"));
        cut.Find("[data-slot='spreadsheet-cell-editor']").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        cut.Find("[data-reference='A1']").KeyDown(new KeyboardEventArgs { Key = "F2" });
        Assert.Single(cut.FindAll("[data-slot='spreadsheet-cell-editor']"));
    }

    [Fact]
    public async Task Spreadsheet_CopyAndPasteUseTabSeparatedValues()
    {
        var cut = RenderSpreadsheet(Sheet(new object?[] { "A", "B" }, new object?[] { "C", "D" }));

        await cut.InvokeAsync(() => cut.Instance.SelectCellAsync("A1"));
        await cut.InvokeAsync(() => cut.Instance.SelectCellAsync("B2", extend: true));
        var copied = await cut.InvokeAsync(() => cut.Instance.CopySelectionAsync());

        Assert.Equal("A\tB\nC\tD", copied);

        await cut.InvokeAsync(() => cut.Instance.SelectCellAsync("D3"));
        await cut.InvokeAsync(() => cut.Instance.PasteTextAsync(copied));

        Assert.Equal("A", cut.Instance.GetCellText("D3"));
        Assert.Equal("B", cut.Instance.GetCellText("E3"));
        Assert.Equal("C", cut.Instance.GetCellText("D4"));
        Assert.Equal("D", cut.Instance.GetCellText("E4"));
    }

    [Fact]
    public async Task Spreadsheet_UndoAndRedoRevertAndReplayEdits()
    {
        var cut = RenderSpreadsheet(Sheet(new object?[] { "1" }));

        await cut.InvokeAsync(() => cut.Instance.SetCellAsync("A1", 2d));
        await cut.InvokeAsync(() => cut.Instance.SetCellAsync("A1", 3d));
        Assert.Equal("3", cut.Instance.GetCellText("A1"));
        Assert.True(cut.Instance.CanUndo);

        await cut.InvokeAsync(() => cut.Instance.UndoAsync());
        Assert.Equal("2", cut.Instance.GetCellText("A1"));
        await cut.InvokeAsync(() => cut.Instance.UndoAsync());
        Assert.Equal("1", cut.Instance.GetCellText("A1"));
        Assert.True(cut.Instance.CanRedo);

        await cut.InvokeAsync(() => cut.Instance.RedoAsync());
        Assert.Equal("2", cut.Instance.GetCellText("A1"));
    }

    [Fact]
    public async Task Spreadsheet_FormatsTheSelection()
    {
        var cut = RenderSpreadsheet(Sheet(new object?[] { "1", "2" }));

        await cut.InvokeAsync(() => cut.Instance.SelectUsedRangeAsync());
        await cut.InvokeAsync(() => cut.Instance.ToggleBoldAsync());
        await cut.InvokeAsync(() => cut.Instance.SetAlignmentAsync(SpreadsheetAlignment.Center));

        Assert.True(cut.Instance.ActiveSheet.Find(0, 0)!.Format.Bold);
        Assert.Equal(SpreadsheetAlignment.Center, cut.Instance.ActiveSheet.Find(0, 1)!.Format.Alignment);
        Assert.Contains("font-semibold", cut.Find("[data-reference='A1']").ClassName);
        Assert.Contains("text-center", cut.Find("[data-reference='B1']").ClassName);
    }

    [Fact]
    public async Task Spreadsheet_ReadOnlyPreventsEditingButKeepsNavigation()
    {
        var cut = RenderSpreadsheet(Sheet(new object?[] { "1" }), configure: parameters =>
            parameters.Add(spreadsheet => spreadsheet.ReadOnly, true));

        Assert.Equal("true", cut.Find("[data-slot='spreadsheet-grid']").GetAttribute("aria-readonly"));
        cut.Find("[data-reference='A1']").TriggerEvent("ondblclick", new MouseEventArgs());
        Assert.Empty(cut.FindAll("[data-slot='spreadsheet-cell-editor']"));

        cut.Find("[data-reference='A1']").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Equal("B1", cut.Instance.CurrentSelection.ActiveReference);
        await cut.InvokeAsync(() => cut.Instance.SetCellAsync("A1", 99d));
        Assert.Equal("1", cut.Instance.GetCellText("A1"));
    }

    [Fact]
    public void Spreadsheet_ValidationKeepsTheEditorOpenAndRejectsTheValue()
    {
        var sheet = new SpreadsheetSheet("Data");
        sheet.EnsureCell(0, 0).Validation = new SpreadsheetValidation
        {
            Minimum = 10,
            ErrorMessage = "At least 10",
        };
        var cut = RenderSpreadsheet(sheet);

        cut.Find("[data-reference='A1']").TriggerEvent("ondblclick", new MouseEventArgs());
        var editor = cut.Find("[data-slot='spreadsheet-cell-editor']");
        editor.Input("5");
        editor.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Single(cut.FindAll("[data-slot='spreadsheet-cell-editor']"));
        Assert.Equal("At least 10", cut.Find("[data-slot='spreadsheet-cell-editor']").GetAttribute("title"));
        Assert.Equal(string.Empty, cut.Instance.GetCellText("A1"));

        cut.Find("[data-slot='spreadsheet-cell-editor']").Input("15");
        cut.Find("[data-slot='spreadsheet-cell-editor']").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("15", cut.Instance.GetCellText("A1"));
    }

    [Fact]
    public async Task Spreadsheet_CsvRoundTripPreservesValues()
    {
        var cut = RenderSpreadsheet(Sheet(new object?[] { "Name", "Value" }, new object?[] { "Alpha", 12.5 }, new object?[] { "Beta", "text" }));
        var csv = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync());

        Assert.Contains("Name,Value", csv);
        Assert.Contains("Alpha,12.5", csv);

        var imported = RenderSpreadsheet(rows: 5, columns: 3);
        await imported.InvokeAsync(() => imported.Instance.ImportCsvAsync(csv));

        Assert.Equal("Name", imported.Instance.GetCellText("A1"));
        Assert.Equal("12.5", imported.Instance.GetCellText("B2"));
        Assert.Equal("text", imported.Instance.GetCellText("B3"));
    }

    [Fact]
    public async Task Spreadsheet_CsvHandlesQuotedFieldsAndLineBreaks()
    {
        var cut = RenderSpreadsheet(rows: 4, columns: 2);

        await cut.InvokeAsync(() => cut.Instance.ImportCsvAsync("\"a,b\",\"line\r\nbreak\"\r\n2,3\r\n"));
        Assert.Equal("a,b", cut.Instance.GetCellText("A1"));
        Assert.Equal("line\r\nbreak", cut.Instance.GetCellText("B1"));
        Assert.Equal("2", cut.Instance.GetCellText("A2"));
    }

    [Fact]
    public async Task Spreadsheet_XlsxRoundTripPreservesValuesFormulasAndTwoSheets()
    {
        var first = new SpreadsheetSheet("Input");
        first.EnsureCell(0, 0).Value = 2d;
        first.EnsureCell(1, 0).Value = 3d;
        first.EnsureCell(2, 0).Formula = "SUM(A1:A2)";
        var second = SpreadsheetSheet.FromValues("Notes", new object?[] { "hello" });
        second.EnsureCell(1, 0).Value = 4d;
        second.EnsureCell(1, 1).Formula = "A2*2";
        var cut = RenderSpreadsheet(first, configure: parameters =>
            parameters.Add(spreadsheet => spreadsheet.Sheets, new[] { first, second }));

        var bytes = await cut.InvokeAsync(() => cut.Instance.ExportXlsxAsync());
        using (var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
        {
            Assert.NotNull(archive.GetEntry("xl/workbook.xml"));
            Assert.NotNull(archive.GetEntry("xl/worksheets/sheet1.xml"));
            Assert.NotNull(archive.GetEntry("xl/worksheets/sheet2.xml"));
        }

        var imported = RenderSpreadsheet(rows: 8, columns: 5);
        await imported.InvokeAsync(() => imported.Instance.ImportXlsxAsync(bytes));

        Assert.Equal(2, imported.Instance.CurrentSheets.Count);
        Assert.Equal("Input", imported.Instance.CurrentSheets[0].Name);
        Assert.Equal("Notes", imported.Instance.CurrentSheets[1].Name);
        Assert.Equal("5", imported.Instance.GetCellText("A3"));
        Assert.Equal("SUM(A1:A2)", imported.Instance.ActiveSheet.Find(2, 0)!.Formula);
        Assert.Equal(2, imported.FindAll("[data-slot='spreadsheet-sheet-tab']").Count);

        await imported.InvokeAsync(() => imported.Instance.SwitchSheetAsync(1));
        Assert.Equal("8", imported.Instance.GetCellText("B2"));
    }

    [Fact]
    public async Task Spreadsheet_XlsxImportReadsInlineStringsBooleansAndErrors()
    {
        var sheet = new SpreadsheetSheet("Types");
        sheet.EnsureCell(0, 0).Value = true;
        sheet.EnsureCell(0, 1).Value = "text & <tag>";
        sheet.EnsureCell(0, 2).Formula = "1/0";
        var cut = RenderSpreadsheet(sheet);

        var bytes = await cut.InvokeAsync(() => cut.Instance.ExportXlsxAsync());
        await cut.InvokeAsync(() => cut.Instance.ImportXlsxAsync(bytes));

        Assert.Equal("TRUE", cut.Instance.GetCellText("A1"));
        Assert.Equal("text & <tag>", cut.Instance.GetCellText("B1"));
        Assert.Equal(SpreadsheetErrors.DivideByZero, cut.Instance.GetCellText("C1"));
    }

    [Fact]
    public async Task Spreadsheet_SwitchSheetsKeepsEachTabsData()
    {
        var first = SpreadsheetSheet.FromValues("First", ["one"]);
        var second = SpreadsheetSheet.FromValues("Second", ["two"]);
        var cut = RenderSpreadsheet(first, configure: parameters =>
            parameters.Add(spreadsheet => spreadsheet.Sheets, new[] { first, second }));

        Assert.Equal(2, cut.FindAll("[data-slot='spreadsheet-sheet-tab']").Count);
        await cut.InvokeAsync(() => cut.Instance.SwitchSheetAsync(1));

        Assert.Equal("Second", cut.Instance.ActiveSheet.Name);
        Assert.Equal("two", cut.Find("[data-reference='A1']").TextContent.Trim());
        Assert.Equal("true", cut.FindAll("[data-slot='spreadsheet-sheet-tab']")[1].GetAttribute("aria-selected"));
    }

    [Fact]
    public void Spreadsheet_CircularReferencesReportRefError()
    {
        var sheet = new SpreadsheetSheet("Cycle");
        sheet.EnsureCell(0, 0).Formula = "B1";
        sheet.EnsureCell(0, 1).Formula = "A1";
        var cut = RenderSpreadsheet(sheet);

        Assert.Equal(SpreadsheetErrors.Reference, cut.Instance.GetCellText("A1"));
        Assert.Equal(SpreadsheetErrors.Reference, cut.Instance.GetCellText("B1"));
    }

    [Fact]
    public void Spreadsheet_DivisionByZeroAndUnknownFunctionsAreShownAsErrors()
    {
        var sheet = new SpreadsheetSheet("Errors");
        sheet.EnsureCell(0, 0).Formula = "1/0";
        sheet.EnsureCell(0, 1).Formula = "UNKNOWN(1)";
        var cut = RenderSpreadsheet(sheet);

        Assert.Equal(SpreadsheetErrors.DivideByZero, cut.Instance.GetCellText("A1"));
        Assert.Equal(SpreadsheetErrors.Name, cut.Instance.GetCellText("B1"));
        Assert.Contains("text-destructive", cut.Find("[data-reference='A1'] [data-slot='spreadsheet-cell-value']").ClassName);
    }

    [Fact]
    public void Spreadsheet_FormatsNumbersWithTheConfiguredFormat()
    {
        var sheet = new SpreadsheetSheet("Format");
        var cell = sheet.EnsureCell(0, 0);
        cell.Value = 1234.5d;
        cell.Format = SpreadsheetFormat.Default with { NumberFormat = "N2" };
        var cut = RenderSpreadsheet(sheet);

        Assert.Equal("1,234.50", cut.Instance.GetCellText("A1"));
        Assert.Equal("1,234.50", cut.Find("[data-reference='A1']").TextContent.Trim());
    }

    [Fact]
    public void Spreadsheet_RendersConfiguredColumnWidths()
    {
        var sheet = new SpreadsheetSheet("Widths") { ColumnWidths = [80, 160] };
        var cut = RenderSpreadsheet(sheet);

        Assert.Contains("width: 80px", cut.FindAll("col")[1].GetAttribute("style"));
        Assert.Contains("width: 160px", cut.FindAll("col")[2].GetAttribute("style"));
    }

    [Fact]
    public void SpreadsheetDocs_RendersTheCanonicalPreviewAndThreeExamples()
    {
        var cut = Render<P3SpreadsheetDocs>(parameters => parameters.Add(docs => docs.Slug, "spreadsheet"));

        var grids = cut.FindAll("[data-slot='spreadsheet']");
        Assert.Equal(4, grids.Count);
        Assert.Equal("Quarterly budget", grids[0].GetAttribute("aria-label"));
        Assert.Equal("B5", cut.FindAll("[data-slot='spreadsheet-name-box']")[0].TextContent.Trim());
        Assert.Equal(3, cut.FindAll("h3.docs-example-title").Count);
        Assert.Single(cut.FindAll("[data-slot='spreadsheet-export-csv']"));
    }

    [Fact]
    public void SpreadsheetDocs_ExportAndImportButtonsDriveTheExample()
    {
        var cut = Render<P3SpreadsheetDocs>(parameters => parameters.Add(docs => docs.Slug, "spreadsheet"));

        cut.Find("[data-slot='spreadsheet-export-csv']").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("Region,Total,Active", cut.Find("[data-slot='spreadsheet-export-output']").TextContent));

        cut.Find("[data-slot='spreadsheet-import-csv']").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("Imported the sample CSV", cut.Find("[data-slot='spreadsheet-export-output']").TextContent));
        Assert.Contains("East", cut.FindAll("[data-reference='A2']")[^1].TextContent);
    }
}

/// <summary>Direct tests of the public formula evaluator and reference helper.</summary>
public class SpreadsheetFormulaTests
{
    private static object? Evaluate(string formula, params (string Reference, object? Value)[] values)
    {
        var dictionary = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (reference, value) in values)
        {
            dictionary[reference] = value;
        }

        return SpreadsheetFormula.Evaluate(formula, dictionary);
    }

    [Fact]
    public void Formula_ArithmeticRespectsPrecedenceAndParentheses()
    {
        Assert.Equal(14d, Evaluate("=2+3*4"));
        Assert.Equal(20d, Evaluate("=(2+3)*4"));
        Assert.Equal(-4d, Evaluate("=-2^2"));
        Assert.Equal(2d, Evaluate("=10/5"));
    }

    [Fact]
    public void Formula_ReadsCellReferencesAndAbsoluteMarkers()
    {
        Assert.Equal(7d, Evaluate("=A1+$B$2", ("A1", 3d), ("B2", 4d)));
        Assert.Equal("x", Evaluate("=A1", ("A1", "x")));
    }

    [Fact]
    public void Formula_RangesFeedAggregateFunctions()
    {
        var values = new (string, object?)[] { ("A1", 1d), ("A2", 2d), ("A3", 3d), ("A4", 4d) };
        Assert.Equal(10d, Evaluate("=SUM(A1:A4)", values));
        Assert.Equal(2.5d, Evaluate("=AVERAGE(A1:A4)", values));
        Assert.Equal(1d, Evaluate("=MIN(A1:A4)", values));
        Assert.Equal(4d, Evaluate("=MAX(A1:A4)", values));
        Assert.Equal(4d, Evaluate("=COUNT(A1:A4)", values));
        Assert.Equal(4d, Evaluate("=COUNTA(A1:A4)", values));
    }

    [Fact]
    public void Formula_IfIsLazyAndSupportsBothBranches()
    {
        Assert.Equal("yes", Evaluate("=IF(1>0,\"yes\",\"no\")"));
        Assert.Equal("no", Evaluate("=IF(FALSE,\"yes\",\"no\")"));
        Assert.Equal(5d, Evaluate("=IF(A1,5,10)", ("A1", 1d)));
    }

    [Fact]
    public void Formula_AbsRoundAndConcatWork()
    {
        Assert.Equal(4d, Evaluate("=ABS(-4)"));
        Assert.Equal(3.15d, Evaluate("=ROUND(3.145,2)"));
        Assert.Equal("Hello 3", Evaluate("=CONCAT(\"Hello \",3)"));
        Assert.Equal("ABC", Evaluate("=CONCAT(\"A\",\"B\",\"C\")"));
    }

    [Fact]
    public void Formula_PercentPowerAndConcatenationOperatorsWork()
    {
        Assert.Equal(10d, Evaluate("=100*10%"));
        Assert.Equal(8d, Evaluate("=2^3"));
        Assert.Equal("A1", Evaluate("=\"A\"&1"));
    }

    [Fact]
    public void Formula_ComparisonsReturnBooleans()
    {
        Assert.Equal(true, Evaluate("=3>=3"));
        Assert.Equal(false, Evaluate("=3<>3"));
        Assert.Equal(true, Evaluate("=\"a\"=\"A\""));
    }

    [Fact]
    public void Formula_ErrorsAreTheExcelSpellings()
    {
        Assert.Equal(SpreadsheetErrors.DivideByZero, Evaluate("=1/0"));
        Assert.Equal(SpreadsheetErrors.Name, Evaluate("=NOPE(1)"));
        Assert.Equal(SpreadsheetErrors.Value, Evaluate("=1+\"x\""));
        Assert.Equal(1d, Evaluate("=SUM(1,)"));
    }

    [Fact]
    public void Formula_OutOfRangeReferencesResolveThroughTheCallback()
    {
        var value = SpreadsheetFormula.Evaluate("=A1", _ => SpreadsheetErrors.Reference);
        Assert.Equal(SpreadsheetErrors.Reference, value);
    }

    [Fact]
    public void Formula_StringLiteralsEscapeDoubledQuotes()
    {
        Assert.Equal("a\"b", Evaluate("=\"a\"\"b\""));
    }

    [Fact]
    public void Formula_IfErrorCatchesAnError()
    {
        Assert.Equal("fallback", Evaluate("=IFERROR(1/0,\"fallback\")"));
    }

    [Fact]
    public void Formula_ReferenceHelperParsesAndFormatsA1()
    {
        Assert.True(SpreadsheetReference.TryParse("$AB$12", out var row, out var column));
        Assert.Equal(11, row);
        Assert.Equal(27, column);
        Assert.Equal("AB12", SpreadsheetReference.ToReference(11, 27));
        Assert.False(SpreadsheetReference.TryParse("A0", out _, out _));
        Assert.False(SpreadsheetReference.TryParse("12", out _, out _));
    }

    [Fact]
    public void Formula_EmptyOrMalformedInputReturnsValueError()
    {
        Assert.Equal(SpreadsheetErrors.Value, Evaluate("="));
        Assert.Equal(SpreadsheetErrors.Value, Evaluate("=SUM("));
        Assert.Equal(SpreadsheetErrors.Value, Evaluate("=1+"));
    }
}
