using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the DataTable deep behaviour: shift/range selection, select-all over the filtered
/// rows across pages, typed-column formatting/editors/filters, load/save settings, responsive cards
/// and the documented limited column-virtualization mode. Everything here is opt-in; the default
/// table keeps the existing assertions in <see cref="DataTableTests"/>.
/// </summary>
public class DataTableAdvancedTests : BunitContext
{
    public DataTableAdvancedTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private sealed record Payment(string Id, string Status, string Email, int Amount);

    private sealed record TypedRow(
        string Id,
        string Name,
        int Amount,
        DateTime Date,
        bool Active,
        string Kind);

    private static readonly Payment[] Payments =
    {
        new("1", "success", "ken99@example.com", 316),
        new("2", "success", "Abe45@example.com", 242),
        new("3", "processing", "Monserrat44@example.com", 837),
        new("4", "success", "Silas22@example.com", 874),
        new("5", "failed", "carmella@example.com", 721),
    };

    private static readonly TypedRow[] TypedRows =
    {
        new("1", "Bob", 12, new DateTime(2024, 1, 2), true, "a"),
        new("2", "Alice", 7, new DateTime(2024, 3, 4), false, "b"),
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
            Cell = payment => builder => builder.AddContent(0, payment.Amount),
            SortKey = payment => payment.Amount,
            SearchText = payment => payment.Amount.ToString(),
        },
    };

    private static IReadOnlyList<DataTableColumn<TypedRow>> CreateTypedColumns() => new[]
    {
        new DataTableColumn<TypedRow>
        {
            Id = "name",
            Header = "Name",
            Type = DataTableColumnType.Text,
            SortKey = row => row.Name,
            SearchText = row => row.Name,
        },
        new DataTableColumn<TypedRow>
        {
            Id = "amount",
            Header = "Amount",
            Type = DataTableColumnType.Number,
            Format = "0000",
            SortKey = row => row.Amount,
            SearchText = row => row.Amount.ToString(),
        },
        new DataTableColumn<TypedRow>
        {
            Id = "date",
            Header = "Date",
            Type = DataTableColumnType.Date,
            Format = "yyyy-MM-dd",
            SortKey = row => row.Date,
            SearchText = row => row.Date.ToString("yyyy-MM-dd"),
        },
        new DataTableColumn<TypedRow>
        {
            Id = "active",
            Header = "Active",
            Type = DataTableColumnType.Boolean,
            SortKey = row => row.Active,
            SearchText = row => row.Active.ToString(),
        },
        new DataTableColumn<TypedRow>
        {
            Id = "kind",
            Header = "Kind",
            Type = DataTableColumnType.Select,
            SortKey = row => row.Kind,
            SearchText = row => row.Kind,
            FilterLookup = new[]
            {
                new DataTableFilterLookupData("a", "Alpha"),
                new DataTableFilterLookupData("b", "Beta"),
            },
        },
    };

    private IRenderedComponent<DataTable<Payment>> RenderTable(
        Action<ComponentParameterCollectionBuilder<DataTable<Payment>>>? configure = null)
    {
        return Render<DataTable<Payment>>(parameters =>
        {
            parameters.Add(table => table.Items, Payments);
            parameters.Add(table => table.Columns, CreateColumns());
            configure?.Invoke(parameters);
        });
    }

    private IRenderedComponent<DataTable<TypedRow>> RenderTyped(
        Action<ComponentParameterCollectionBuilder<DataTable<TypedRow>>>? configure = null)
    {
        return Render<DataTable<TypedRow>>(parameters =>
        {
            parameters.Add(table => table.Items, TypedRows);
            parameters.Add(table => table.Columns, CreateTypedColumns());
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void DataTable_ShiftClickSelectsTheRangeInMultipleMode()
    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.SelectionMode, DataTableSelectionMode.Multiple)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        cut.FindAll("tbody [data-slot='table-row']")[0].Click();
        Assert.Equal("1", Assert.Single(selection!));

        // Re-query after the first click: the render tree (and its event-handler ids) changed.
        cut.FindAll("tbody [data-slot='table-row']")[2]
            .TriggerEvent("onclick", new MouseEventArgs { ShiftKey = true });

        Assert.NotNull(selection);
        Assert.Equal(3, selection!.Count);
        Assert.Contains("1", selection);
        Assert.Contains("2", selection);
        Assert.Contains("3", selection);
    }

    [Fact]
    public void DataTable_ShiftClickOnTheSelectionCellSelectsTheCheckBoxRange()
    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);

        cut.FindAll("tbody [data-slot='table-row']")[0].QuerySelector("td")!
            .TriggerEvent("onclick", new MouseEventArgs());
        cut.FindAll("tbody [data-slot='table-row']")[2].QuerySelector("td")!
            .TriggerEvent("onclick", new MouseEventArgs { ShiftKey = true });

        Assert.NotNull(selection);
        Assert.Equal(3, selection!.Count);
        Assert.Contains("1", selection);
        Assert.Contains("2", selection);
        Assert.Contains("3", selection);
    }

    [Fact]
    public void DataTable_SelectAllCoversEveryFilteredRowAcrossPages()
    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.PageSize, 2)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        cut.Find("input[data-slot='input']").Input("success");
        Assert.Equal(2, cut.FindAll("tbody [data-slot='table-row']").Count);

        // Three rows match the filter, but only two are on the first page.
        cut.Find("button[aria-label='Select all']").Click();

        Assert.NotNull(selection);
        Assert.Equal(3, selection!.Count);
        Assert.Contains("1", selection);
        Assert.Contains("2", selection);
        Assert.Contains("4", selection);
        Assert.Contains("3 of 3 row(s) selected.", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal("true", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));

        // Page two still knows that all filtered rows are selected.
        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Equal("true", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));

        cut.Find("button[aria-label='Select all']").Click();
        Assert.Empty(selection!);
    }

    [Fact]
    public void DataTable_SelectionSurvivesPaging()
    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.PageSize, 2)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        cut.FindAll("button[aria-label='Select row']")[0].Click();
        var selectedId = Assert.Single(selection!);

        cut.Find("button[aria-label='Go to next page']").Click();

        Assert.Contains(selectedId, selection!);
        Assert.Equal("mixed", cut.Find("button[aria-label='Select all']").GetAttribute("aria-checked"));
    }

    [Fact]
    public void DataTable_ColumnTypeFormatsCellsAndProvidesDefaultFilter()
    {
        var cut = RenderTyped(parameters => parameters
            .Add(table => table.ShowToolbar, true)
            .Add(table => table.ShowPagination, false));

        var cells = cut.FindAll("tbody [data-slot='table-row']")[0]
            .QuerySelectorAll("[data-slot='table-cell']");

        Assert.Equal("Bob", cells[0].TextContent.Trim());
        Assert.Equal("0012", cells[1].TextContent.Trim());
        Assert.Equal("2024-01-02", cells[2].TextContent.Trim());
        Assert.Equal("true", cells[3].TextContent.Trim());
        Assert.Equal("Alpha", cells[4].TextContent.Trim());

        // Type=Text implies a text filter even though FilterKind is left at its default.
        var filter = cut.Find("input[aria-label='Filter Name']");
        filter.Input("Alice");

        Assert.Single(cut.FindAll("tbody [data-slot='table-row']"));
        Assert.Contains("Alice", cut.Find("[data-slot='table-body']").TextContent);
    }

    [Fact]
    public void DataTable_ColumnTypeChoosesTheDefaultRowEditor()
    {
        var cut = RenderTyped(parameters => parameters
            .Add(table => table.EditMode, DataTableEditMode.Row)
            .Add(table => table.ShowToolbar, false));

        cut.Find("button[data-slot='data-table-row-edit']").Click();

        Assert.Equal("text", cut.Find("input[data-row-edit-column='name']").GetAttribute("type"));
        Assert.Equal("number", cut.Find("input[data-row-edit-column='amount']").GetAttribute("type"));
        var date = cut.Find("input[data-row-edit-column='date']");
        Assert.Equal("date", date.GetAttribute("type"));
        Assert.Equal("2024-01-02", date.GetAttribute("value"));
        Assert.NotNull(cut.Find("button[data-row-edit-column='active']"));

        var select = cut.Find("select[data-row-edit-column='kind']");
        Assert.Contains("Alpha", select.TextContent);
        Assert.Contains("Beta", select.TextContent);
    }

    [Fact]
    public void DataTable_LoadSettingsAppliesOnceAndSaveSettingsRunsOnChanges()
    {
        var loads = 0;
        var saved = new List<DataTableState>();
        var loaded = new DataTableState
        {
            PageIndex = 1,
            PageSize = 2,
        };

        var cut = RenderTable(parameters => parameters
            .Add(table => table.LoadSettings, () =>
            {
                loads++;
                return Task.FromResult<DataTableState?>(loaded);
            })
            .Add(table => table.SaveSettings, state =>
            {
                saved.Add(state);
                return Task.CompletedTask;
            }));

        Assert.Equal(1, loads);
        Assert.Contains("Page 2 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Empty(saved);

        cut.Find("button[aria-label='Go to next page']").Click();

        Assert.Equal(1, loads);
        Assert.NotEmpty(saved);
        Assert.Equal(2, saved[^1].PageIndex);
    }

    [Fact]
    public void DataTable_SaveSettingsReceivesSortAndFilterChanges()
    {
        var saved = new List<DataTableState>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.SaveSettings, state =>
            {
                saved.Add(state);
                return Task.CompletedTask;
            }));

        cut.Find("button[aria-label='Sort by Email']").Click();
        Assert.NotEmpty(saved);
        Assert.Equal("email", Assert.Single(saved[^1].Sorting).ColumnId);

        cut.Find("input[data-slot='input']").Input("success");
        Assert.Contains(saved, state => state.GlobalFilter == "success");
    }

    [Fact]
    public void DataTable_ResponsiveRendersCardsAndIsOffByDefault()
    {
        var plain = RenderTable();
        Assert.Empty(plain.FindAll("[data-slot='data-table-cards']"));

        var cut = RenderTable(parameters => parameters
            .Add(table => table.Responsive, true)
            .Add(table => table.ResponsiveBreakpoint, 777));

        Assert.Equal(5, cut.FindAll("[data-slot='data-table-card']").Count);
        Assert.NotNull(cut.Find("[data-slot='data-table-table-wrapper']"));
        Assert.Contains("777", cut.Markup);
        Assert.Equal("true", cut.Find("[data-slot='data-table']").GetAttribute("data-responsive"));
        Assert.Equal("777", cut.Find("[data-slot='data-table']").GetAttribute("data-responsive-breakpoint"));
        Assert.Contains("Bob", RenderTyped(parameters => parameters
            .Add(table => table.Responsive, true)).Find("[data-slot='data-table-card']").TextContent);
    }

    [Fact]
    public void DataTable_ResponsiveUsesTheCardTemplateAndRowRenderFallback()
    {
        var custom = RenderTable(parameters => parameters
            .Add(table => table.Responsive, true)
            .Add(table => table.CardTemplate, item => builder =>
            {
                builder.AddContent(0, "card:" + item.Id);
            }));

        Assert.Equal("card:1", custom.FindAll("[data-slot='data-table-card']")[0].TextContent.Trim());

        var fallback = RenderTable(parameters => parameters
            .Add(table => table.Responsive, true)
            .Add(table => table.RowRender, item => builder =>
            {
                builder.AddContent(0, "row:" + item.Id);
            }));

        Assert.Equal("row:1", fallback.FindAll("[data-slot='data-table-card']")[0].TextContent.Trim());
    }

    [Fact]
    public void DataTable_ColumnVirtualizationIsADocumentedLimitedMode()
    {
        var baseline = RenderTable();
        var virtualized = RenderTable(parameters => parameters
            .Add(table => table.AllowColumnVirtualization, true)
            .Add(table => table.ColumnVirtualizationOverscanCount, 2));

        var expected = baseline.FindAll("[data-slot='table-head']")
            .Select(head => head.GetAttribute("data-column-id"))
            .ToArray();
        var actual = virtualized.FindAll("[data-slot='table-head']")
            .Select(head => head.GetAttribute("data-column-id"))
            .ToArray();

        // The limited mode renders every column and preserves order/pinning.
        Assert.Equal(expected, actual);
        Assert.Equal("limited", virtualized.Find("[data-slot='data-table']")
            .GetAttribute("data-column-virtualization"));
        Assert.Null(baseline.Find("[data-slot='data-table']")
            .GetAttribute("data-column-virtualization"));
    }

    [Fact]
    public void DataTable_LoadChildDataStillRendersChildRows()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.LoadChildData, payment => Task.FromResult<IReadOnlyList<Payment>>(
                new[] { new Payment(payment.Id + "-child", "child", "child@example.com", 1) })));

        cut.Find("button[aria-label='Expand row']").Click();

        cut.WaitForAssertion(() =>
            Assert.Single(cut.FindAll("[data-slot='data-table-child-row']")));
        Assert.Contains("child@example.com", cut.Find("[data-slot='data-table-child-row']").TextContent);
    }
}
