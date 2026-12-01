using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the U9 Data Table additions: column resizing, HTML5 row reordering, inline cell editing and
/// the extracted <see cref="DataTableFilterBar{TItem}"/>. The features are opt-in, so the tests also
/// cover the untouched virtualize/pin/reorder/group/selection/pagination paths.
/// </summary>
public class DataTableImprovementsTests : BunitContext
{
    private const string ResizeModulePath = "./_content/DB.Blazor.ShadcnUI/dp-datatable.js";

    public DataTableImprovementsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        var resizeModule = JSInterop.SetupModule(ResizeModulePath);
        resizeModule.SetupVoid("bindColumnResize");
        resizeModule.SetupVoid("unbindColumnResize");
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

    private static RenderFragment<Payment> EmailCell() => payment => builder =>
        builder.AddContent(0, payment.Email.ToLowerInvariant());

    private static RenderFragment<Payment> AmountCell() => payment => builder =>
        builder.AddContent(0, payment.Amount.ToString());

    private static RenderFragment<Payment> StatusCell() => payment => builder =>
        builder.AddContent(0, payment.Status);

    private static DataTableColumn<Payment> StatusColumn() => new()
    {
        Id = "status",
        Header = "Status",
        Hideable = false,
        Cell = StatusCell(),
        SearchText = payment => payment.Status,
    };

    private static DataTableColumn<Payment> EmailColumn(
        bool editable = false,
        double? width = null,
        double? minWidth = null,
        double? maxWidth = null,
        bool resizable = true) => new()
    {
        Id = "email",
        Header = "Email",
        Cell = EmailCell(),
        SortKey = payment => payment.Email,
        SearchText = payment => payment.Email,
        Editable = editable,
        CellEditor = editable
            ? payment => builder =>
            {
                builder.OpenElement(0, "input");
                builder.AddAttribute(1, "data-cell-editor", "true");
                builder.AddAttribute(2, "value", payment.Email);
                builder.CloseElement();
            }
            : null,
        Width = width,
        MinWidth = minWidth,
        MaxWidth = maxWidth,
        Resizable = resizable,
    };

    private static DataTableColumn<Payment> AmountColumn() => new()
    {
        Id = "amount",
        Header = "Amount",
        Cell = AmountCell(),
        SortKey = payment => payment.Amount,
        SearchText = payment => payment.Amount.ToString(),
    };

    private static IReadOnlyList<DataTableColumn<Payment>> CreateColumns(
        bool editable = false,
        double? width = null,
        double? minWidth = null,
        double? maxWidth = null,
        bool emailResizable = true) => new[]
    {
        StatusColumn(),
        EmailColumn(editable, width, minWidth, maxWidth, emailResizable),
        AmountColumn(),
    };

    private static IReadOnlyList<DataTableColumn<Payment>> CreateFilterColumns() => new[]
    {
        new DataTableColumn<Payment>
        {
            Id = "status",
            Header = "Status",
            Hideable = false,
            FilterKind = DataTableColumnFilterKind.Faceted,
            FacetKey = payment => payment.Status,
            Facets = new[]
            {
                new DataTableFacetOption { Value = "success", Label = "Success" },
                new DataTableFacetOption { Value = "processing", Label = "Processing" },
                new DataTableFacetOption { Value = "failed", Label = "Failed" },
            },
            Cell = StatusCell(),
        },
        new DataTableColumn<Payment>
        {
            Id = "email",
            Header = "Email",
            FilterKind = DataTableColumnFilterKind.Text,
            FilterText = payment => payment.Email,
            Cell = EmailCell(),
        },
        AmountColumn(),
    };

    private static IElement EmailCell(IRenderedComponent<DataTable<Payment>> cut) =>
        cut.FindAll("tbody [data-slot='table-row']")[0]
            .QuerySelectorAll("[data-slot='table-cell']")[1];

