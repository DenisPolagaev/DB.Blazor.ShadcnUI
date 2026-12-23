using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Covers the P1 DataTable features: row/bulk/filtered actions, range filters, infinite scroll,
/// detail sheet, built-in cell renderers, density picker/reset/autosize and the shared schema.
/// </summary>
public class DataTableP1FeaturesTests : BunitContext
{
    public DataTableP1FeaturesTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private sealed record Item(string Id, string Name, string Status, int Amount, DateTime Date);

    private static readonly Item[] Items =
    {
        new("1", "Alpha", "success", 100, new DateTime(2024, 1, 10)),
        new("2", "Bravo", "success", 300, new DateTime(2024, 2, 20)),
        new("3", "Charlie", "failed", 500, new DateTime(2024, 3, 30)),
        new("4", "Delta", "success", 700, new DateTime(2024, 4, 15)),
        new("5", "Echo", "processing", 900, new DateTime(2024, 5, 5)),
    };

    private static IReadOnlyList<DataTableColumn<Item>> SimpleColumns() => new[]
    {
        new DataTableColumn<Item>
        {
            Id = "name",
            Header = "Name",
            Hideable = false,
            Cell = item => builder => builder.AddContent(0, item.Name),
            SortKey = item => item.Name,
            SearchText = item => item.Name,
            FilterKind = DataTableColumnFilterKind.Text,
            FilterText = item => item.Name,
        },
        new DataTableColumn<Item>
        {
            Id = "status",
            Header = "Status",
            Cell = item => builder => builder.AddContent(0, item.Status),
            SearchText = item => item.Status,
            FilterKind = DataTableColumnFilterKind.Faceted,
            FacetKey = item => item.Status,
        },
        new DataTableColumn<Item>
        {
            Id = "amount",
            Header = "Amount",
            Cell = item => builder => builder.AddContent(0, item.Amount.ToString(CultureInfo.InvariantCulture)),
            SortKey = item => item.Amount,
            SortExpression = item => item.Amount,
            SearchText = item => item.Amount.ToString(CultureInfo.InvariantCulture),
        },
    };

    private IRenderedComponent<DataTable<TItem>> RenderTable<TItem>(
        IReadOnlyList<TItem> items,
        IReadOnlyList<DataTableColumn<TItem>> columns,
        Action<ComponentParameterCollectionBuilder<DataTable<TItem>>>? configure = null) =>
        Render<DataTable<TItem>>(parameters =>
        {
            parameters
                .Add(table => table.Items, items)
                .Add(table => table.Columns, columns);
            configure?.Invoke(parameters);
        });

    // ---------------------------------------------------------------- Actions

