using System.Globalization;
using System.IO.Compression;
using System.Text;
using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins F4/F5: the <c>DataTable</c> footer and group footer aggregate contract, and the CSV/Excel
/// export contract (scopes, quoting, progress and the no-package workbook package).
/// </summary>
[Collection("Localization")]
public class DataTableFooterExportTests : BunitContext
{
    public DataTableFooterExportTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    protected override void Dispose(bool disposing)
    {
        ShadcnLocalizer.UseEnglish();
        base.Dispose(disposing);
    }

    private sealed record Sale(string Id, string Region, string Name, decimal? Amount, int? Quantity);

    private static readonly Sale[] Sales =
    {
        new("1", "North", "Alpha", 10m, 1),
        new("2", "North", "Bravo", 20m, null),
        new("3", "North", "Charlie", 30m, 3),
        new("4", "South", "Delta", 40m, 4),
        new("5", "South", "Echo", 50m, 5),
        new("6", "East", "Foxtrot", 60m, 6),
        new("7", "East", "Golf", 70m, 7),
        new("8", "East", "Hotel", 80m, 8),
    };

    private static RenderFragment<Sale> Text(Func<Sale, string?> value) => sale => builder =>
        builder.AddContent(0, value(sale));

    private static IComparable? Comparable(decimal? value) => value;

    private static IComparable? Comparable(int? value) => value;

    private static DataTableColumn<Sale> NameColumn() => new()
    {
        Id = "name",
        Header = "Name",
        Hideable = false,
        Cell = Text(sale => sale.Name),
        SortKey = sale => sale.Name,
        SearchText = sale => sale.Name,
        ExportValue = sale => sale.Name,
    };

    private static DataTableColumn<Sale> RegionColumn() => new()
    {
        Id = "region",
        Header = "Region",
        Cell = Text(sale => sale.Region),
        SortKey = sale => sale.Region,
        SearchText = sale => sale.Region,
        ExportValue = sale => sale.Region,
        GroupKey = sale => sale.Region,
    };

    private static DataTableColumn<Sale> AmountColumn(
        DataTableAggregate aggregate = DataTableAggregate.None,
        string? format = null,
        string? label = null) => new()
    {
        Id = "amount",
        Header = "Amount",
        Cell = Text(sale => sale.Amount?.ToString(CultureInfo.InvariantCulture)),
        SortKey = sale => Comparable(sale.Amount),
        SearchText = sale => sale.Amount?.ToString(CultureInfo.InvariantCulture),
        ExportValue = sale => sale.Amount,
        Aggregate = aggregate,
        Format = format,
        AggregateLabel = label,
    };

    private static DataTableColumn<Sale> QuantityColumn(DataTableAggregate aggregate = DataTableAggregate.None) => new()
    {
        Id = "quantity",
        Header = "Quantity",
        Cell = Text(sale => sale.Quantity?.ToString(CultureInfo.InvariantCulture)),
        SortKey = sale => Comparable(sale.Quantity),
        SearchText = sale => sale.Quantity?.ToString(CultureInfo.InvariantCulture),
        ExportValue = sale => sale.Quantity,
        Aggregate = aggregate,
    };

    private static DataTableColumn<Sale> ValueColumn(
        string id,
        DataTableAggregate aggregate,
        Func<Sale, object?> value,
        string? format = null) => new()
    {
        Id = id,
        Header = id,
        Sortable = false,
        Cell = Text(sale => value(sale)?.ToString()),
        ExportValue = value,
        Aggregate = aggregate,
        Format = format,
    };

    private static IReadOnlyList<DataTableColumn<Sale>> Columns() =>
    [
        NameColumn(),
        RegionColumn(),
        AmountColumn(DataTableAggregate.Sum, "N0", "Total"),
        QuantityColumn(DataTableAggregate.Count),
    ];

