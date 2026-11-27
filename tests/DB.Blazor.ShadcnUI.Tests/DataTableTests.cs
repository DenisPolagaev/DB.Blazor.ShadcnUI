using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Data Table behaviour: the <c>Table</c> slot contract, the sort/filter/page/selection/
/// visibility state machine and the port-only <c>data-table*</c> markers. The component replaces
/// TanStack Table, so every assertion is expressed on rendered markup, not on library internals.
/// </summary>
public class DataTableTests : BunitContext
{
    public DataTableTests()
    {
        // The dropdown menu and native select primitives import the JS module.
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    private sealed record Payment(string Id, string Status, string Email, int Amount);

    private static readonly Payment[] Payments =
    {
        new("1", "success", "ken99@example.com", 316),
        new("2", "success", "Abe45@example.com", 242),
        new("3", "processing", "Monserrat44@example.com", 837),
        new("4", "success", "Silas22@example.com", 874),
        new("5", "failed", "carmella@example.com", 721),
    };

    private static IReadOnlyList<DataTableColumn<Payment>> CreateColumns() => new[]
    {
        new DataTableColumn<Payment>
        {
            Id = "status",
            Header = "Status",
            Hideable = false,
            Cell = payment => builder => builder.AddContent(0, payment.Status),
            SearchText = payment => payment.Status,
        },
        new DataTableColumn<Payment>
        {
            Id = "email",
            Header = "Email",
            Cell = payment => builder => builder.AddContent(0, payment.Email.ToLowerInvariant()),
            SortKey = payment => payment.Email,
            SearchText = payment => payment.Email,
        },
        new DataTableColumn<Payment>
        {
            Id = "amount",
            Header = "Amount",
            Cell = payment => builder => builder.AddContent(0, payment.Amount.ToString()),
            SortKey = payment => payment.Amount,
            SearchText = payment => payment.Amount.ToString(),
        },
    };

    [Fact]
    public void DataTable_RendersHeadersAndPageRowsThroughTheTableSlots()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        Assert.NotNull(cut.Find("[data-slot='data-table']"));
        Assert.NotNull(cut.Find("[data-slot='data-table-toolbar']"));
        Assert.NotNull(cut.Find("[data-slot='data-table-pagination']"));
        Assert.NotNull(cut.Find("[data-slot='table']"));
        Assert.NotNull(cut.Find("[data-slot='table-header']"));
        Assert.NotNull(cut.Find("[data-slot='table-body']"));

        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Equal(3, heads.Count);
        Assert.All(heads, head => Assert.Equal("col", head.GetAttribute("scope")));
        Assert.Equal("Status", heads[0].TextContent.Trim());
        Assert.Equal("Email", heads[1].TextContent.Trim());
        Assert.Equal("Amount", heads[2].TextContent.Trim());

        var rows = cut.FindAll("tbody [data-slot='table-row']");
        Assert.Equal(5, rows.Count);
        Assert.Equal(3, rows[0].QuerySelectorAll("[data-slot='table-cell']").Length);
        Assert.Contains("ken99@example.com", rows[0].TextContent);
        Assert.Equal("success", rows[0].QuerySelectorAll("[data-slot='table-cell']")[0].TextContent.Trim());
        Assert.Equal("316", rows[0].QuerySelectorAll("[data-slot='table-cell']")[2].TextContent.Trim());
    }

    [Fact]
    public void DataTable_HeaderSortCyclesAscendingDescendingThenNone()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        // Only columns with a SortKey get the button; Status has none.
        Assert.Empty(cut.FindAll("button[aria-label='Sort by Status']"));

        cut.Find("button[aria-label='Sort by Email']").Click();
        Assert.Equal("ascending", cut.FindAll("[data-slot='table-head']")[1].GetAttribute("aria-sort"));
        Assert.Equal("abe45@example.com", cut.FindAll("tbody [data-slot='table-cell']")[1].TextContent.Trim());

        cut.Find("button[aria-label='Sort by Email']").Click();
        Assert.Equal("descending", cut.FindAll("[data-slot='table-head']")[1].GetAttribute("aria-sort"));
        Assert.Equal("silas22@example.com", cut.FindAll("tbody [data-slot='table-cell']")[1].TextContent.Trim());

