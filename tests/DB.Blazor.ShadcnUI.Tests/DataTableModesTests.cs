using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the DataTable filter-surface modes and the built-in column-window navigation: the
/// <c>ShowFilterBar</c>/<c>ShowFilterMenu</c> combinations, the absent empty toolbar, the
/// previous/next window buttons (movement, clamping, disabled bounds) and the docs example that
/// composes the menu, the selection action bar and the window controls.
/// </summary>
public class DataTableModesTests : BunitContext
{
    public DataTableModesTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private sealed record Person(string Id, string Name, string City, int Age);

    private static readonly Person[] People =
    {
        new("1", "Alpha", "Berlin", 30),
        new("2", "Bravo", "Austin", 25),
    };

    private static DataTableColumn<Person> Column(string id, DataTableColumnFilterKind filter = DataTableColumnFilterKind.None) =>
        new()
        {
            Id = id,
            Header = id.ToUpperInvariant(),
            Cell = person => builder => builder.AddContent(0, id + ":" + person.Id),
            FilterKind = filter,
            FilterText = person => id + ":" + person.Id,
        };

    /// <summary>Six unpinned columns so a window of two has five possible starts (0..4).</summary>
    private static IReadOnlyList<DataTableColumn<Person>> CreateColumns() =>
    [
        Column("c1", DataTableColumnFilterKind.Text),
        Column("c2"),
        Column("c3"),
        Column("c4"),
        Column("c5"),
        Column("c6"),
    ];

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

    private static string[] RenderedColumns(IRenderedComponent<DataTable<Person>> cut) =>
        cut.FindAll("th[data-column-id]")
            .Select(head => head.GetAttribute("data-column-id")!)
            .ToArray();

    private static string? WindowStart(IRenderedComponent<DataTable<Person>> cut) =>
        cut.Find("[data-slot='data-table']").GetAttribute("data-column-window-start");

    [Fact]
    public void FilterBar_RendersByDefaultAndTheMenuStaysOff()
    {
        var cut = RenderTable();

        Assert.NotNull(cut.Find("[data-slot='data-table-filter-bar']"));
        Assert.Empty(cut.FindAll("[data-slot='data-table-filter-menu']"));
        Assert.Empty(cut.FindAll("[data-filter-menu-trigger]"));
    }