    [Fact]
    public async Task Actions_RowBulkAndFilteredScopesInvokeWithContexts()
    {
        var invoked = new List<DataTableActionContext<Item>>();
        var actions = new[]
        {
            new DataTableAction<Item>
            {
                Id = "edit",
                Label = "Edit",
                Scope = DataTableActionScope.Row,
                OnInvoke = context => { invoked.Add(context); return Task.CompletedTask; },
            },
            new DataTableAction<Item>
            {
                Id = "archive",
                Label = "Archive",
                Scope = DataTableActionScope.Bulk,
                OnInvoke = context => { invoked.Add(context); return Task.CompletedTask; },
            },
            new DataTableAction<Item>
            {
                Id = "export",
                Label = "Export all",
                Scope = DataTableActionScope.FilteredAll,
                OnInvoke = context => { invoked.Add(context); return Task.CompletedTask; },
            },
        };
        var cut = RenderTable(Items, SimpleColumns(), parameters => parameters
            .Add(table => table.RowId, item => item.Id)
            .Add(table => table.Actions, actions)
            .Add(table => table.ShowPagination, false));

        // Row actions column is the trailing sticky-end column; its default menu invokes with the row context.
        var header = cut.Find("[data-slot='data-table-row-actions-header']");
        Assert.Equal("end", header.GetAttribute("data-pinned"));
        Assert.Contains("sticky", header.ClassName);
        Assert.Contains("end-0", header.ClassName);
        Assert.NotNull(cut.Find("[data-slot='data-table-row-actions']"));

        cut.Find("[data-row-actions-trigger]").Click();
        cut.FindAll("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
            .First(item => item.TextContent.Trim() == "Edit")
            .Click();
        cut.WaitForAssertion(() => Assert.Single(invoked));
        Assert.Equal(DataTableActionScope.Row, invoked[0].Scope);
        Assert.Equal("1", invoked[0].Item!.Id);
        Assert.Equal(new[] { "1" }, invoked[0].RowIds.ToArray());
        Assert.Equal(1, invoked[0].TotalCount);

        // Bulk action appears in the selection bar only while a row is selected.
        Assert.Empty(cut.FindAll("[data-bulk-action='archive']"));
        cut.FindAll("button[aria-label='Select row']")[0].Click();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-bulk-action='archive']")));
        cut.Find("[data-bulk-action='archive']").Click();
        cut.WaitForAssertion(() => Assert.Equal(2, invoked.Count));
        Assert.Equal(DataTableActionScope.Bulk, invoked[1].Scope);
        Assert.Equal(new[] { "1" }, invoked[1].RowIds.ToArray());
        Assert.Equal("Alpha", Assert.Single(invoked[1].Items).Name);
        Assert.Equal(1, invoked[1].TotalCount);

        // Filtered-all action lives in the toolbar menu and receives every filtered row.
        cut.Find("[data-filtered-actions-trigger]").Click();
        cut.FindAll("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
            .First(item => item.TextContent.Trim() == "Export all")
            .Click();
        cut.WaitForAssertion(() => Assert.Equal(3, invoked.Count));
        Assert.Equal(DataTableActionScope.FilteredAll, invoked[2].Scope);
        Assert.Equal(5, invoked[2].TotalCount);
        Assert.Equal(5, invoked[2].RowIds.Count);
        Assert.Equal(5, invoked[2].Items.Count);
    }

    [Fact]
    public void Actions_CustomRowActionsReplaceTheBuiltInMenu()
    {
        var cut = RenderTable(Items, SimpleColumns(), parameters => parameters
            .Add(table => table.RowId, item => item.Id)
            .Add(table => table.RowActions, item => builder => builder.AddContent(0, "custom:" + item.Name))
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Empty(cut.FindAll("[data-row-actions-trigger]"));
        Assert.Contains("custom:Alpha", cut.FindAll("[data-slot='data-table-row-actions']")[0].TextContent);
    }

    // ---------------------------------------------------------------- Range filters

    private static IReadOnlyList<DataTableColumn<Item>> RangeColumns() => new[]
    {
        new DataTableColumn<Item>
        {
            Id = "name",
            Header = "Name",
            Cell = item => builder => builder.AddContent(0, item.Name),
            SearchText = item => item.Name,
        },
        new DataTableColumn<Item>
        {
            Id = "amount",
            Header = "Amount",
            Type = DataTableColumnType.Number,
            Min = 0,
            Max = 1000,
            Step = 100,
            Unit = "$",
            FilterKind = DataTableColumnFilterKind.NumberRange,
            Cell = item => builder => builder.AddContent(0, item.Amount.ToString(CultureInfo.InvariantCulture)),
            FilterText = item => item.Amount.ToString(CultureInfo.InvariantCulture),
            FilterExpression = item => item.Amount.ToString(CultureInfo.InvariantCulture),
            SortKey = item => item.Amount,
            SortExpression = item => item.Amount,
        },
        new DataTableColumn<Item>
        {
            Id = "date",
            Header = "Date",
            Type = DataTableColumnType.Timestamp,
            MinDate = new DateTime(2024, 1, 1),
            MaxDate = new DateTime(2024, 12, 31),
            FilterKind = DataTableColumnFilterKind.DateRange,
            Cell = item => builder => builder.AddContent(0, item.Date.ToString("yyyy-MM-dd")),
            FilterText = item => item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FilterExpression = item => item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            SortKey = item => item.Date,
        },
    };

    [Fact]
    public void RangeFilter_NumberControlFiltersRowsAndShowsSummary()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = RenderTable(Items, RangeColumns(), parameters => parameters
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        cut.Find("[data-range-column='amount']").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("input[data-range-min='amount']")));
        Assert.NotNull(cut.Find("[data-range-slider='amount']"));

        cut.Find("input[data-range-min='amount']").Input("200");
        cut.Find("input[data-range-max='amount']").Input("700");
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("tbody [data-slot='table-row']").Count));
        Assert.Equal(new[] { "Bravo", "Charlie", "Delta" },
            cut.FindAll("tbody [data-slot='table-row'] td[data-column-id='name']").Select(cell => cell.TextContent.Trim()).ToArray());

        var filter = Assert.Single(filters[^1]);
        Assert.Equal("amount", filter.ColumnId);
        Assert.Equal(2, filter.Conditions.Count);
        Assert.Equal(DataTableFilterOperator.GreaterThanOrEquals, filter.Conditions[0].Operator);
        Assert.Equal("200", filter.Conditions[0].Value);
        Assert.Equal(DataTableFilterOperator.LessThanOrEquals, filter.Conditions[1].Operator);
        Assert.Equal("700", filter.Conditions[1].Value);
        Assert.Contains("200 – 700", cut.Find("[data-range-column='amount']").TextContent);
    }

    [Fact]
    public void RangeFilter_DateControlRendersAndStateConditionsFilter()
    {
        var cut = RenderTable(Items, RangeColumns(), parameters => parameters
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowPagination, false));

        cut.Find("[data-range-column='date']").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-range-filter='date']")));
        Assert.NotNull(cut.Find("[data-range-filter='date'] [data-slot='date-picker-range']"));
        Assert.NotNull(cut.Find("[data-range-filter='date'] input[data-slot='date-picker-input']"));

        var state = new DataTableState
        {
            ColumnFilters = new[]
            {
                new DataTableColumnFilter("date", new[] { "2024-02-01", "2024-03-31" })
                {
                    Operator = DataTableFilterOperator.GreaterThanOrEquals,
                    Conditions = new[]
                    {
                        new DataTableFilterCondition("date", DataTableFilterOperator.GreaterThanOrEquals, "2024-02-01"),
                        new DataTableFilterCondition("date", DataTableFilterOperator.LessThanOrEquals, "2024-03-31"),
                    },
                    LogicalOperator = DataTableFilterLogicalOperator.And,
                },
            },
        };
        var filtered = RenderTable(Items, RangeColumns(), parameters => parameters
            .Add(table => table.State, state)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowPagination, false));
        Assert.Equal(new[] { "Bravo", "Charlie" },
            filtered.FindAll("tbody [data-slot='table-row'] td[data-column-id='name']").Select(cell => cell.TextContent.Trim()).ToArray());
    }

    // ---------------------------------------------------------------- Infinite scroll

    [Fact]
    public void InfiniteScroll_ClientModeLoadsMorePagesAndHidesPager()
    {
        var cut = RenderTable(Items, SimpleColumns(), parameters => parameters
            .Add(table => table.PageSize, 2)
            .Add(table => table.InfiniteScroll, true)
            .Add(table => table.ShowToolbar, false));

        Assert.Empty(cut.FindAll("[data-slot='data-table-pagination']"));
        Assert.Equal(2, cut.FindAll("tbody [data-slot='table-row']").Count);

        cut.Find("[data-slot='data-table-load-more']").Click();
        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("tbody [data-slot='table-row']").Count));
        cut.Find("[data-slot='data-table-load-more']").Click();
        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count));
        Assert.Empty(cut.FindAll("[data-slot='data-table-load-more']"));
        Assert.Empty(cut.FindAll("[data-slot='data-table-load-more-row']"));
    }

    [Fact]
    public async Task InfiniteScroll_ServerModeSendsAppendAndCursor()
    {
        var calls = new List<DataTableLoadDataArgs>();
        var cut = RenderTable(Items.Take(2).ToArray(), SimpleColumns(), parameters => parameters
            .Add(table => table.PageSize, 2)
            .Add(table => table.InfiniteScroll, true)
            .Add(table => table.TotalCount, 5)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.LoadData, args =>
            {
                calls.Add(args);
                if (args.Append)
                {
                    args.NextCursor = null;
                    args.HasMore = false;
                }
                else
                {
                    args.NextCursor = "cursor-2";
                    args.HasMore = true;
                }
            }));

        Assert.Single(calls);
        Assert.False(calls[0].Append);
        Assert.Null(calls[0].Cursor);
        Assert.NotNull(cut.Find("[data-slot='data-table-load-more']"));

        await cut.InvokeAsync(() => cut.Instance.LoadMoreAsync());
        Assert.Equal(2, calls.Count);
        Assert.True(calls[1].Append);
        Assert.Equal("cursor-2", calls[1].Cursor);
        Assert.Equal(2, calls[1].Skip);
        Assert.Equal(2, calls[1].Top);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='data-table-load-more']")));
    }

    // ---------------------------------------------------------------- Detail sheet

    [Fact]
    public async Task RowDetailSheet_OpensSheetInsteadOfInlineRow()
    {
        var expandedChanges = new List<IReadOnlySet<string>>();
        var cut = RenderTable(Items, SimpleColumns(), parameters => parameters
            .Add(table => table.RowId, item => item.Id)
            .Add(table => table.RowDetail, item => builder => builder.AddContent(0, "detail:" + item.Name))
            .Add(table => table.RowDetailMode, DataTableRowDetailMode.Sheet)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ExpandedRowIdsChanged, value => expandedChanges.Add(value)));

        cut.Find("button[aria-label='Expand row']").Click();
        cut.WaitForAssertion(() => Assert.Single(expandedChanges));
        Assert.Contains("1", expandedChanges[0]);
        Assert.DoesNotContain("detail:", cut.Find("[data-slot='table-body']").TextContent);
        var sheet = cut.Find("[data-slot='sheet-content']");
        Assert.Contains("detail:Alpha", sheet.TextContent);
        Assert.Equal("true", cut.Find("button[aria-label='Collapse row']").GetAttribute("aria-expanded"));

        cut.Find("[data-slot='sheet-content'] button[data-slot='sheet-close']").Click();
        cut.WaitForAssertion(() => Assert.Empty(expandedChanges[^1]));
        await Task.CompletedTask;
    }

    // ---------------------------------------------------------------- Cell renderers

    [Fact]
    public void CellRenderers_RenderBadgeCodeMeterHeatmapStarsAndTimestamp()
    {
        var when = new DateTime(2024, 6, 7, 8, 9, 10);
        var row = new Item("1", "Alpha", "success", 40, when);
        var columns = new[]
        {
            new DataTableColumn<Item> { Id = "badge", Header = "Badge", Type = DataTableColumnType.Badge, ExportValue = item => item.Status },
            new DataTableColumn<Item> { Id = "code", Header = "Code", Type = DataTableColumnType.Code, ExportValue = item => "SKU-1" },
            new DataTableColumn<Item> { Id = "bar", Header = "Bar", Type = DataTableColumnType.Bar, Min = 0, Max = 100, ExportValue = item => item.Amount },
            new DataTableColumn<Item> { Id = "gauge", Header = "Gauge", Type = DataTableColumnType.Gauge, Min = 0, Max = 100, Unit = "%", ExportValue = item => item.Amount },
            new DataTableColumn<Item> { Id = "heat", Header = "Heat", Type = DataTableColumnType.Heatmap, Min = 0, Max = 100, ExportValue = item => item.Amount },
            new DataTableColumn<Item> { Id = "stars", Header = "Stars", Type = DataTableColumnType.Star, ExportValue = item => 4d },
            new DataTableColumn<Item> { Id = "time", Header = "Time", Type = DataTableColumnType.Timestamp, ExportValue = item => item.Date },
        };
        var cut = RenderTable(new[] { row }, columns, parameters => parameters
            .Add(table => table.RowId, item => item.Id)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var cells = cut.FindAll("tbody [data-slot='table-cell']");
        Assert.Equal(7, cells.Count(cell => cell.GetAttribute("data-column-id") is not null));
        Assert.NotNull(cut.Find("td[data-column-id='badge'] [data-slot='badge']"));
        Assert.Contains("success", cut.Find("td[data-column-id='badge']").TextContent);
        Assert.Equal("SKU-1", cut.Find("td[data-column-id='code'] code").TextContent.Trim());
        Assert.Contains("width: 40%", cut.Find("td[data-column-id='bar'] div[style]").GetAttribute("style"));
        Assert.Contains("40", cut.Find("td[data-column-id='gauge']").TextContent);
        Assert.Contains("%", cut.Find("td[data-column-id='gauge']").TextContent);
        Assert.Contains("color-mix", cut.Find("td[data-column-id='heat'] span").GetAttribute("style"));
        var stars = cut.Find("td[data-column-id='stars'] [role='img']");
        Assert.Equal("4 / 5", stars.GetAttribute("aria-label"));
        Assert.Equal("★★★★☆", stars.TextContent.Trim());
        var time = cut.Find("td[data-column-id='time'] time");
        Assert.Contains("2024-06-07", time.GetAttribute("datetime"));
        Assert.Contains("2024", time.TextContent);
    }

    // ---------------------------------------------------------------- Density, reset, autosize

    [Fact]
    public async Task DensityPicker_SwitchesDensityAndResetRestoresDeclared()
    {
        var densities = new List<DataTableDensity>();
        var cut = RenderTable(Items, SimpleColumns(), parameters => parameters
            .Add(table => table.ShowDensityPicker, true)
            .Add(table => table.DensityChanged, value => densities.Add(value))
            .Add(table => table.ShowPagination, false));

        Assert.Equal("default", cut.Find("[data-slot='data-table']").GetAttribute("data-density"));
        cut.Find("[data-density-picker-trigger]").Click();
        cut.Find("[data-density-option='compact']").Click();
        cut.WaitForAssertion(() => Assert.Equal("compact", cut.Find("[data-slot='data-table']").GetAttribute("data-density")));
        Assert.Equal(DataTableDensity.Compact, Assert.Single(densities));
        Assert.Contains("py-1", cut.Find("tbody [data-slot='table-cell']").ClassName);

        await cut.InvokeAsync(() => cut.Instance.ResetViewAsync());
        cut.WaitForAssertion(() => Assert.Equal("default", cut.Find("[data-slot='data-table']").GetAttribute("data-density")));
        Assert.Equal(DataTableDensity.Default, densities[^1]);
    }

    [Fact]
    public async Task ResetView_RestoresVisibilityOrderPinningAndWidths()
    {
        var columns = SimpleColumns();
        var state = new DataTableState
        {
            HiddenColumns = new[] { "amount" },
            ColumnOrder = new[] { "amount", "status", "name" },
            ColumnWidths = new Dictionary<string, double>(StringComparer.Ordinal) { ["name"] = 180 },
            ColumnPinning = new DataTableColumnPinningState { Start = new[] { "status" } },
        };
        var cut = RenderTable(Items, columns, parameters => parameters
            .Add(table => table.State, state)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Contains("width: 180px", cut.Find("th[data-column-id='name']").GetAttribute("style"));
        Assert.Equal("start", cut.Find("th[data-column-id='status']").GetAttribute("data-pinned"));

        await cut.InvokeAsync(() => cut.Instance.ResetViewAsync());
        var view = cut.FindAll("th[data-column-id]");
        Assert.Equal(new[] { "name", "status", "amount" }, view.Select(head => head.GetAttribute("data-column-id")).ToArray());
        Assert.DoesNotContain("width:", view.First(head => head.GetAttribute("data-column-id") == "name").GetAttribute("style") ?? string.Empty);
        Assert.Null(cut.Find("th[data-column-id='status']").GetAttribute("data-pinned"));
    }

    [Fact]
    public async Task AutosizeColumn_MeasuresThroughJsAndCommitsWidth()
    {
        var resizeModule = JSInterop.SetupModule("./_content/DB.Blazor.ShadcnUI/dp-datatable.js");
        resizeModule.Setup<double>("measureColumnWidth", _ => true).SetResult(240);
        var widths = new List<IReadOnlyDictionary<string, double>>();
        var cut = RenderTable(Items, SimpleColumns(), parameters => parameters
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ColumnWidthsChanged, value => widths.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.AutosizeColumnAsync("name"));
        Assert.Equal(240, widths[^1]["name"]);
        Assert.Contains("width: 240px", cut.Find("th[data-column-id='name']").GetAttribute("style"));
    }

    // ---------------------------------------------------------------- Schema

    [Fact]
    public void Schema_ValidatesAndSharesUrlOptionsAndQueryPipeline()
    {
        var schema = DataTableSchema<Item>.Create(SimpleColumns());
        Assert.Empty(schema.Validate());
        var options = schema.CreateUrlOptions("items");
        Assert.Contains("name", options.AllowedColumns!);
        Assert.Equal("items.name=Alpha", DataTableUrlState.ToQueryString(new DataTableState
        {
            ColumnFilters = new[] { new DataTableColumnFilter("name", new[] { "Alpha" }) },
        }, options));

        var query = schema.Apply(Items.AsQueryable(), new DataTableLoadDataArgs
        {
            Sorts = new[] { new DataTableSortDescriptor("amount", DataTableSortDirection.Descending) },
            Skip = 1,
            Top = 2,
        }, item => item.Id).ToList();
        Assert.Equal(new[] { "Delta", "Charlie" }, query.Select(item => item.Name).ToArray());

        var invalid = DataTableSchema<Item>.Create(
            new DataTableColumn<Item> { Id = "x", Header = "X", Min = 10, Max = 5 },
            new DataTableColumn<Item> { Id = "x", Header = "" }).Validate();
        Assert.Contains(invalid, error => error.Contains("Min greater than Max"));
        Assert.Contains(invalid, error => error.Contains("Duplicate column id 'x'"));
        Assert.Throws<InvalidOperationException>(() =>
            DataTableSchema<Item>.Create(new DataTableColumn<Item> { Id = "x", Header = "X" }, new DataTableColumn<Item> { Id = "x", Header = "X" }).EnsureValid());
    }
}
