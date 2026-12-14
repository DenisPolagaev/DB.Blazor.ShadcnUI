using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the DataTable filter chips (one removable chip per active filter or advanced condition, the
/// "Clear all" action, blank conditions omitted) and the shift-wheel/alt-arrow navigation of the
/// bounded <c>VirtualizeColumns</c> window: the modified gestures move exactly one column through
/// <c>ColumnWindowChanged</c>, while the plain wheel and the plain arrows are left alone and no
/// unconditional <c>preventDefault</c> is rendered.
/// </summary>
public class DataTableFilterChipsTests : BunitContext
{
    public DataTableFilterChipsTests()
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

    /// <summary>Six unpinned columns: a window of two leaves five possible starts (0..4).</summary>
    private static IReadOnlyList<DataTableColumn<Person>> CreateWideColumns() => new[]
    {
        WideColumn("c1"),
        WideColumn("c2"),
        WideColumn("c3"),
        WideColumn("c4"),
        WideColumn("c5"),
        WideColumn("c6"),
    };

    private static DataTableColumn<Person> WideColumn(string id) =>
        new()
        {
            Id = id,
            Header = id.ToUpperInvariant(),
            Cell = person => builder => builder.AddContent(0, id + ":" + person.Id),
        };

    private IRenderedComponent<DataTable<Person>> RenderTable(
        Action<ComponentParameterCollectionBuilder<DataTable<Person>>>? configure = null) =>
        Render<DataTable<Person>>(parameters =>
        {
            parameters
                .Add(table => table.Items, People)
                .Add(table => table.Columns, CreateColumns())
                .Add(table => table.Selectable, false)
                .Add(table => table.ShowPagination, false);
            configure?.Invoke(parameters);
        });

    private IRenderedComponent<DataTable<Person>> RenderWideTable(
        Action<ComponentParameterCollectionBuilder<DataTable<Person>>>? configure = null) =>
        Render<DataTable<Person>>(parameters =>
        {
            parameters
                .Add(table => table.Items, People)
                .Add(table => table.Columns, CreateWideColumns())
                .Add(table => table.Selectable, false)
                .Add(table => table.ShowToolbar, false)
                .Add(table => table.ShowPagination, false);
            configure?.Invoke(parameters);
        });

    private static DataTableState FilteredState(params DataTableColumnFilter[] filters) =>
        new() { PageSize = 50, ColumnFilters = filters };

    private static string[] ChipsOf(IRenderedComponent<DataTable<Person>> cut) =>
        cut.FindAll("[data-slot='data-table-filter-chips'] [data-filter-chip]")
            .Select(chip => chip.GetAttribute("data-filter-chip")!)
            .ToArray();

    private static string[] RenderedColumns(IRenderedComponent<DataTable<Person>> cut) =>
        cut.FindAll("th[data-column-id]")
            .Select(head => head.GetAttribute("data-column-id")!)
            .ToArray();

    private static string? WindowStart(IRenderedComponent<DataTable<Person>> cut) =>
        cut.Find("[data-slot='data-table']").GetAttribute("data-column-window-start");

    private static IElement Root(IRenderedComponent<DataTable<Person>> cut) =>
        cut.Find("[data-slot='data-table']");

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

    [Fact]
    public void FilterChips_AreOffWithoutActiveFilters()
    {
        var cut = RenderTable();

        Assert.Empty(cut.FindAll("[data-slot='data-table-filter-chips']"));
        Assert.NotNull(cut.Find("[data-slot='data-table-toolbar']"));
    }

    [Fact]
    public void FilterChips_RenderOneChipPerActiveFilterUnderTheToolbar()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.State, FilteredState(
                new DataTableColumnFilter("name", new[] { "Al" }),
                new DataTableColumnFilter("city", new[] { "Berlin", "Austin" }))));

        Assert.Equal(new[] { "name", "city" }, ChipsOf(cut));

        var chips = cut.FindAll("[data-filter-chip]");
        Assert.Contains("Name", chips[0].TextContent);
        Assert.Contains("Al", chips[0].TextContent);
        Assert.Contains("City", chips[1].TextContent);
        Assert.Contains("Austin, Berlin", chips[1].TextContent);

        // The strip is a direct child of the table root, between the toolbar and the table itself.
        Assert.NotNull(cut.Find("[data-slot='data-table'] > [data-slot='data-table-filter-chips']"));
        var toolbar = cut.Find("[data-slot='data-table-toolbar']");
        Assert.Equal(
            "data-table-filter-chips",
            toolbar.NextElementSibling?.GetAttribute("data-slot"));
    }

    [Fact]
    public void FilterChips_RemoveOnlyTheClickedFilter()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.State, FilteredState(
                new DataTableColumnFilter("name", new[] { "Al" }),
                new DataTableColumnFilter("city", new[] { "Berlin", "Austin" })))
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        Assert.Equal(new[] { "Alpha" }, Rows(cut));

        cut.Find("[data-filter-chip='name']").Click();

        var filter = Assert.Single(filters[^1]);
        Assert.Equal("city", filter.ColumnId);
        Assert.Equal(new[] { "Austin", "Berlin" }, filter.Values.ToArray());
        Assert.Equal(new[] { "city" }, ChipsOf(cut));
        Assert.Equal(5, Rows(cut).Length);
    }

    [Fact]
    public void FilterChips_ClearAllRemovesEveryFilter()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.State, FilteredState(
                new DataTableColumnFilter("name", new[] { "Al" }),
                new DataTableColumnFilter("city", new[] { "Berlin" })))
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        cut.Find("[data-filter-chips-clear]").Click();

        Assert.Empty(filters[^1]);
        Assert.Empty(cut.FindAll("[data-slot='data-table-filter-chips']"));
        Assert.Equal(6, Rows(cut).Length);
    }

    [Fact]
    public void FilterChips_OmitBlankFiltersAndConditions()
    {
        var blank = RenderTable(parameters => parameters
            .Add(table => table.State, FilteredState(
                new DataTableColumnFilter("name", new[] { "   " }),
                new DataTableColumnFilter("age", new[] { string.Empty }))));

        Assert.Empty(blank.FindAll("[data-slot='data-table-filter-chips']"));

        // An advanced group keeps its blank second slot while the first condition is edited; only
        // the active condition renders.
        var advanced = RenderTable(parameters => parameters
            .Add(table => table.State, FilteredState(new DataTableColumnFilter("age", new[] { "25" })
            {
                Conditions = new[]
                {
                    new DataTableFilterCondition("age", DataTableFilterOperator.Equals, "25"),
                    new DataTableFilterCondition("age", DataTableFilterOperator.Equals),
                },
            })));

        Assert.Equal(new[] { "age" }, ChipsOf(advanced));
        var chip = advanced.Find("[data-filter-chip='age']");
        Assert.Contains("25", chip.TextContent);
        Assert.Equal("0", chip.GetAttribute("data-filter-chip-condition"));
        Assert.Single(advanced.FindAll("[data-filter-chip]"));
    }

    [Fact]
    public void FilterChips_AdvancedGroupRendersConditionChipsAndRemovesOne()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.State, FilteredState(new DataTableColumnFilter("name", new[] { "Al", "ph" })
            {
                Conditions = new[]
                {
                    new DataTableFilterCondition("name", DataTableFilterOperator.StartsWith, "Al"),
                    new DataTableFilterCondition("name", DataTableFilterOperator.Contains, "ph"),
                },
                LogicalOperator = DataTableFilterLogicalOperator.Or,
            }))
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        var chips = cut.FindAll("[data-filter-chip='name']");
        Assert.Equal(2, chips.Count);
        Assert.Contains("Starts with Al", chips[0].TextContent);
        Assert.Contains("ph", chips[1].TextContent);
        Assert.Equal(new[] { "Alpha" }, Rows(cut));

        cut.FindAll("[data-filter-chip='name']")[0].Click();

        var filter = Assert.Single(filters[^1]);
        var condition = Assert.Single(filter.Conditions);
        Assert.Equal(DataTableFilterOperator.Contains, condition.Operator);
        Assert.Equal("ph", condition.Value);
        Assert.Equal(DataTableFilterLogicalOperator.Or, filter.LogicalOperator);
        Assert.Single(cut.FindAll("[data-filter-chip='name']"));

        // The remaining condition still filters: "ph" matches Alpha only.
        Assert.Equal(new[] { "Alpha" }, Rows(cut));
    }

    [Fact]
    public void FilterChips_CanBeTurnedOff()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowFilterChips, false)
            .Add(table => table.State, FilteredState(new DataTableColumnFilter("name", new[] { "Al" }))));

        Assert.Empty(cut.FindAll("[data-slot='data-table-filter-chips']"));
        Assert.Empty(cut.FindAll("[data-filter-chip]"));
    }

    [Fact]
    public void ShiftWheel_MovesTheColumnWindowByOneColumn()
    {
        var windows = new List<int>();
        var cut = RenderWideTable(parameters => parameters
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        Assert.Equal(new[] { "c1", "c2" }, RenderedColumns(cut));

        Root(cut).TriggerEvent("onwheel", new WheelEventArgs { DeltaY = 120, ShiftKey = true });

        Assert.Equal(new[] { "c2", "c3" }, RenderedColumns(cut));
        Assert.Equal("1", WindowStart(cut));
        Assert.Equal(new[] { 1 }, windows);

        // One column per notch, even for a long (page-mode) delta.
        Root(cut).TriggerEvent("onwheel", new WheelEventArgs { DeltaY = 480, ShiftKey = true });

        Assert.Equal(new[] { "c3", "c4" }, RenderedColumns(cut));
        Assert.Equal(new[] { 1, 2 }, windows);
    }

    [Fact]
    public void ShiftWheel_MovesBackAndClampsAtTheFirstColumn()
    {
        var windows = new List<int>();
        var cut = RenderWideTable(parameters => parameters
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindow, 1)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        Assert.Equal(new[] { "c2", "c3" }, RenderedColumns(cut));

        Root(cut).TriggerEvent("onwheel", new WheelEventArgs { DeltaY = -120, ShiftKey = true });

        Assert.Equal(new[] { "c1", "c2" }, RenderedColumns(cut));
        Assert.Equal(new[] { 0 }, windows);

        Root(cut).TriggerEvent("onwheel", new WheelEventArgs { DeltaY = -120, ShiftKey = true });

        Assert.Equal(new[] { "c1", "c2" }, RenderedColumns(cut));
        Assert.Equal(new[] { 0 }, windows);
    }

    [Fact]
    public void PlainWheel_KeepsTheWindowAndTheDefaultScroll()
    {
        var windows = new List<int>();
        var cut = RenderWideTable(parameters => parameters
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        Root(cut).TriggerEvent("onwheel", new WheelEventArgs { DeltaY = 120 });

        Assert.Equal(new[] { "c1", "c2" }, RenderedColumns(cut));
        Assert.Empty(windows);

        // No unconditional preventDefault: Blazor's modifier is per listener, so a static flag would
        // also swallow the plain wheel over the table. The handler gates on Shift instead.
        Assert.DoesNotContain(
            Root(cut).Attributes,
            attribute => attribute.Name.Contains("preventDefault", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AltArrow_MovesTheColumnWindow()
    {
        var windows = new List<int>();
        var cut = RenderWideTable(parameters => parameters
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        // The root is focusable only while a bounded window is active, so the gesture is reachable.
        Assert.Equal("0", Root(cut).GetAttribute("tabindex"));

        Root(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowRight", AltKey = true });

        Assert.Equal(new[] { "c2", "c3" }, RenderedColumns(cut));
        Assert.Equal(new[] { 1 }, windows);

        Root(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowLeft", AltKey = true });

        Assert.Equal(new[] { "c1", "c2" }, RenderedColumns(cut));
        Assert.Equal(new[] { 1, 0 }, windows);
    }

    [Fact]
    public void PlainArrow_KeepsTheWindow()
    {
        var windows = new List<int>();
        var cut = RenderWideTable(parameters => parameters
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        Root(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });
        Root(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" });
        Root(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowRight", ShiftKey = true });

        Assert.Equal(new[] { "c1", "c2" }, RenderedColumns(cut));
        Assert.Empty(windows);
    }

    [Fact]
    public void ColumnWindowGestures_NeedVirtualizeColumns()
    {
        var windows = new List<int>();
        var cut = RenderWideTable(parameters => parameters
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        Root(cut).TriggerEvent("onwheel", new WheelEventArgs { DeltaY = 120, ShiftKey = true });
        Root(cut).KeyDown(new KeyboardEventArgs { Key = "ArrowRight", AltKey = true });

        Assert.Equal(new[] { "c1", "c2", "c3", "c4", "c5", "c6" }, RenderedColumns(cut));
        Assert.Null(Root(cut).GetAttribute("data-column-window-start"));
        Assert.Null(Root(cut).GetAttribute("tabindex"));
        Assert.Empty(windows);
    }
}
