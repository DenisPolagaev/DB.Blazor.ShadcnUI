using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components.Web;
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
    public async Task DataTable_ColumnHeaderMenuSortsAscendingDescendingAndHidesTheColumn()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        // Only columns with a SortKey get the shadcn column-header menu; Status has none.
        Assert.Empty(cut.FindAll("th[data-column-id='status'] [data-slot='dropdown-menu-trigger']"));
        Assert.NotNull(cut.Find("th[data-column-id='email'] [data-slot='dropdown-menu-trigger']"));

        cut.Find("th[data-column-id='email'] [data-slot='dropdown-menu-trigger']").Click();
        var items = cut.FindAll("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
            .Select(item => item.TextContent.Trim())
            .ToArray();
        Assert.Equal(new[] { "Asc", "Desc", "Pin to start", "Pin to end", "Autosize column", "Hide" }, items);
        await cut.FindAll("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
            .First(item => item.TextContent.Trim() == "Asc")
            .ClickAsync();

        Assert.Equal("ascending", cut.FindAll("[data-slot='table-head']")[1].GetAttribute("aria-sort"));
        Assert.Equal("abe45@example.com", cut.FindAll("tbody [data-slot='table-cell']")[1].TextContent.Trim());
        Assert.Contains("rotate-180", cut.Find("th[data-column-id='email'] [data-slot='dropdown-menu-trigger'] svg").GetAttribute("class") ?? string.Empty);

        await DataTableTestHelpers.SortDescending(cut, "email");
        Assert.Equal("descending", cut.FindAll("[data-slot='table-head']")[1].GetAttribute("aria-sort"));
        Assert.Equal("silas22@example.com", cut.FindAll("tbody [data-slot='table-cell']")[1].TextContent.Trim());
        Assert.DoesNotContain("rotate-180", cut.Find("th[data-column-id='email'] [data-slot='dropdown-menu-trigger'] svg").GetAttribute("class") ?? string.Empty);

        // Choosing a direction without clearing keeps the sort (shadcn's DataTableColumnHeader has
        // no "no sort" item).
        await DataTableTestHelpers.SortDescending(cut, "email");
        Assert.Equal("descending", cut.FindAll("[data-slot='table-head']")[1].GetAttribute("aria-sort"));

        // The Hide item hides the column, like column.toggleVisibility(false).
        await DataTableTestHelpers.HideColumn(cut, "email");
        Assert.Empty(cut.FindAll("th[data-column-id='email']"));
        Assert.Equal(new[] { "status", "amount" }, cut.FindAll("th[data-column-id]").Select(head => head.GetAttribute("data-column-id")).ToArray());
    }

    [Fact]
    public void DataTable_ColumnHeaderMenuOmitsHideForNonHideableColumns()
    {
        var columns = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "email",
                Header = "Email",
                Hideable = false,
                Cell = payment => builder => builder.AddContent(0, payment.Email),
                SortKey = payment => payment.Email,
            },
        };
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, columns)
            .Add(table => table.ShowToolbar, false));

        cut.Find("th[data-column-id='email'] [data-slot='dropdown-menu-trigger']").Click();
        Assert.Equal(
            new[] { "Asc", "Desc", "Pin to start", "Pin to end", "Autosize column" },
            cut.FindAll("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
                .Select(item => item.TextContent.Trim())
                .ToArray());
    }

    [Fact]
    public async Task DataTable_SortsNumericColumnsNumerically()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        await DataTableTestHelpers.SortAscending(cut, "amount");
        Assert.Equal("242", cut.FindAll("tbody [data-slot='table-cell']")[2].TextContent.Trim());

        await DataTableTestHelpers.SortDescending(cut, "amount");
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
    public void DataTable_SelectAllCoversTheCurrentPage()
    {
        IReadOnlySet<string>? selection = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.PageSize, 2)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        // The header checkbox selects the rows of the current page only, like shadcn's
        // toggleAllPageRowsSelected.
        cut.Find("button[aria-label='Select all']").Click();
        Assert.Equal(2, selection!.Count);
        Assert.Contains("1", selection);
        Assert.Contains("2", selection);
        Assert.Contains("2 of 5 row(s) selected.", cut.Find("[data-slot='data-table-pagination']").TextContent);

        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Equal("false", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));
        Assert.Contains("2 of 5 row(s) selected.", cut.Find("[data-slot='data-table-pagination']").TextContent);

        cut.Find("button[aria-label='Select all']").Click();
        Assert.Equal(4, selection!.Count);
        Assert.Contains("3", selection);
        Assert.Contains("4", selection);
        Assert.Equal("true", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));

        // Clearing the header again only clears the page it belongs to.
        cut.Find("button[aria-label='Select all']").Click();
        Assert.Equal(2, selection!.Count);
        Assert.Contains("1", selection);
        Assert.Contains("2", selection);

        cut.Find("button[aria-label='Go to previous page']").Click();
        Assert.Equal("true", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));
    }

    [Fact]
    public void DataTable_ViewDropdownTogglesColumnVisibility()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns()));

        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();

        var items = cut.FindAll("[data-slot='dropdown-menu-checkbox-item']");
        Assert.Equal(2, items.Count);
        Assert.Equal("Email", items[0].TextContent.Trim());
        Assert.Equal("Amount", items[1].TextContent.Trim());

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

    [Fact]
    public async Task DataTable_HeaderMenuSortReplacesThePreviousColumn()
    {
        var sortings = new List<IReadOnlyList<DataTableSortDescriptor>>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateSortableColumns())
            .Add(table => table.SortingChanged, descriptors => sortings.Add(descriptors)));

        await DataTableTestHelpers.SortAscending(cut, "status");
        Assert.Single(sortings[^1]);
        Assert.Equal("status", sortings[^1][0].ColumnId);
        Assert.Equal(DataTableSortDirection.Ascending, sortings[^1][0].Direction);

        await DataTableTestHelpers.SortDescending(cut, "amount");
        var descriptor = Assert.Single(sortings[^1]);
        Assert.Equal("amount", descriptor.ColumnId);
        Assert.Equal(DataTableSortDirection.Descending, descriptor.Direction);

        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Null(heads[0].GetAttribute("aria-sort"));
        Assert.Equal("descending", heads[2].GetAttribute("aria-sort"));
        Assert.Equal("874", cut.FindAll("tbody [data-slot='table-cell']")[2].TextContent.Trim());
    }

    [Fact]
    public void DataTable_TextColumnFilterNarrowsOneColumnAndReportsTheState()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateFilterColumns())
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        var input = cut.Find("input[aria-label='Filter Email']");
        input.Input("ken");

        Assert.Single(cut.FindAll("tbody [data-slot='table-row']"));
        Assert.Single(filters[^1]);
        Assert.Equal("email", filters[^1][0].ColumnId);
        Assert.Equal(new[] { "ken" }, filters[^1][0].Values);

        input = cut.Find("input[aria-label='Filter Email']");
        input.Input(string.Empty);
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Empty(cut.FindAll("button[aria-label='Reset filters']"));

        input = cut.Find("input[aria-label='Filter Email']");
        input.Input("ken");
        cut.Find("button[aria-label='Reset filters']").Click();
        Assert.Empty(filters[^1]);
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Empty(cut.FindAll("button[aria-label='Reset filters']"));
    }

    [Fact]
    public void DataTable_FacetedFilterShowsCountsMultiSelectsAndClears()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateFilterColumns())
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        cut.Find("[data-slot='popover-trigger']").Click();

        Assert.Equal(3, cut.FindAll("[data-slot='command-item']").Count);
        Assert.Contains("1", cut.Find("[data-facet-value='failed']").TextContent);
        Assert.Contains("1", cut.Find("[data-facet-value='processing']").TextContent);
        Assert.Contains("3", cut.Find("[data-facet-value='success']").TextContent);

        cut.Find("[data-facet-value='failed']").Click();
        Assert.Single(cut.FindAll("tbody [data-slot='table-row']"));
        Assert.Contains("carmella@example.com", cut.Find("[data-slot='table-body']").TextContent);

        // The column's own filter is excluded from its facet counts.
        Assert.Contains("3", cut.Find("[data-facet-value='success']").TextContent);

        cut.Find("[data-facet-value='success']").Click();
        Assert.Equal(4, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Single(filters[^1]);
        Assert.Equal("status", filters[^1][0].ColumnId);
        Assert.Equal(new[] { "failed", "success" }, filters[^1][0].Values.ToArray());
        var trigger = cut.Find("button[data-facet-column='status']");
        Assert.Contains("failed", trigger.TextContent);
        Assert.Contains("success", trigger.TextContent);

        cut.FindAll("[data-slot='command-item']")
            .First(item => item.TextContent.Contains("Clear filters"))
            .Click();
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Empty(filters[^1]);
    }

    [Fact]
    public void DataTable_FacetedFilterHandlesEmptyFacetsAndDisabledColumns()
    {
        var emptyFacets = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "status",
                Header = "Status",
                FilterKind = DataTableColumnFilterKind.Faceted,
                FacetKey = _ => null,
                Cell = payment => builder => builder.AddContent(0, payment.Status),
            },
        };

        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, emptyFacets)
            .Add(table => table.ShowGlobalFilter, false));

        cut.Find("[data-slot='popover-trigger']").Click();
        Assert.Empty(cut.FindAll("[data-slot='command-item']"));
        Assert.Contains("No results found.", cut.Find("[data-slot='command-empty']").TextContent);

        // A Faceted column without a FacetKey is disabled: no trigger, no toolbar control.
        var disabled = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "status",
                Header = "Status",
                FilterKind = DataTableColumnFilterKind.Faceted,
                Hideable = false,
                Cell = payment => builder => builder.AddContent(0, payment.Status),
            },
            new DataTableColumn<Payment>
            {
                Id = "email",
                Header = "Email",
                Sortable = false,
                Hideable = false,
                FilterKind = DataTableColumnFilterKind.Text,
                Cell = payment => builder => builder.AddContent(0, payment.Email),
            },
        };

        var disabledCut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, disabled)
            .Add(table => table.ShowGlobalFilter, false));

        Assert.Empty(disabledCut.FindAll("[data-slot='popover-trigger']"));
        Assert.Empty(disabledCut.FindAll("input[aria-label='Filter Email']"));
        Assert.Empty(disabledCut.FindAll("th[data-column-id='email'] [data-slot='dropdown-menu-trigger']"));
        Assert.Empty(disabledCut.FindAll("[data-slot='dropdown-menu-trigger']"));
        Assert.Empty(disabledCut.FindAll("[data-slot='dropdown-menu-checkbox-item']"));
    }

    [Fact]
    public void DataTable_PinnedColumnsRenderStartThenUnpinnedThenEnd()
    {
        var columns = CreatePinnableColumns();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, columns)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Equal(new[] { "Amount", "Email", "Status" }, heads.Select(head => head.TextContent.Trim()).ToArray());
        Assert.Equal("start", heads[0].GetAttribute("data-pinned"));
        Assert.Null(heads[1].GetAttribute("data-pinned"));
        Assert.Equal("end", heads[2].GetAttribute("data-pinned"));
        Assert.Contains("sticky", heads[0].ClassName);
        Assert.Contains("sticky", heads[2].ClassName);

        var firstCells = cut.FindAll("tbody [data-slot='table-row']")[0]
            .QuerySelectorAll("[data-slot='table-cell']");
        Assert.Equal(new[] { "316", "ken99@example.com", "success" }, firstCells.Select(cell => cell.TextContent.Trim()).ToArray());

        // Hiding a pinned column removes it from the pinned block but keeps the remaining order.
        cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, columns));
        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();
        cut.Find("[data-column-picker-item='amount']").Click();
        heads = cut.FindAll("[data-slot='table-head']");
        Assert.Equal(new[] { "Email", "Status" }, heads.Select(head => head.TextContent.Trim()).ToArray());
    }

    [Fact]
    public void DataTable_DragReorderMovesTheColumnAndReportsTheOrder()
    {
        IReadOnlyList<string>? order = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.EnableColumnReorder, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ColumnOrderChanged, value => order = value));

        Assert.Equal("true", cut.Find("[data-drag-column='amount']").GetAttribute("draggable"));

        cut.Find("[data-drag-column='amount']").TriggerEvent("ondragstart", new DragEventArgs());
        cut.Find("[data-drag-column='status']").TriggerEvent("ondrop", new DragEventArgs());

        Assert.Equal(new[] { "amount", "status", "email" }, order);
        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Equal(new[] { "Amount", "Status", "Email" }, heads.Select(head => head.TextContent.Trim()).ToArray());

        // Dropping onto the dragged column itself is a no-op.
        cut.Find("[data-drag-column='amount']").TriggerEvent("ondragstart", new DragEventArgs());
        cut.Find("[data-drag-column='amount']").TriggerEvent("ondrop", new DragEventArgs());
        Assert.Equal(new[] { "amount", "status", "email" }, order);

        var disabled = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));
        Assert.Empty(disabled.FindAll("[data-drag-column]"));
    }

    [Fact]
    public void DataTable_PinningWinsOverTheDraggedColumnOrder()
    {
        IReadOnlyList<string>? order = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreatePinnableColumns())
            .Add(table => table.EnableColumnReorder, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ColumnOrderChanged, value => order = value));

        cut.Find("[data-drag-column='status']").TriggerEvent("ondragstart", new DragEventArgs());
        cut.Find("[data-drag-column='email']").TriggerEvent("ondrop", new DragEventArgs());

        Assert.Equal(new[] { "status", "email", "amount" }, order);
        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Equal(new[] { "Amount", "Email", "Status" }, heads.Select(head => head.TextContent.Trim()).ToArray());
        Assert.Equal("start", heads[0].GetAttribute("data-pinned"));
        Assert.Equal("end", heads[2].GetAttribute("data-pinned"));
    }

    [Fact]
    public void DataTable_GroupingRendersGroupRowsAndCollapsesThem()
    {
        var columns = CreateGroupingColumns();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, columns)
            .Add(table => table.Grouping, new[] { "status" })
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var groupRows = cut.FindAll("tbody [data-group]");
        Assert.Equal(3, groupRows.Count);
        Assert.Contains("failed", groupRows[0].TextContent);
        Assert.Contains("1", groupRows[0].TextContent);
        Assert.Contains("success", groupRows[2].TextContent);
        Assert.Contains("3", groupRows[2].TextContent);
        Assert.Equal(8, cut.FindAll("tbody [data-slot='table-row']").Count);

        cut.Find("button[aria-label='Collapse group failed']").Click();
        Assert.Equal(7, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.DoesNotContain("carmella@example.com", cut.Find("[data-slot='table-body']").TextContent);
        Assert.NotNull(cut.Find("button[aria-label='Expand group failed']"));

        cut.Find("button[aria-label='Expand group failed']").Click();
        Assert.Equal(8, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Contains("carmella@example.com", cut.Find("[data-slot='table-body']").TextContent);
    }

    [Fact]
    public void DataTable_RowExpansionRendersTheDetailRowAndReportsIds()
    {
        IReadOnlySet<string>? expandedIds = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, "detail-" + payment.Id))
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ExpandedRowIdsChanged, ids => expandedIds = ids));

        Assert.Equal(5, cut.FindAll("button[aria-label='Expand row']").Count);

        cut.Find("button[aria-label='Expand row']").Click();
        var details = cut.FindAll("tbody [data-slot='table-row'][data-state='expanded']");
        Assert.Single(details);
        Assert.Contains("detail-1", details[0].TextContent);
        Assert.NotNull(expandedIds);
        Assert.Contains("1", expandedIds!);
        Assert.NotNull(cut.Find("button[aria-label='Collapse row']"));

        cut.Find("button[aria-label='Collapse row']").Click();
        Assert.Empty(cut.FindAll("tbody [data-slot='table-row'][data-state='expanded']"));
        Assert.Empty(expandedIds!);
    }

    [Fact]
    public void DataTable_RowCanExpandLimitsTheExpandersAndExpandedRowIdsIsControlled()
    {
        var limited = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, payment.Id))
            .Add(table => table.RowCanExpand, payment => payment.Status != "failed")
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Equal(4, limited.FindAll("button[aria-label='Expand row']").Count);

        var controlled = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, "detail-" + payment.Id))
            .Add(table => table.ExpandedRowIds, new HashSet<string> { "2" })
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var details = controlled.FindAll("tbody [data-slot='table-row'][data-state='expanded']");
        Assert.Single(details);
        Assert.Contains("detail-2", details[0].TextContent);
    }

    [Fact]
    public void DataTable_ManualPaginationSkipsLocalSlicingAndReportsThePage()
    {
        var pages = new List<DataTablePaginationState>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.ManualPagination, true)
            .Add(table => table.PageCount, 3)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.PaginationChanged, state => pages.Add(state)));

        Assert.Equal(2, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);

        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Single(pages);
        Assert.Equal(1, pages[0].PageIndex);
        Assert.Equal(2, pages[0].PageSize);
        Assert.Contains("Page 2 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal(2, cut.FindAll("tbody [data-slot='table-row']").Count);

        cut.Find("button[aria-label='Go to last page']").Click();
        Assert.Equal(2, pages[^1].PageIndex);
        Assert.Contains("Page 3 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);

        var rowCountCut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.ManualPagination, true)
            .Add(table => table.RowCount, 5)
            .Add(table => table.ShowToolbar, false));
        Assert.Contains("Page 1 of 3", rowCountCut.Find("[data-slot='data-table-pagination']").TextContent);

        var noCount = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.ManualPagination, true)
            .Add(table => table.ShowToolbar, false));
        Assert.Contains("Page 1 of 1", noCount.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public async Task DataTable_ManualSortingKeepsTheItemsOrderAndReportsDescriptors()
    {
        var sortings = new List<IReadOnlyList<DataTableSortDescriptor>>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateSortableColumns())
            .Add(table => table.ManualSorting, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.SortingChanged, descriptors => sortings.Add(descriptors)));

        await DataTableTestHelpers.SortAscending(cut, "email");

        Assert.Equal("ken99@example.com", cut.FindAll("tbody [data-slot='table-cell']")[1].TextContent.Trim());
        Assert.Single(sortings[^1]);
        Assert.Equal("email", sortings[^1][0].ColumnId);
        Assert.Equal(DataTableSortDirection.Ascending, sortings[^1][0].Direction);
        Assert.Equal("ascending", cut.FindAll("[data-slot='table-head']")[1].GetAttribute("aria-sort"));
    }

    [Fact]
    public void DataTable_ManualFilteringKeepsEveryRowAndReportsFilterState()
    {
        var globals = new List<string?>();
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateFilterColumns())
            .Add(table => table.ManualFiltering, true)
            .Add(table => table.GlobalFilterChanged, value => globals.Add(value))
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        cut.Find("input[aria-label='Filter table']").Input("zzz");
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Equal("zzz", globals[^1]);

        cut.Find("input[aria-label='Filter Email']").Input("nobody");
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Single(filters[^1]);
        Assert.Equal("email", filters[^1][0].ColumnId);
        Assert.Equal(new[] { "nobody" }, filters[^1][0].Values.ToArray());
    }

    [Fact]
    public void DataTable_FilteringResetsThePageAndReportsPagination()
    {
        var pages = new List<DataTablePaginationState>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.PaginationChanged, state => pages.Add(state)));

        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Equal(1, pages[^1].PageIndex);

        cut.Find("input[aria-label='Filter table']").Input("example.com");
        Assert.Equal(0, pages[^1].PageIndex);
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public void DataTable_ControlledGlobalFilterSeedsTheInput()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.GlobalFilter, "carmella"));

        Assert.Equal("carmella", cut.Find("input[aria-label='Filter table']").GetAttribute("value"));
        Assert.Single(cut.FindAll("tbody [data-slot='table-row']"));
        Assert.Contains("carmella@example.com", cut.Find("[data-slot='table-body']").TextContent);
    }

    [Fact]
    public void DataTable_ColumnOrderParameterSeedsTheColumnOrder()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.ColumnOrder, new[] { "amount", "status", "email" })
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Equal(new[] { "Amount", "Status", "Email" }, heads.Select(head => head.TextContent.Trim()).ToArray());
    }

    private static IReadOnlyList<DataTableColumn<Payment>> CreateSortableColumns() => new[]
    {
        new DataTableColumn<Payment>
        {
            Id = "status",
            Header = "Status",
            Cell = payment => builder => builder.AddContent(0, payment.Status),
            SortKey = payment => payment.Status,
            SearchText = payment => payment.Status,
        },
        new DataTableColumn<Payment>
        {
            Id = "email",
            Header = "Email",
            Cell = payment => builder => builder.AddContent(0, payment.Email),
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

    private static IReadOnlyList<DataTableColumn<Payment>> CreateFilterColumns() => new[]
    {
        new DataTableColumn<Payment>
        {
            Id = "status",
            Header = "Status",
            FilterKind = DataTableColumnFilterKind.Faceted,
            FacetKey = payment => payment.Status,
            Cell = payment => builder => builder.AddContent(0, payment.Status),
            SortKey = payment => payment.Status,
            SearchText = payment => payment.Status,
        },
        new DataTableColumn<Payment>
        {
            Id = "email",
            Header = "Email",
            FilterKind = DataTableColumnFilterKind.Text,
            FilterText = payment => payment.Email,
            FilterPlaceholder = "Filter emails...",
            Cell = payment => builder => builder.AddContent(0, payment.Email),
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

    private static IReadOnlyList<DataTableColumn<Payment>> CreatePinnableColumns() => new[]
    {
        new DataTableColumn<Payment>
        {
            Id = "email",
            Header = "Email",
            Cell = payment => builder => builder.AddContent(0, payment.Email),
            SortKey = payment => payment.Email,
            SearchText = payment => payment.Email,
        },
        new DataTableColumn<Payment>
        {
            Id = "amount",
            Header = "Amount",
            Pinning = DataTableColumnPinning.Start,
            Cell = payment => builder => builder.AddContent(0, payment.Amount.ToString()),
            SortKey = payment => payment.Amount,
            SearchText = payment => payment.Amount.ToString(),
        },
        new DataTableColumn<Payment>
        {
            Id = "status",
            Header = "Status",
            Pinning = DataTableColumnPinning.End,
            Cell = payment => builder => builder.AddContent(0, payment.Status),
            SortKey = payment => payment.Status,
            SearchText = payment => payment.Status,
        },
    };

    private static IReadOnlyList<DataTableColumn<Payment>> CreateGroupingColumns() => new[]
    {
        new DataTableColumn<Payment>
        {
            Id = "status",
            Header = "Status",
            GroupKey = payment => payment.Status,
            Cell = payment => builder => builder.AddContent(0, payment.Status),
            SortKey = payment => payment.Status,
            SearchText = payment => payment.Status,
        },
        new DataTableColumn<Payment>
        {
            Id = "email",
            Header = "Email",
            Cell = payment => builder => builder.AddContent(0, payment.Email),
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
}