    [Fact]
    public void DataTable_ResizeHandlesRenderOnlyWhenEnabled()
    {
        var disabled = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Empty(disabled.FindAll("[data-slot='data-table-resize-handle']"));
        Assert.Empty(disabled.FindAll("col[data-col-id]"));

        var enabled = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.EnableColumnResize, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Equal(3, enabled.FindAll("[data-slot='data-table-resize-handle']").Count);

        var optOut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns(emailResizable: false))
            .Add(table => table.EnableColumnResize, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Equal(2, optOut.FindAll("[data-slot='data-table-resize-handle']").Count);
        Assert.Empty(optOut.FindAll("[data-slot='data-table-resize-handle'][data-column-id='email']"));
    }

    [Fact]
    public void DataTable_ResizeHandleExposesTheSeparatorContract()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.EnableColumnResize, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var handle = cut.Find("[data-slot='data-table-resize-handle'][data-column-id='email']");
        Assert.Equal("separator", handle.GetAttribute("role"));
        Assert.Equal("vertical", handle.GetAttribute("aria-orientation"));
        Assert.Equal("0", handle.GetAttribute("tabindex"));
        Assert.Equal("Resize Email", handle.GetAttribute("aria-label"));
        Assert.Equal("48", handle.GetAttribute("data-min-width"));
    }

    [Fact]
    public void DataTable_ColumnWidthIsAppliedToTheColumnAndCells()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns(width: 180, minWidth: 96, maxWidth: 240))
            .Add(table => table.EnableColumnResize, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var col = cut.Find("col[data-col-id='email']");
        Assert.Contains("width: 180px", col.GetAttribute("style"));
        Assert.Contains("--data-table-column-width: 180px", col.GetAttribute("style"));

        var head = cut.Find("th[data-column-id='email']");
        Assert.Contains("width: 180px", head.GetAttribute("style"));

        var cell = cut.Find("td[data-column-id='email']");
        Assert.Contains("width: 180px", cell.GetAttribute("style"));

        var handle = cut.Find("[data-slot='data-table-resize-handle'][data-column-id='email']");
        Assert.Equal("96", handle.GetAttribute("data-min-width"));
        Assert.Equal("240", handle.GetAttribute("data-max-width"));
    }

    [Fact]
    public async Task DataTable_ProgrammaticWidthRaisesTheCallbackAndClamps()
    {
        var widths = new List<IReadOnlyDictionary<string, double>>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns(minWidth: 100, maxWidth: 220))
            .Add(table => table.EnableColumnResize, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ColumnWidthsChanged, value => widths.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.SetColumnWidthAsync("email", 180));
        Assert.Equal(180, widths[^1]["email"]);
        Assert.Contains("width: 180px", cut.Find("th[data-column-id='email']").GetAttribute("style"));

        await cut.InvokeAsync(() => cut.Instance.OnColumnResize("email", 20));
        Assert.Equal(100, widths[^1]["email"]);

        await cut.InvokeAsync(() => cut.Instance.OnColumnResize("email", 400));
        Assert.Equal(220, widths[^1]["email"]);
        Assert.Contains("width: 220px", cut.Find("td[data-column-id='email']").GetAttribute("style"));
    }

    [Fact]
    public void DataTable_RowsAreDraggableOnlyWhenRowReorderIsEnabled()
    {
        var disabled = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Empty(disabled.FindAll("tbody [data-slot='table-row'][draggable]"));

        var enabled = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.EnableRowReorder, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var rows = enabled.FindAll("tbody [data-slot='table-row']");
        Assert.Equal(5, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal("true", row.GetAttribute("draggable"));
            Assert.Equal("true", row.GetAttribute("data-table-row"));
        });
        Assert.NotNull(enabled.Find("[data-row-id='1']"));
    }

    [Fact]
    public void DataTable_RowDropReportsTheNewOrder()
    {
        IReadOnlyList<string>? order = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.EnableRowReorder, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.RowOrderChanged, value => order = value));

        cut.Find("[data-row-id='1']").TriggerEvent("ondragstart", new DragEventArgs());
        cut.Find("[data-row-id='3']").TriggerEvent("ondrop", new DragEventArgs());

        Assert.Equal(new[] { "2", "3", "1", "4", "5" }, order);

        // Dropping a row on its immediate neighbour used to be a silent no-op: the source now
        // takes the target's slot, so a one-step move down works.
        cut.Find("[data-row-id='1']").TriggerEvent("ondragstart", new DragEventArgs());
        cut.Find("[data-row-id='2']").TriggerEvent("ondrop", new DragEventArgs());
        Assert.Equal(new[] { "2", "1", "3", "4", "5" }, order);

        // Dropping a row onto itself is a no-op.
        cut.Find("[data-row-id='5']").TriggerEvent("ondragstart", new DragEventArgs());
        cut.Find("[data-row-id='5']").TriggerEvent("ondrop", new DragEventArgs());
        Assert.Equal(new[] { "2", "1", "3", "4", "5" }, order);
    }

    [Fact]
    public void DataTable_RowDraggablePredicateDisablesRows()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.EnableRowReorder, true)
            .Add(table => table.RowDraggable, payment => payment.Status != "failed")
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Equal("true", cut.Find("[data-row-id='1']").GetAttribute("draggable"));
        Assert.Null(cut.Find("[data-row-id='5']").GetAttribute("draggable"));
    }

    [Fact]
    public void DataTable_RowReorderIsDisabledWhileGrouped()
    {
        var columns = CreateColumns();
        columns = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "status",
                Header = "Status",
                Hideable = false,
                Cell = StatusCell(),
                GroupKey = payment => payment.Status,
            },
            columns[1],
            columns[2],
        };

        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, columns)
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.Grouping, new[] { "status" })
            .Add(table => table.EnableRowReorder, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.NotEmpty(cut.FindAll("tbody [data-group]"));
        Assert.Empty(cut.FindAll("tbody [data-slot='table-row'][draggable]"));
    }

    [Fact]
    public void DataTable_DoubleClickAndEnterStartInlineEditing()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns(editable: true))
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var cell = EmailCell(cut);
        Assert.Equal("0", cell.GetAttribute("tabindex"));
        cell.TriggerEvent("ondblclick", new MouseEventArgs { Detail = 2 });

        Assert.NotNull(cut.Find("div[data-editing='true'] input[data-cell-editor]"));
        Assert.Equal("true", EmailCell(cut).GetAttribute("data-editing"));

        // Escape returns the read-only cell.
        cut.Find("div[data-editing='true']").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Empty(cut.FindAll("div[data-editing='true']"));

        // Enter on a focused editable cell starts the editor too.
        EmailCell(cut).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.NotNull(cut.Find("div[data-editing='true']"));
    }

    [Fact]
    public void DataTable_InlineEditEnterCommitsTheCapturedValue()
    {
        DataTableCellEdit<Payment>? edit = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns(editable: true))
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.OnCellEdit, value => edit = value));

        EmailCell(cut).TriggerEvent("ondblclick", new MouseEventArgs { Detail = 2 });
        var editor = cut.Find("div[data-editing='true']");
        editor.TriggerEvent("oninput", new ChangeEventArgs { Value = "edited@example.com" });
        editor = cut.Find("div[data-editing='true']");
        editor.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.NotNull(edit);
        Assert.Equal("1", edit!.Item.Id);
        Assert.Equal("email", edit.ColumnId);
        Assert.Equal("edited@example.com", edit.Value);
        Assert.Empty(cut.FindAll("div[data-editing='true']"));
        Assert.Null(EmailCell(cut).GetAttribute("data-editing"));
    }

    [Fact]
    public void DataTable_InlineEditBlurCommitsAndEscapeCancels()
    {
        var edits = new List<DataTableCellEdit<Payment>>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns(editable: true))
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.OnCellEdit, value => edits.Add(value)));

        EmailCell(cut).TriggerEvent("ondblclick", new MouseEventArgs());
        cut.Find("div[data-editing='true']").TriggerEvent("oninput", new ChangeEventArgs { Value = "blur@example.com" });
        cut.Find("div[data-editing='true']").TriggerEvent("onfocusout", new FocusEventArgs());

        Assert.Single(edits);
        Assert.Equal("blur@example.com", edits[0].Value);

        EmailCell(cut).TriggerEvent("ondblclick", new MouseEventArgs());
        cut.Find("div[data-editing='true']").TriggerEvent("oninput", new ChangeEventArgs { Value = "discarded" });
        cut.Find("div[data-editing='true']").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.Single(edits);
        Assert.Empty(cut.FindAll("div[data-editing='true']"));
    }

    [Fact]
    public void DataTable_InlineEditIsOffWithoutEditableAndEditor()
    {
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var cell = EmailCell(cut);
        Assert.Null(cell.GetAttribute("tabindex"));
        cell.TriggerEvent("ondblclick", new MouseEventArgs { Detail = 2 });
        Assert.Empty(cut.FindAll("[data-editing]"));

        // Editable without an editor stays read-only too.
        var noEditor = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "email",
                Header = "Email",
                Editable = true,
                Cell = EmailCell(),
            },
        };

        var withoutEditor = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, noEditor)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        withoutEditor.FindAll("tbody [data-slot='table-row']")[0]
            .QuerySelectorAll("[data-slot='table-cell']")[0]
            .TriggerEvent("ondblclick", new MouseEventArgs { Detail = 2 });
        Assert.Empty(withoutEditor.FindAll("[data-editing]"));
    }

    [Fact]
    public void FilterBar_RendersFacetedControlsAndReportsSelection()
    {
        IReadOnlyList<DataTableColumnFilter>? selected = null;
        var cut = Render<DataTableFilterBar<Payment>>(parameters => parameters
            .Add(bar => bar.Columns, CreateFilterColumns())
            .Add(bar => bar.Selected, Array.Empty<DataTableColumnFilter>())
            .Add(bar => bar.SelectedChanged, value => selected = value));

        Assert.NotNull(cut.Find("[data-slot='data-table-filter-bar']"));
        Assert.NotNull(cut.Find("input[aria-label='Filter Email']"));
        Assert.Empty(cut.FindAll("button[aria-label='Reset filters']"));

        cut.Find("button[data-facet-column='status']").Click();
        cut.Find("[data-facet-value='success']").Click();

        Assert.NotNull(selected);
        var filter = Assert.Single(selected!);
        Assert.Equal("status", filter.ColumnId);
        Assert.Equal(new[] { "success" }, filter.Values.ToArray());

        // The bar is controlled: feeding the reported state back renders the badge.
        cut.Render(parameters => parameters
            .Add(bar => bar.Columns, CreateFilterColumns())
            .Add(bar => bar.Selected, selected!)
            .Add(bar => bar.SelectedChanged, value => selected = value));
        Assert.Contains("Success", cut.Find("button[data-facet-column='status']").TextContent);

        cut.Find("input[aria-label='Filter Email']").Input("abe");

        Assert.Equal(2, selected!.Count);
        Assert.Equal("abe", selected[1].Values[0]);

        cut.Render(parameters => parameters
            .Add(bar => bar.Columns, CreateFilterColumns())
            .Add(bar => bar.Selected, selected!)
            .Add(bar => bar.SelectedChanged, value => selected = value));

        cut.FindAll("[data-slot='command-item']")
            .First(item => item.TextContent.Contains("Clear filters"))
            .Click();
        Assert.Single(selected!);
        Assert.Equal("email", selected[0].ColumnId);
    }

    [Fact]
    public void FilterBar_ResetUsesOnResetAndFallsBackToSelectionCleared()
    {
        var reset = false;
        var columns = CreateFilterColumns();
        var selection = new[] { new DataTableColumnFilter("status", new[] { "success" }) };

        var cut = Render<DataTableFilterBar<Payment>>(parameters => parameters
            .Add(bar => bar.Columns, columns)
            .Add(bar => bar.Selected, selection)
            .Add(bar => bar.OnReset, () => reset = true));

        cut.Find("button[aria-label='Reset filters']").Click();
        Assert.True(reset);

        IReadOnlyList<DataTableColumnFilter>? cleared = null;
        var standalone = Render<DataTableFilterBar<Payment>>(parameters => parameters
            .Add(bar => bar.Columns, columns)
            .Add(bar => bar.Selected, selection)
            .Add(bar => bar.SelectedChanged, value => cleared = value));

        standalone.Find("button[aria-label='Reset filters']").Click();
        Assert.NotNull(cleared);
        Assert.Empty(cleared!);
    }

    [Fact]
    public void DataTable_ToolbarUsesTheFilterBarAndKeepsFacetBehaviour()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateFilterColumns())
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        Assert.NotNull(cut.Find("[data-slot='data-table-filter-bar']"));
        cut.Find("button[data-facet-column='status']").Click();
        Assert.Contains("3", cut.Find("[data-facet-value='success']").TextContent);

        cut.Find("[data-facet-value='failed']").Click();
        Assert.Single(cut.FindAll("tbody [data-slot='table-row']"));
        Assert.Equal("failed", Assert.Single(filters[^1]).Values[0]);

        cut.Find("button[aria-label='Reset filters']").Click();
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Empty(filters[^1]);
    }

    [Fact]
    public void DataTable_ResizeCoexistsWithPinningReorderAndVirtualization()
    {
        var columns = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "status",
                Header = "Status",
                Hideable = false,
                Cell = StatusCell(),
                Pinning = DataTableColumnPinning.Start,
            },
            new DataTableColumn<Payment>
            {
                Id = "email",
                Header = "Email",
                Cell = EmailCell(),
                SortKey = payment => payment.Email,
                Width = 150,
            },
            new DataTableColumn<Payment>
            {
                Id = "amount",
                Header = "Amount",
                Cell = AmountCell(),
                Pinning = DataTableColumnPinning.End,
            },
        };

        IReadOnlyList<string>? order = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, columns)
            .Add(table => table.EnableColumnResize, true)
            .Add(table => table.EnableColumnReorder, true)
            .Add(table => table.Virtualize, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ColumnOrderChanged, value => order = value));

        Assert.Equal(3, cut.FindAll("[data-slot='data-table-resize-handle']").Count);
        Assert.Equal("start", cut.Find("th[data-column-id='status']").GetAttribute("data-pinned"));
        Assert.Equal("end", cut.Find("th[data-column-id='amount']").GetAttribute("data-pinned"));
        Assert.NotEmpty(cut.FindAll("tbody [data-slot='table-row']"));

        cut.Find("[data-drag-column='email']").TriggerEvent("ondragstart", new DragEventArgs());
        cut.Find("[data-drag-column='status']").TriggerEvent("ondrop", new DragEventArgs());
        Assert.Equal(new[] { "email", "status", "amount" }, order);

        var heads = cut.FindAll("[data-slot='table-head']");
        Assert.Equal(new[] { "Status", "Email", "Amount" }, heads.Select(head => head.TextContent.Trim()).ToArray());
    }

    [Fact]
    public void DataTable_GroupingSelectionAndPaginationStillWork()
    {
        var columns = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "status",
                Header = "Status",
                Hideable = false,
                Cell = StatusCell(),
                GroupKey = payment => payment.Status,
            },
            EmailColumn(),
            AmountColumn(),
        };

        var grouped = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, columns)
            .Add(table => table.Grouping, new[] { "status" })
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Equal(3, grouped.FindAll("tbody [data-group]").Count);
        Assert.Equal(8, grouped.FindAll("tbody [data-slot='table-row']").Count);
        grouped.Find("button[aria-label='Collapse group success']").Click();
        Assert.Equal(5, grouped.FindAll("tbody [data-slot='table-row']").Count);

        IReadOnlySet<string>? selected = null;
        var paged = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.PageSize, 2)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.SelectedIdsChanged, value => selected = value));

        Assert.Equal(2, paged.FindAll("tbody [data-slot='table-row']").Count);
        paged.FindAll("button[aria-label='Select row']")[0].Click();
        Assert.NotNull(selected);
        Assert.Contains("1", selected!);

        paged.Find("button[aria-label='Go to next page']").Click();
        Assert.Contains("Page 2 of 3", paged.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal(2, paged.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Contains("monserrat44", paged.Find("[data-slot='table-body']").TextContent);
        Assert.DoesNotContain("ken99", paged.Find("[data-slot='table-body']").TextContent);
    }
}