    [Fact]
    public void Footer_ComputesAggregatesOverEveryFilteredRowNotJustThePage()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.ShowFooter, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.PageSize, 3));

        var footer = cut.Find("[data-slot='data-table-footer']");
        var cells = footer.QuerySelectorAll("[data-slot='data-table-footer-cell']");

        Assert.Equal(4, cells.Length);
        Assert.Equal("Total 360", cells[2].TextContent.Trim());
        Assert.Equal("7", cells[3].TextContent.Trim());
        Assert.Equal("sum", cells[2].GetAttribute("data-aggregate"));
        Assert.Equal("Sum of Amount", cells[2].GetAttribute("aria-label"));
        Assert.Equal("Count of Quantity", cells[3].GetAttribute("aria-label"));
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public void Footer_SkipsNullValuesForSumAverageAndCount()
    {
        Sale[] items =
        [
            new("1", "North", "Alpha", 10m, 1),
            new("2", "North", "Bravo", null, 2),
            new("3", "North", "Charlie", 30m, null),
        ];

        var columns = new[]
        {
            NameColumn(),
            ValueColumn("sum", DataTableAggregate.Sum, sale => sale.Amount),
            ValueColumn("average", DataTableAggregate.Average, sale => sale.Amount),
            ValueColumn("count", DataTableAggregate.Count, sale => sale.Amount),
        };

        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, items)
            .Add(table => table.Columns, columns)
            .Add(table => table.ShowFooter, true)
            .Add(table => table.ShowToolbar, false));

        var saleSum = cut.Find("tfoot [data-slot='data-table-footer-cell'][data-aggregate='sum']");
        var average = cut.FindAll("tfoot [data-slot='data-table-footer-cell']")[2];
        var count = cut.FindAll("tfoot [data-slot='data-table-footer-cell']")[3];

        Assert.Equal("40", saleSum.TextContent.Trim());
        Assert.Equal("20", average.TextContent.Trim());
        Assert.Equal("2", count.TextContent.Trim());
    }

    [Fact]
    public void Footer_RendersEmptyAggregatesForEmptyData()
    {
        var columns = new[]
        {
            NameColumn(),
            ValueColumn("sum", DataTableAggregate.Sum, sale => sale.Amount),
            ValueColumn("count", DataTableAggregate.Count, sale => sale.Amount),
        };

        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Array.Empty<Sale>())
            .Add(table => table.Columns, columns)
            .Add(table => table.ShowFooter, true)
            .Add(table => table.ShowToolbar, false));

        var cells = cut.FindAll("tfoot [data-slot='data-table-footer-cell']");
        Assert.Equal(3, cells.Count);
        Assert.Equal(string.Empty, cells[1].TextContent.Trim());
        Assert.Equal("0", cells[2].TextContent.Trim());
    }

    [Fact]
    public void Footer_MinAndMaxUseTheTableValueComparer()
    {
        Sale[] items =
        [
            new("1", "North", "Alpha", 2.5m, null),
            new("2", "North", "Bravo", -5m, null),
            new("3", "North", "Charlie", 10m, null),
        ];

        var columns = new[]
        {
            NameColumn(),
            ValueColumn("min", DataTableAggregate.Min, sale => sale.Amount),
            ValueColumn("max", DataTableAggregate.Max, sale => sale.Amount),
        };

        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, items)
            .Add(table => table.Columns, columns)
            .Add(table => table.ShowFooter, true)
            .Add(table => table.ShowToolbar, false));

        var cells = cut.FindAll("tfoot [data-slot='data-table-footer-cell']");
        Assert.Equal("-5", cells[1].TextContent.Trim());
        Assert.Equal("10", cells[2].TextContent.Trim());
    }

    [Fact]
    public void Footer_FormatsAggregatesWithTheCurrentCulture()
    {
        ShadcnLocalizer.Culture = CultureInfo.GetCultureInfo("de-DE");
        Sale[] items = [new("1", "North", "Alpha", 1234.5m, 1)];
        var columns = new[]
        {
            NameColumn(),
            ValueColumn("sum", DataTableAggregate.Sum, sale => sale.Amount, "N1"),
        };

        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, items)
            .Add(table => table.Columns, columns)
            .Add(table => table.ShowFooter, true)
            .Add(table => table.ShowToolbar, false));

        var sum = cut.Find("tfoot [data-slot='data-table-footer-cell'][data-aggregate='sum']");
        Assert.Equal("1.234,5", sum.TextContent.Trim());
    }

    [Fact]
    public void Footer_AlignsWithSelectionAndExpansionCells()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, new[] { RegionColumn(), AmountColumn(DataTableAggregate.Sum) })
            .Add(table => table.RowId, sale => sale.Id)
            .Add(table => table.RowDetail, sale => builder => builder.AddContent(0, "detail"))
            .Add(table => table.ShowFooter, true)
            .Add(table => table.ShowToolbar, false));

        var cells = cut.FindAll("tfoot [data-slot='data-table-footer-cell']");
        Assert.Equal(4, cells.Count);
        Assert.Equal(string.Empty, cells[0].TextContent.Trim());
        Assert.Equal(string.Empty, cells[1].TextContent.Trim());
        Assert.Equal("360", cells[3].TextContent.Trim());
        Assert.Equal("Sum of Amount", cells[3].GetAttribute("aria-label"));
    }

    [Fact]
    public void Footer_CustomTemplateReplacesTheAggregateCellsWithOneFullWidthCell()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.ShowFooter, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.FooterTemplate, builder => builder.AddContent(0, "Custom footer")));

        var cells = cut.FindAll("tfoot [data-slot='data-table-footer-cell']");
        Assert.Single(cells);
        Assert.Equal("Custom footer", cells[0].TextContent.Trim());
        Assert.Equal("4", cells[0].GetAttribute("colspan"));
    }

    [Fact]
    public void Footer_IsAbsentByDefault()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns()));

        Assert.Empty(cut.FindAll("tfoot"));
        Assert.Empty(cut.FindAll("[data-slot='data-table-footer']"));
    }

    [Fact]
    public void GroupFooter_ScopesAggregatesToEachGroup()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.Grouping, new[] { "region" })
            .Add(table => table.ShowGroupFooter, true)
            .Add(table => table.ShowFooter, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var groupFooters = cut.FindAll("[data-slot='data-table-group-footer']");
        Assert.Equal(3, groupFooters.Count);

        var north = groupFooters.First(row => row.GetAttribute("data-group") == "North");
        var south = groupFooters.First(row => row.GetAttribute("data-group") == "South");
        var east = groupFooters.First(row => row.GetAttribute("data-group") == "East");

        Assert.Contains("Total 60", north.TextContent);
        Assert.Contains("Total 90", south.TextContent);
        Assert.Contains("Total 210", east.TextContent);
        Assert.Contains("2", north.QuerySelectorAll("[data-slot='data-table-footer-cell']")[3].TextContent);
    }

    [Fact]
    public void GroupFooter_FollowsCollapseAndExpandAndNeedsItsFlag()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.Grouping, new[] { "region" })
            .Add(table => table.ShowGroupFooter, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Equal(3, cut.FindAll("[data-slot='data-table-group-footer']").Count);

        cut.Find("button[aria-label='Collapse group North']").Click();
        Assert.Empty(cut.FindAll("[data-slot='data-table-group-footer'][data-group='North']"));
        Assert.Equal(2, cut.FindAll("[data-slot='data-table-group-footer']").Count);

        cut.Find("button[aria-label='Expand group North']").Click();
        Assert.Single(cut.FindAll("[data-slot='data-table-group-footer'][data-group='North']"));

        var withoutFlag = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.Grouping, new[] { "region" })
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));
        Assert.Empty(withoutFlag.FindAll("[data-slot='data-table-group-footer']"));
    }

    [Fact]
    public async Task Csv_QuotesCommasQuotesAndNewlinesPerRfc4180()
    {
        Sale[] items =
        [
            new("1", "North", "Doe, \"Jane\"", 10m, 1),
        ];
        var columns = new[]
        {
            NameColumn(),
            new DataTableColumn<Sale>
            {
                Id = "note",
                Header = "Note",
                Cell = Text(_ => "line1\nline2"),
                ExportValue = _ => "line1\nline2",
            },
        };

        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, items)
            .Add(table => table.Columns, columns)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var csv = await cut.Instance.ExportToCsvAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.StartsWith("Name,Note\r\n", csv);
        Assert.Contains("\"Doe, \"\"Jane\"\"\"", csv);
        Assert.Contains("\"line1\nline2\"", csv);
        Assert.EndsWith("\r\n", csv);
    }

    [Fact]
    public async Task Csv_PageScopeExportsOnlyTheCurrentPage()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.PageSize, 3)
            .Add(table => table.ShowToolbar, false));

        var first = await cut.Instance.ExportToCsvAsync(new DataTableExportOptions
        {
            Scope = DataTableExportScope.Page,
            IncludeHeaders = true,
        }, Xunit.TestContext.Current.CancellationToken);

        var firstLines = first.TrimEnd('\r', '\n').Split("\r\n");
        Assert.Equal(4, firstLines.Length);
        Assert.StartsWith("Alpha,North,10,1", firstLines[1]);

        cut.Find("button[aria-label='Go to next page']").Click();
        var second = await cut.Instance.ExportToCsvAsync(new DataTableExportOptions
        {
            Scope = DataTableExportScope.Page,
        }, Xunit.TestContext.Current.CancellationToken);
        var secondLines = second.TrimEnd('\r', '\n').Split("\r\n");

        Assert.Equal(4, secondLines.Length);
        Assert.StartsWith("Delta,South,40,4", secondLines[1]);
    }

    [Fact]
    public async Task Csv_AllScopeExportsEveryFilteredRowAcrossPages()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.PageSize, 3)
            .Add(table => table.ShowToolbar, false));

        var csv = await cut.Instance.ExportToCsvAsync(new DataTableExportOptions
        {
            Scope = DataTableExportScope.All,
        }, Xunit.TestContext.Current.CancellationToken);
        var lines = csv.TrimEnd('\r', '\n').Split("\r\n");

        Assert.Equal(9, lines.Length);
        Assert.StartsWith("Hotel,East,80,8", lines[^1]);
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public async Task Csv_CanOmitHeadersAndFallsBackToSortKeyThenEmpty()
    {
        Sale[] items = [Sales[0]];
        var columns = new[]
        {
            new DataTableColumn<Sale>
            {
                Id = "name",
                Header = "Name",
                Cell = Text(sale => sale.Name),
                ExportValue = sale => sale.Name,
            },
            new DataTableColumn<Sale>
            {
                Id = "region",
                Header = "Region",
                Cell = Text(sale => sale.Region),
                SortKey = sale => sale.Region,
            },
            new DataTableColumn<Sale>
            {
                Id = "note",
                Header = "Note",
                Cell = Text(_ => "not exported"),
            },
        };

        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, items)
            .Add(table => table.Columns, columns)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var csv = await cut.Instance.ExportToCsvAsync(new DataTableExportOptions
        {
            IncludeHeaders = false,
        }, Xunit.TestContext.Current.CancellationToken);

        Assert.StartsWith("Alpha,North,\r\n", csv);
    }

    [Fact]
    public async Task Csv_UsesInvariantNumbersRegardlessOfTheUiCulture()
    {
        ShadcnLocalizer.Culture = CultureInfo.GetCultureInfo("de-DE");
        Sale[] items = [new("1", "North", "Alpha", 1234.5m, 1)];

        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, items)
            .Add(table => table.Columns, new[] { NameColumn(), AmountColumn() })
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var csv = await cut.Instance.ExportToCsvAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.Contains("Alpha,1234.5\r\n", csv);
        Assert.DoesNotContain("1234,5", csv);
    }

    [Fact]
    public async Task Csv_ExportsOnlyVisibleColumns()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.ShowToolbar, true));

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        cut.FindAll("[data-slot='dropdown-menu-checkbox-item']")
            .First(item => item.TextContent.Contains("region"))
            .Click();

        var csv = await cut.Instance.ExportToCsvAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.StartsWith("Name,Amount,Quantity\r\n", csv);
        Assert.DoesNotContain("Region", csv);
    }

    [Fact]
    public async Task Excel_ProducesAZipWorkbookWithTypedCells()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, new[] { NameColumn(), RegionColumn(), AmountColumn() })
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.PageSize, 3));

        var bytes = await cut.Instance.ExportToExcelAsync(new DataTableExportOptions
        {
            Scope = DataTableExportScope.All,
            SheetName = "Sales",
        }, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(0x50, bytes[0]);
        Assert.Equal(0x4B, bytes[1]);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            DataTableExportOptions.ExcelContentType);

        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.NotNull(archive.GetEntry("[Content_Types].xml"));
        Assert.NotNull(archive.GetEntry("_rels/.rels"));
        Assert.NotNull(archive.GetEntry("xl/workbook.xml"));
        Assert.NotNull(archive.GetEntry("xl/_rels/workbook.xml.rels"));

        var sheet = ReadEntry(archive, "xl/worksheets/sheet1.xml");
        Assert.Contains("xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"", sheet);
        Assert.Contains("Name", sheet);
        Assert.Contains("Alpha", sheet);
        Assert.Contains("<v>10</v>", sheet);
        Assert.Equal(9, sheet.Split("<row ").Length - 1);
    }

    [Fact]
    public async Task Excel_ScopePageExportsOnePageAndAllExportsEveryRow()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, new[] { NameColumn(), AmountColumn() })
            .Add(table => table.PageSize, 3)
            .Add(table => table.ShowToolbar, false));

        var page = await cut.Instance.ExportToExcelAsync(new DataTableExportOptions
        {
            Scope = DataTableExportScope.Page,
        }, Xunit.TestContext.Current.CancellationToken);
        var all = await cut.Instance.ExportToExcelAsync(new DataTableExportOptions
        {
            Scope = DataTableExportScope.All,
        }, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(4, CountSheetRows(page));
        Assert.Equal(9, CountSheetRows(all));
    }

    [Fact]
    public async Task Export_ReportsPageRowAndCompletedProgress()
    {
        var events = new List<DataTableExportProgress>();
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns())
            .Add(table => table.PageSize, 3)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ExportProgress, progress => events.Add(progress)));

        await cut.Instance.ExportToCsvAsync(new DataTableExportOptions
        {
            Scope = DataTableExportScope.All,
        }, Xunit.TestContext.Current.CancellationToken);

        Assert.NotEmpty(events);
        Assert.Equal(DataTableExportPhase.Page, events[0].Phase);
        Assert.Equal(3, events[0].Total);
        Assert.Equal(DataTableExportFormat.Csv, events[0].Format);
        Assert.Contains(events, entry => entry.Phase == DataTableExportPhase.Row && entry.Current == 8 && entry.Total == 8);
        Assert.Equal(DataTableExportPhase.Completed, events[^1].Phase);
        Assert.Equal(8, events[^1].Current);
        Assert.Equal(8, events[^1].Total);
        Assert.Equal(1d, events[^1].Fraction);
    }

    [Fact]
    public async Task Export_InLoadDataModeUsesTheSuppliedServerPage()
    {
        var calls = new List<DataTableLoadDataArgs>();
        var page = Sales.Take(3).ToArray();

        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, page)
            .Add(table => table.Columns, Columns())
            .Add(table => table.PageSize, 3)
            .Add(table => table.TotalCount, 8)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.LoadData, args => calls.Add(args)));

        Assert.Single(calls);

        var csv = await cut.Instance.ExportToCsvAsync(new DataTableExportOptions
        {
            Scope = DataTableExportScope.All,
        }, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(4, csv.TrimEnd('\r', '\n').Split("\r\n").Length);
        Assert.Single(calls);
    }

    [Fact]
    public async Task Export_HonoursCancellation()
    {
        var cut = Render<DataTable<Sale>>(parameters => parameters
            .Add(table => table.Items, Sales)
            .Add(table => table.Columns, Columns()));

        using var source = CancellationTokenSource.CreateLinkedTokenSource(Xunit.TestContext.Current.CancellationToken);
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => cut.Instance.ExportToCsvAsync(null, source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => cut.Instance.ExportToExcelAsync(null, source.Token));
    }

    private static string ReadEntry(ZipArchive archive, string name)
    {
        var entry = archive.GetEntry(name);
        Assert.NotNull(entry);
        using var reader = new StreamReader(entry!.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static int CountSheetRows(byte[] workbook)
    {
        using var archive = new ZipArchive(new MemoryStream(workbook), ZipArchiveMode.Read);
        var sheet = ReadEntry(archive, "xl/worksheets/sheet1.xml");
        return sheet.Split("<row ").Length - 1;
    }
}