        cut.Find("button[aria-label='Sort by Email']").Click();
        Assert.Equal("none", cut.FindAll("[data-slot='table-head']")[1].GetAttribute("aria-sort"));
        Assert.Equal("ken99@example.com", cut.FindAll("tbody [data-slot='table-cell']")[1].TextContent.Trim());
    }

    [Fact]
    public void DataTable_SortsNumericColumnsNumerically()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        cut.Find("button[aria-label='Sort by Amount']").Click();
        Assert.Equal("242", cut.FindAll("tbody [data-slot='table-cell']")[2].TextContent.Trim());

        cut.Find("button[aria-label='Sort by Amount']").Click();
        Assert.Equal("874", cut.FindAll("tbody [data-slot='table-cell']")[2].TextContent.Trim());
    }

    [Fact]
    public void DataTable_FilterNarrowsRowsAndShowsTheEmptyRow()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        cut.Find("input[data-slot='input']").Input("CARMELLA");
        var rows = cut.FindAll("tbody [data-slot='table-row']");
        Assert.Single(rows);
        Assert.Equal("carmella@example.com", rows[0].QuerySelectorAll("[data-slot='table-cell']")[1].TextContent.Trim());

        // The filter runs across every column with SearchText, so the status matches too.
        cut.Find("input[data-slot='input']").Input("processing");
        Assert.Single(cut.FindAll("tbody [data-slot='table-row']"));

        cut.Find("input[data-slot='input']").Input("zzz");
        var emptyRows = cut.FindAll("tbody [data-slot='table-row']");
        Assert.Single(emptyRows);
        var emptyCell = emptyRows[0].QuerySelector("[data-slot='table-cell']");
        Assert.NotNull(emptyCell);
        Assert.Equal("No results.", emptyCell!.TextContent.Trim());
        Assert.Equal("3", emptyCell.GetAttribute("colspan"));

        cut.Find("input[data-slot='input']").Input(string.Empty);
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
    }

    [Fact]
    public void DataTable_PaginatesAndReportsThePageInfo()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2));

        Assert.Equal(2, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.True(cut.Find("button[aria-label='Go to first page']").HasAttribute("disabled"));
        Assert.True(cut.Find("button[aria-label='Go to previous page']").HasAttribute("disabled"));
        Assert.False(cut.Find("button[aria-label='Go to next page']").HasAttribute("disabled"));

        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Contains("Page 2 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.False(cut.Find("button[aria-label='Go to previous page']").HasAttribute("disabled"));

        cut.Find("button[aria-label='Go to last page']").Click();
        Assert.Contains("Page 3 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Single(cut.FindAll("tbody [data-slot='table-row']"));
        Assert.True(cut.Find("button[aria-label='Go to next page']").HasAttribute("disabled"));
        Assert.True(cut.Find("button[aria-label='Go to last page']").HasAttribute("disabled"));

        cut.Find("button[aria-label='Go to first page']").Click();
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);

        // Filtering resets the page index, like TanStack's autoResetPageIndex.
        cut.Find("button[aria-label='Go to last page']").Click();
        cut.Find("input[data-slot='input']").Input("example.com");
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public void DataTable_RowsPerPageSelectChangesThePageAndResetsIt()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.PageSizeOptions, new[] { 2, 3, 5 }));

        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Contains("Page 2 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);

        Assert.Equal(3, cut.FindAll("option[data-slot='native-select-option']").Count);

        var select = cut.Find("select[data-slot='native-select']");
        select.Change("5");

        Assert.Contains("Page 1 of 1", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.True(cut.Find("button[aria-label='Go to next page']").HasAttribute("disabled"));
    }

    [Fact]
    public void DataTable_SelectionTogglesRowsAndThePageHeader()
    {
        IReadOnlySet<string>? selection = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        Assert.NotNull(cut.Find("button[aria-label='Select all']"));
        Assert.Equal(5, cut.FindAll("button[aria-label='Select row']").Count);
        Assert.Contains("0 of 5 row(s) selected.", cut.Find("[data-slot='data-table-pagination']").TextContent);

        cut.FindAll("button[aria-label='Select row']")[0].Click();
        Assert.NotNull(selection);
        Assert.Contains("1", selection!);
        Assert.Contains("1 of 5 row(s) selected.", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal("selected", cut.FindAll("tbody [data-slot='table-row']")[0].GetAttribute("data-state"));
        Assert.Equal("mixed", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));

        cut.Find("button[aria-label='Select all']").Click();
        Assert.Equal(5, selection!.Count);
        Assert.Contains("5 of 5 row(s) selected.", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal("true", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));
        Assert.All(
            cut.FindAll("tbody [data-slot='table-row']"),
            row => Assert.Equal("selected", row.GetAttribute("data-state")));

        cut.Find("button[aria-label='Select all']").Click();
        Assert.Empty(selection!);
        Assert.Contains("0 of 5 row(s) selected.", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal("false", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));
    }

    [Fact]
    public void DataTable_SelectionOnlyCoversTheCurrentPage()
    {
        IReadOnlySet<string>? selection = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.PageSize, 2)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        cut.Find("button[aria-label='Select all']").Click();
        Assert.Equal(2, selection!.Count);

        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Equal("false", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));
        Assert.Contains("2 of 5 row(s) selected.", cut.Find("[data-slot='data-table-pagination']").TextContent);

        cut.Find("button[aria-label='Select all']").Click();
        Assert.Equal(4, selection!.Count);
    }

    [Fact]
    public void DataTable_ViewDropdownTogglesColumnVisibility()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();

        var items = cut.FindAll("[data-slot='dropdown-menu-checkbox-item']");
        Assert.Equal(2, items.Count);
        Assert.Equal("email", items[0].TextContent.Trim());
        Assert.Equal("amount", items[1].TextContent.Trim());

        items[0].Click();

        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Equal(2, heads.Count);
        Assert.DoesNotContain(heads, head => head.TextContent.Contains("Email"));

        var firstRowCells = cut.FindAll("tbody [data-slot='table-row']")[0].QuerySelectorAll("[data-slot='table-cell']");
        Assert.Equal(2, firstRowCells.Length);
    }

    [Fact]
    public void DataTable_ConsumerClassMergesWithTheWrapper()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Class, "mt-6"));

        var root = cut.Find("[data-slot='data-table']");
        Assert.Contains("mt-6", root.ClassName);
        Assert.Contains("w-full", root.ClassName);
    }

    [Fact]
    public void DataTable_WithoutRowIdThereIsNoSelectionColumn()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        Assert.Empty(cut.FindAll("[role='checkbox']"));
        Assert.Empty(cut.FindAll("button[aria-label='Select all']"));
        Assert.DoesNotContain("row(s) selected", cut.Find("[data-slot='data-table-pagination']").TextContent);

        var disabled = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.Selectable, false));

        Assert.Empty(disabled.FindAll("[role='checkbox']"));
    }

    [Fact]
    public void DataTable_EmptyItemsRenderTheEmptyRowAcrossEveryColumn()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Array.Empty<Payment>())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id));

        var rows = cut.FindAll("tbody [data-slot='table-row']");
        Assert.Single(rows);
        var cell = rows[0].QuerySelector("[data-slot='table-cell']");
        Assert.Equal("No results.", cell!.TextContent.Trim());
        Assert.Equal("4", cell.GetAttribute("colspan"));
    }

    [Fact]
    public void DataTable_RespectsInitialColumnVisibility()
    {
        var columns = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "email",
                Header = "Email",
                Visible = false,
                Cell = payment => builder => builder.AddContent(0, payment.Email),
                SearchText = payment => payment.Email,
            },
            new DataTableColumn<Payment>
            {
                Id = "amount",
                Header = "Amount",
                Cell = payment => builder => builder.AddContent(0, payment.Amount.ToString()),
            },
        };

        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, columns));

        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Single(heads);
        Assert.Equal("Amount", heads[0].TextContent.Trim());
    }
}
