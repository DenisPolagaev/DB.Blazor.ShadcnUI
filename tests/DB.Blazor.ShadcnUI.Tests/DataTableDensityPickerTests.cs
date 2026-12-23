using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins F13: the density switch (compact padding and header height) and the column picker (the
/// "Showing X of Y" counter, the visibility toggles and the in-picker drag order).
/// </summary>
public class DataTableDensityPickerTests : BunitContext
{
    public DataTableDensityPickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    private sealed record Payment(string Id, string Status, string Email, int Amount);

    private static readonly Payment[] Payments =
    {
        new("1", "success", "ken99@example.com", 316),
        new("2", "success", "Abe45@example.com", 242),
    };

    private static IReadOnlyList<DataTableColumn<Payment>> CreateColumns() => new[]
    {
        new DataTableColumn<Payment>
        {
            Id = "status",
            Header = "Status",
            Cell = payment => builder => builder.AddContent(0, payment.Status),
        },
        new DataTableColumn<Payment>
        {
            Id = "email",
            Header = "Email",
            Cell = payment => builder => builder.AddContent(0, payment.Email),
        },
        new DataTableColumn<Payment>
        {
            Id = "amount",
            Header = "Amount",
            Class = "text-right",
            Cell = payment => builder => builder.AddContent(0, payment.Amount.ToString()),
        },
        new DataTableColumn<Payment>
        {
            Id = "reference",
            Header = "Reference",
            Cell = payment => builder => builder.AddContent(0, payment.Id),
        },
    };

    private IRenderedComponent<DataTable<Payment>> RenderTable(
        Action<ComponentParameterCollectionBuilder<DataTable<Payment>>>? configure = null)
    {
        return Render<DataTable<Payment>>(parameters =>
        {
            parameters
                .Add(table => table.Items, Payments)
                .Add(table => table.Columns, CreateColumns())
                .Add(table => table.Selectable, false)
                .Add(table => table.ShowPagination, false);
            configure?.Invoke(parameters);
        });
    }

    private static string[] Headers(IRenderedComponent<DataTable<Payment>> cut) =>
        cut.FindAll("[data-slot='table-head']")
            .Select(head => head.TextContent.Trim())
            .ToArray();

    private static AngleSharp.Dom.IElement Cell(IRenderedComponent<DataTable<Payment>> cut, int index) =>
        cut.FindAll("tbody [data-slot='table-row']")[0]
            .QuerySelectorAll("[data-slot='table-cell']")[index];

    [Fact]
    public void DataTable_DefaultDensityRendersTheDataAttributeAndRegularSpacing()
    {
        var cut = RenderTable();

        Assert.Equal("default", cut.Find("[data-slot='data-table']").GetAttribute("data-density"));
        var cell = Cell(cut, 1);
        Assert.DoesNotContain("py-1", cell.ClassName);
        Assert.DoesNotContain("padding: 0.25rem 0.5rem", cell.GetAttribute("style") ?? string.Empty);
        Assert.DoesNotContain("px-2", cut.Find("th[data-column-id='email']").ClassName);
        Assert.DoesNotContain("h-8", cut.Find("th[data-column-id='email']").ClassName);
        Assert.DoesNotContain("height: 2rem", cut.Find("th[data-column-id='email']").GetAttribute("style") ?? string.Empty);
    }

    [Fact]
    public void DataTable_CompactDensityAddsTheMarkerAndTighterCellClasses()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.Density, DataTableDensity.Compact));

        Assert.Equal("compact", cut.Find("[data-slot='data-table']").GetAttribute("data-density"));

        var cell = Cell(cut, 1);
        Assert.Contains("py-1", cell.ClassName);
        Assert.Contains("px-2", cell.ClassName);
        // The compact padding/height live in the stylesheet (`[data-density="compact"]`), not in an
        // inline style allocated per cell.
        Assert.DoesNotContain("padding: 0.25rem 0.5rem", cell.GetAttribute("style") ?? string.Empty);

        var header = cut.Find("th[data-column-id='email']");
        Assert.Contains("h-8", header.ClassName);
        Assert.Contains("px-2", header.ClassName);
        Assert.DoesNotContain("height: 2rem", header.GetAttribute("style") ?? string.Empty);
    }

    [Fact]
    public void DataTable_CompactDensityKeepsTheColumnClasses()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.Density, DataTableDensity.Compact));

        var amount = Cell(cut, 2);
        Assert.Contains("text-right", amount.ClassName);
        Assert.Contains("py-1", amount.ClassName);
    }

    [Fact]
    public void DataTable_ColumnPickerShowsTheCounter()
    {
        var cut = RenderTable();
        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();

        var counter = cut.Find("[data-slot='data-table-column-picker-count']");
        Assert.Equal("Showing 4 of 4", counter.TextContent.Trim());
    }

    [Fact]
    public void DataTable_ColumnPickerCounterFollowsVisibility()
    {
        var cut = RenderTable();
        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();

        cut.Find("[data-column-picker-item='amount']").Click();

        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();
        Assert.Equal("Showing 3 of 4", cut.Find("[data-slot='data-table-column-picker-count']").TextContent.Trim());
        Assert.Empty(cut.FindAll("th[data-column-id='amount']"));
    }

    [Fact]
    public void DataTable_ColumnPickerItemsAreDraggableAndReorderTheColumns()
    {
        IReadOnlyList<string>? order = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ColumnOrderChanged, value => order = value));

        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();
        var source = cut.Find("[data-column-picker-item='amount']");
        Assert.Equal("true", source.GetAttribute("draggable"));

        source.TriggerEvent("ondragstart", new DragEventArgs());
        cut.Find("[data-column-picker-item='status']").TriggerEvent("ondrop", new DragEventArgs());

        Assert.Equal(new[] { "amount", "status", "email", "reference" }, order);
        Assert.Equal(new[] { "Amount", "Status", "Email", "Reference" }, Headers(cut));
    }

    [Fact]
    public async Task DataTable_PublicMoveColumnReordersAndReports()
    {
        IReadOnlyList<string>? order = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ColumnOrderChanged, value => order = value));

        await cut.InvokeAsync(() => cut.Instance.MoveColumnAsync("reference", "status"));

        Assert.Equal(new[] { "reference", "status", "email", "amount" }, order);
        Assert.Equal(new[] { "Reference", "Status", "Email", "Amount" }, Headers(cut));
        Assert.Equal(new[] { "reference", "status", "email", "amount" }, cut.Instance.GetState().ColumnOrder);
    }

    [Fact]
    public void DataTable_ColumnPickerCanBeHiddenAndRelabelled()
    {
        var hidden = RenderTable(parameters => parameters.Add(table => table.ShowColumnPicker, false));
        Assert.Empty(hidden.FindAll("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']"));

        var labelled = RenderTable(parameters => parameters.Add(table => table.ColumnPickerLabel, "Columns"));
        Assert.Contains("Columns", labelled.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").TextContent);
    }

    [Fact]
    public void DataTable_ColumnOrderParameterSeedsThePickerOrder()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.ColumnOrder, new[] { "email", "status", "amount", "reference" }));

        Assert.Equal(new[] { "Email", "Status", "Amount", "Reference" }, Headers(cut));
        Assert.Equal(
            new[] { "email", "status", "amount", "reference" },
            cut.Instance.GetState().ColumnOrder.ToArray());

        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();
        Assert.Equal(4, cut.FindAll("[data-column-picker-item]").Count);
        Assert.Equal(
            new[] { "email", "status", "amount", "reference" },
            cut.FindAll("[data-column-picker-item]").Select(item => item.GetAttribute("data-column-picker-item")).ToArray());
    }
}