    [Fact]
    public void FilterBar_FalseRendersOnlyTheMenu()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterBar, false)
            .Add(table => table.ShowFilterMenu, true));

        Assert.Empty(cut.FindAll("[data-slot='data-table-filter-bar']"));
        Assert.Empty(cut.FindAll("input[aria-label='Filter table']"));
        Assert.NotNull(cut.Find("[data-slot='data-table-filter-menu']"));
        Assert.NotNull(cut.Find("button[data-filter-menu-trigger]"));
    }

    [Fact]
    public void FilterBar_AndMenuRenderTogetherWhenBothAreOn()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowFilterBar, true)
            .Add(table => table.ShowFilterMenu, true));

        Assert.NotNull(cut.Find("[data-slot='data-table-filter-bar']"));
        Assert.NotNull(cut.Find("[data-slot='data-table-filter-menu']"));
    }

    [Fact]
    public void Toolbar_IsNotRenderedWhenEveryFilterSurfaceAndActionIsOff()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterBar, false)
            .Add(table => table.ShowFilterMenu, false)
            .Add(table => table.ShowColumnPicker, false));

        Assert.Empty(cut.FindAll("[data-slot='data-table-toolbar']"));
        Assert.NotNull(cut.Find("[data-slot='data-table']"));
        Assert.NotEmpty(RenderedColumns(cut));
    }

    [Fact]
    public void Toolbar_StillRendersForAnActionWhenEveryFilterSurfaceIsOff()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterBar, false)
            .Add(table => table.ShowFilterMenu, false));

        Assert.NotNull(cut.Find("[data-slot='data-table-toolbar']"));
        Assert.NotNull(cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']"));
        Assert.Empty(cut.FindAll("[data-slot='data-table-filter-bar']"));
    }

    [Fact]
    public void ColumnWindowControls_AreOffByDefault()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2));

        Assert.NotNull(cut.Find("[data-columns-virtualized]"));
        Assert.Empty(cut.FindAll("[data-slot='data-table-column-window']"));
        Assert.Empty(cut.FindAll("[data-column-window-forward]"));
    }

    [Fact]
    public void ColumnWindowControls_DoNotRenderWithoutABoundedWindow()
    {
        var notVirtualized = RenderTable(parameters => parameters
            .Add(table => table.ShowColumnWindowControls, true));

        Assert.Empty(notVirtualized.FindAll("[data-slot='data-table-column-window']"));

        var fits = RenderTable(parameters => parameters
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 6)
            .Add(table => table.ShowColumnWindowControls, true));

        Assert.Empty(fits.FindAll("[data-slot='data-table-column-window']"));
    }

    [Fact]
    public void ColumnWindowControls_MoveTheWindowAndReport()
    {
        var windows = new List<int>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ShowColumnWindowControls, true)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        Assert.Equal(new[] { "c1", "c2" }, RenderedColumns(cut));
        Assert.Equal("0", WindowStart(cut));
        Assert.True(cut.Find("[data-column-window-back]").HasAttribute("disabled"));
        Assert.False(cut.Find("[data-column-window-forward]").HasAttribute("disabled"));

        cut.Find("[data-column-window-forward]").Click();

        Assert.Equal(new[] { "c2", "c3" }, RenderedColumns(cut));
        Assert.Equal("1", WindowStart(cut));
        Assert.Equal(new[] { 1 }, windows);
        Assert.False(cut.Find("[data-column-window-back]").HasAttribute("disabled"));

        cut.Find("[data-column-window-back]").Click();

        Assert.Equal(new[] { "c1", "c2" }, RenderedColumns(cut));
        Assert.Equal(0, windows[^1]);

        // The pointer-free navigation is purely table-driven: no consumer scroll handler ran.
        Assert.Equal(2, windows.Count);
    }

    [Fact]
    public void ColumnWindowControls_DisableAtBothBounds()
    {
        var windows = new List<int>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindow, 4)
            .Add(table => table.ShowColumnWindowControls, true)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        Assert.Equal(new[] { "c5", "c6" }, RenderedColumns(cut));
        Assert.Equal("4", WindowStart(cut));
        Assert.False(cut.Find("[data-column-window-back]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-column-window-forward]").HasAttribute("disabled"));

        cut.Find("[data-column-window-forward]").Click();

        Assert.Equal("4", WindowStart(cut));
        Assert.Empty(windows);
    }

    [Fact]
    public void ColumnWindowControls_KeepTheClampingContract()
    {
        var windows = new List<int>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.VirtualizeColumns, true)
            .Add(table => table.VisibleColumnCount, 2)
            .Add(table => table.ColumnWindow, 99)
            .Add(table => table.ShowColumnWindowControls, true)
            .Add(table => table.ColumnWindowChanged, value => windows.Add(value)));

        Assert.Equal(new[] { 4 }, windows);
        Assert.Equal("4", WindowStart(cut));
        Assert.Equal(new[] { "c5", "c6" }, RenderedColumns(cut));
        Assert.True(cut.Find("[data-column-window-forward]").HasAttribute("disabled"));
        Assert.False(cut.Find("[data-column-window-back]").HasAttribute("disabled"));
    }

    [Fact]
    public void DocsPage_RendersTheFilterMenuSelectionAndWindowExample()
    {
        var cut = Render<DataTableDocs>(parameters => parameters.Add(docs => docs.Slug, "data-table"));

        IElement Section() => cut.FindAll("h3.docs-example-title")
            .First(title => title.TextContent.Trim() == "Filter Menu, Selection and Column Window")
            .NextElementSibling!;

        Assert.NotNull(Section().QuerySelector("button[data-filter-menu-trigger]"));
        Assert.Null(Section().QuerySelector("[data-slot='data-table-filter-bar']"));
        Assert.NotNull(Section().QuerySelector("button[data-column-window-back]"));
        Assert.NotNull(Section().QuerySelector("button[data-column-window-forward]"));

        Section().QuerySelector("button[aria-label='Select row']")!.Click();

        var bar = Section().QuerySelector("[data-slot='data-table-selection-bar']");
        Assert.NotNull(bar);
        Assert.Contains("Archive", bar!.TextContent);
    }
}
