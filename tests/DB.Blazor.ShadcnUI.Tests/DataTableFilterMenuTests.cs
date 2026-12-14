using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Linear-style <see cref="DataTableFilterMenu{TItem}"/> (trigger, active-filter badge,
/// column search, shared editor, clear-all) and the bounded <c>VirtualizeColumns</c> column window
/// (pinned columns always render, every <c>colspan</c> spans exactly one rendered table).
/// </summary>
public class DataTableFilterMenuTests : BunitContext
{
    public DataTableFilterMenuTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private sealed record Person(string Id, string Name, string? City, int Age);

    private static readonly Person[] People =
    {
        new("1", "Alpha", "Berlin", 30),
        new("2", "Bravo", "Berlin", 25),
        new("3", "Charlie", "Austin", 40),
        new("4", "Delta", "Berlin", 35),
        new("5", "Echo", null, 28),
        new("6", "Foxtrot", "Austin", 22),
    };

    private static IReadOnlyList<DataTableColumn<Person>> CreateColumns() => new[]
    {
        new DataTableColumn<Person>
        {
            Id = "name",
            Header = "Name",
            Hideable = false,
            Cell = person => builder => builder.AddContent(0, person.Name),
            FilterKind = DataTableColumnFilterKind.Text,
            FilterText = person => person.Name,
        },
        new DataTableColumn<Person>
        {
            Id = "city",
            Header = "City",
            Cell = person => builder => builder.AddContent(0, person.City ?? string.Empty),
            FilterKind = DataTableColumnFilterKind.Faceted,
            FacetKey = person => person.City,
            Facets = new[]
            {
                new DataTableFacetOption { Value = "Berlin", Label = "Berlin" },
                new DataTableFacetOption { Value = "Austin", Label = "Austin" },
            },
        },
        new DataTableColumn<Person>
        {
            Id = "age",
            Header = "Age",
            Cell = person => builder => builder.AddContent(0, person.Age),
            FilterKind = DataTableColumnFilterKind.Text,
            FilterText = person => person.Age.ToString(CultureInfo.InvariantCulture),
        },
    };

    private static IReadOnlyList<DataTableColumn<Person>> CreateWideColumns() => new[]
    {
        WideColumn("c1", DataTableColumnPinning.Start),
        WideColumn("c2"),
        WideColumn("c3"),
        WideColumn("c4"),
        WideColumn("c5", DataTableColumnPinning.End),
    };

    private static DataTableColumn<Person> WideColumn(string id, DataTableColumnPinning pinning = DataTableColumnPinning.None) =>
        new()
        {
            Id = id,
            Header = id.ToUpperInvariant(),
            Pinning = pinning,
            Cell = person => builder => builder.AddContent(0, id + ":" + person.Id),
        };

    private static string[] Rows(IRenderedComponent<DataTable<Person>> cut)
    {
        var headers = cut.FindAll("th[data-column-id]")
            .Select(head => head.GetAttribute("data-column-id"))
            .ToList();
        var index = headers.IndexOf("name");
        Assert.True(index >= 0, "the name column must render");

        return cut.FindAll("tbody [data-slot='table-row']")
            .Select(row => row.QuerySelectorAll("[data-slot='table-cell']")[index].TextContent.Trim())
            .ToArray();
    }

    private static void Open(IRenderedComponent<DataTable<Person>> cut) =>
        cut.Find("button[data-filter-menu-trigger]").Click();

    [Fact]
    public void FilterMenu_IsOffByDefaultAndKeepsTheBar()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false));

        Assert.Empty(cut.FindAll("[data-slot='data-table-filter-menu']"));
        Assert.Empty(cut.FindAll("[data-filter-menu-trigger]"));
        Assert.NotNull(cut.Find("[data-slot='data-table-filter-bar']"));
    }

    [Fact]
    public void FilterMenu_RendersTheTriggerAndTheActiveFilterCount()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterMenu, true));

        Assert.NotNull(cut.Find("[data-slot='data-table-filter-menu']"));
        Assert.Contains("Filter", cut.Find("button[data-filter-menu-trigger]").TextContent);
        Assert.Empty(cut.FindAll("[data-filter-menu-count]"));

        var filtered = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterMenu, true)
            .Add(table => table.State, new DataTableState
            {
                PageSize = 50,
                ColumnFilters = new[]
                {
                    new DataTableColumnFilter("name", new[] { "Al" }),
                    new DataTableColumnFilter("city", new[] { "Berlin" }),
                    new DataTableColumnFilter("age", new[] { string.Empty }),
                },
            }));

        // The empty text filter is not an active filter, so the badge counts two columns.
        Assert.Equal("2", filtered.Find("[data-filter-menu-count]").TextContent.Trim());
    }

    [Fact]
    public void FilterMenu_SearchNarrowsTheColumnList()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterMenu, true));

        Open(cut);

        Assert.Equal(
            new[] { "name", "city", "age" },
            cut.FindAll("[data-filter-menu-column]").Select(item => item.GetAttribute("data-filter-menu-column")).ToArray());

        cut.Find("[data-filter-menu-search]").Input("ci");

        Assert.Equal(
            new[] { "city" },
            cut.FindAll("[data-filter-menu-column]").Select(item => item.GetAttribute("data-filter-menu-column")).ToArray());

        cut.Find("[data-filter-menu-search]").Input("zzz");
        Assert.Empty(cut.FindAll("[data-filter-menu-column]"));
        Assert.NotNull(cut.Find("[data-slot='data-table-filter-menu-empty']"));
    }

    [Fact]
    public void FilterMenu_ColumnSelectionReportsTheFilterAndFiltersTheRows()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterMenu, true)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        Open(cut);
        cut.Find("[data-filter-menu-column='name']").Click();

        Assert.Equal("Name", cut.Find("[data-filter-menu-title]").TextContent.Trim());

        cut.Find("[data-slot='data-table-filter-menu-editor'] input[aria-label='Filter Name']").Input("Al");

        var filter = Assert.Single(filters[^1]);
        Assert.Equal("name", filter.ColumnId);
        Assert.Equal(new[] { "Al" }, filter.Values.ToArray());
        Assert.Equal(new[] { "Alpha" }, Rows(cut));
    }

    [Fact]
    public void FilterMenu_AdvancedModeUsesTheSharedOperatorEditor()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.FilterMode, DataTableFilterMode.Advanced)
            .Add(table => table.ShowFilterMenu, true)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        Open(cut);
        cut.Find("[data-filter-menu-column='name']").Click();

        var editor = cut.Find("[data-slot='data-table-filter-menu-editor']");
        Assert.NotNull(editor.QuerySelector("select[data-filter-operator='name'][data-filter-condition='0']"));

        cut.Find("[data-slot='data-table-filter-menu-editor'] select[data-filter-operator='name'][data-filter-condition='0']")
            .Change(nameof(DataTableFilterOperator.StartsWith));
        cut.Find("[data-slot='data-table-filter-menu-editor'] input[data-filter-value='name'][data-filter-condition='0']")
            .Input("Al");

        var filter = Assert.Single(filters[^1]);
        Assert.Equal(DataTableFilterOperator.StartsWith, filter.Conditions[0].Operator);
        Assert.Equal(new[] { "Alpha" }, Rows(cut));
    }

    [Fact]
    public void FilterMenu_ClearAllResetsEveryFilter()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterMenu, true)
            .Add(table => table.PageSize, 50)
            .Add(table => table.State, new DataTableState
            {
                PageSize = 50,
                ColumnFilters = new[] { new DataTableColumnFilter("name", new[] { "Al" }) },
            })
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        Assert.Equal(new[] { "Alpha" }, Rows(cut));

        Open(cut);
        Assert.Equal("1", cut.Find("[data-filter-menu-count]").TextContent.Trim());
        cut.Find("[data-filter-menu-clear-all]").Click();

        Assert.Empty(filters[^1]);
        Assert.Equal(6, Rows(cut).Length);
        Assert.Empty(cut.FindAll("[data-filter-menu-count]"));
    }

    [Fact]
    public void FilterMenu_SharesTheFilterStateWithTheBar()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterMenu, true)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        // The bar is still the compact path: typing there is one change, not two.
        cut.Find("[data-slot='data-table-filter-bar'] input[aria-label='Filter Name']").Input("Al");

        Assert.Single(filters);
        Assert.Equal("name", Assert.Single(filters[0]).ColumnId);

        // The menu reads the same state: same badge, same term in its editor.
        Open(cut);
        Assert.Equal("1", cut.Find("[data-filter-menu-count]").TextContent.Trim());
        cut.Find("[data-filter-menu-column='name']").Click();

        var editorInput = cut.Find("[data-slot='data-table-filter-menu-editor'] input[aria-label='Filter Name']");
        Assert.Equal("Al", editorInput.GetAttribute("value"));

        // Editing in the menu writes the same list back, so the bar shows the new term too.
        cut.Find("[data-slot='data-table-filter-menu-editor'] input[aria-label='Filter Name']").Input("Alp");

        Assert.Equal(2, filters.Count);
        Assert.Equal("Alp", Assert.Single(filters[^1]).Values[0]);
        Assert.Equal(
            "Alp",
            cut.Find("[data-slot='data-table-filter-bar'] input[aria-label='Filter Name']").GetAttribute("value"));
        Assert.Equal(new[] { "Alpha" }, Rows(cut));
    }

    [Fact]
    public void VirtualizeColumns_IsOffByDefault()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateWideColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Equal(
            new[] { "c1", "c2", "c3", "c4", "c5" },
            cut.FindAll("th[data-column-id]").Select(head => head.GetAttribute("data-column-id")).ToArray());
        Assert.Empty(cut.FindAll("[data-columns-virtualized]"));
    }

    [Fact]
    public void VirtualizeColumns_KeepsPinnedColumnsAndOneTableWideColspan()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateWideColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ShowFooter, true)
            .Add(table => table.FooterTemplate, (RenderFragment)(builder => builder.AddContent(0, "Total")))
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindow, 1));

        // Pinned start (c1) and pinned end (c5) always render; window start 1 over the unpinned
        // [c2, c3, c4] is c3..c4.
        Assert.Equal(
            new[] { "c1", "c3", "c4", "c5" },
            cut.FindAll("th[data-column-id]").Select(head => head.GetAttribute("data-column-id")).ToArray());
        Assert.Equal("4", cut.Find("[data-slot='data-table-footer-cell']").GetAttribute("colspan"));
        Assert.Equal(
            4,
            cut.FindAll("tbody [data-slot='table-row']")[0].QuerySelectorAll("[data-slot='table-cell']").Length);

        var scrolled = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateWideColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ShowFooter, true)
            .Add(table => table.FooterTemplate, (RenderFragment)(builder => builder.AddContent(0, "Total")))
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 1)
            .Add(table => table.ColumnWindow, 2));

        Assert.Equal(
            new[] { "c1", "c4", "c5" },
            scrolled.FindAll("th[data-column-id]").Select(head => head.GetAttribute("data-column-id")).ToArray());
        Assert.Equal("3", scrolled.Find("[data-slot='data-table-footer-cell']").GetAttribute("colspan"));

        var empty = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, Array.Empty<Person>())
            .Add(table => table.Columns, CreateWideColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindow, 1));

        Assert.Equal("4", empty.Find("tbody td").GetAttribute("colspan"));
    }

    [Fact]
    public void VirtualizeColumns_ClampsAndReportsTheWindow()
    {
        var windows = new List<int>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateWideColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindow, 99)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        // Three unpinned columns minus a window of two leaves exactly one possible window start.
        Assert.Equal(new[] { 1 }, windows);
        Assert.Equal("1", cut.Find("[data-columns-virtualized]").GetAttribute("data-column-window-start"));
        Assert.Equal("4", cut.Find("[data-columns-virtualized]").GetAttribute("data-column-window-size"));
    }
}
