using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the row-selection action bar and the logical (RTL) direction of the Data Table chrome:
/// the bar renders only for a non-empty selection, announces its count through a live region,
/// clears the selection through <c>SelectedIdsChanged</c>, hands the count to custom content and
/// the resize handle sits on the inline end.
/// </summary>
public class DataTableSelectionBarTests : BunitContext
{
    public DataTableSelectionBarTests()
    {
        // Pin the localized default label ("{0} selected") regardless of the runner's UI culture.
        ShadcnLocalizer.Culture = CultureInfo.GetCultureInfo("en");
        // The table toolbar imports the dropdown/native-select module; the bar itself is pure markup.
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    private sealed record Payment(string Id, string Status, string Email);

    private static readonly Payment[] Payments =
    {
        new("1", "success", "ken99@example.com"),
        new("2", "processing", "Abe45@example.com"),
        new("3", "failed", "carmella@example.com"),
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
            Cell = payment => builder => builder.AddContent(0, payment.Email),
            SearchText = payment => payment.Email,
        },
    };

    private IRenderedComponent<DataTable<Payment>> RenderTable(
        Action<ComponentParameterCollectionBuilder<DataTable<Payment>>>? configure = null) =>
        Render<DataTable<Payment>>(parameters =>
        {
            parameters
                .Add(table => table.Items, Payments)
                .Add(table => table.Columns, CreateColumns())
                .Add(table => table.RowId, payment => payment.Id);
            configure?.Invoke(parameters);
        });

    [Fact]
    public void SelectionBar_RendersTheCountAsALiveRegionAndRaisesClear()
    {
        var clears = 0;
        var cut = Render<DataTableSelectionBar>(parameters => parameters
            .Add(bar => bar.SelectedCount, 3)
            .Add(bar => bar.OnClear, () => clears++));

        var root = cut.Find("[data-slot='data-table-selection-bar']");
        var count = cut.Find("[data-slot='data-table-selection-bar-count']");
        Assert.Equal("status", count.GetAttribute("role"));
        Assert.Equal("polite", count.GetAttribute("aria-live"));
        Assert.Equal("3 selected", count.TextContent.Trim());

        cut.Find("[data-slot='data-table-selection-bar-clear']").Click();
        Assert.Equal(1, clears);

        // The bar itself never mutates the count: the owner clears the selection and re-renders it.
        Assert.Equal("3 selected", cut.Find("[data-slot='data-table-selection-bar-count']").TextContent.Trim());
        Assert.NotNull(root);
    }

    [Fact]
    public void DataTable_HidesTheSelectionBarWithoutSelection()
    {
        var cut = RenderTable();

        Assert.Empty(cut.FindAll("[data-slot='data-table-selection-bar']"));
        Assert.Empty(cut.FindAll("[data-slot='data-table-selection-bar-count']"));
    }

    [Fact]
    public void DataTable_ShowsTheSelectionBarAboveTheToolbarWithTheSelectedCount()
    {
        var cut = RenderTable();

        cut.FindAll("button[aria-label='Select row']")[0].Click();

        var root = cut.Find("[data-slot='data-table']");
        var bar = root.QuerySelector("[data-slot='data-table-selection-bar']");
        Assert.NotNull(bar);
        Assert.Same(root.FirstElementChild, bar);
        Assert.Equal("1 selected", cut.Find("[data-slot='data-table-selection-bar-count']").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-slot='data-table-selection-bar-clear']"));

        cut.FindAll("button[aria-label='Select row']")[1].Click();
        Assert.Equal("2 selected", cut.Find("[data-slot='data-table-selection-bar-count']").TextContent.Trim());
    }

    [Fact]
    public void DataTable_ClearButtonEmptiesTheSelectionAndHidesTheBar()
    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        cut.FindAll("button[aria-label='Select row']")[0].Click();
        Assert.NotNull(selection);
        Assert.Single(selection!);
        Assert.NotEmpty(cut.FindAll("[data-slot='data-table-selection-bar']"));

        cut.Find("[data-slot='data-table-selection-bar-clear']").Click();

        Assert.NotNull(selection);
        Assert.Empty(selection!);
        Assert.Empty(cut.FindAll("[data-slot='data-table-selection-bar']"));
        Assert.All(
            cut.FindAll("tbody [data-slot='table-row']"),
            row => Assert.NotEqual("selected", row.GetAttribute("data-state")));
    }

    [Fact]
    public void DataTable_SelectionBarPassesTheCountToCustomContent()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.SelectionBarContent, count => builder => builder.AddContent(0, $"picked {count}")));

        cut.FindAll("button[aria-label='Select row']")[0].Click();
        cut.FindAll("button[aria-label='Select row']")[2].Click();

        var count = cut.Find("[data-slot='data-table-selection-bar-count']");
        Assert.Equal("picked 2", count.TextContent.Trim());
        // Custom content replaces the default label but the live region stays in place.
        Assert.Equal("polite", count.GetAttribute("aria-live"));
    }

    [Fact]
    public void DataTable_SelectionBarCanBeTurnedOff()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ShowSelectionBar, false));

        cut.FindAll("button[aria-label='Select row']")[0].Click();

        Assert.Empty(cut.FindAll("[data-slot='data-table-selection-bar']"));
    }

    [Fact]
    public void DataTable_ResizeHandleUsesTheLogicalEndInset()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.EnableColumnResize, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var handle = cut.Find("[data-slot='data-table-resize-handle'][data-column-id='status']");

        Assert.Contains("end-0", handle.ClassName);
        Assert.DoesNotContain("right-0", handle.ClassName);
        // The resize contract itself is unchanged.
        Assert.Equal("separator", handle.GetAttribute("role"));
        Assert.Equal("vertical", handle.GetAttribute("aria-orientation"));
    }
}
