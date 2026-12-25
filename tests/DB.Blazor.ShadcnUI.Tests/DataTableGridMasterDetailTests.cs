using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Covers the grid and master-detail additions of the DataTable: the split detail panel, the
/// asynchronous detail loader with loading/error states, cell range attributes, paste/fill events,
/// undo/redo history and row pinning.
/// </summary>
public class DataTableGridMasterDetailTests : BunitContext
{
    public DataTableGridMasterDetailTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private sealed record Row(string Id, string Name, string Email, int Amount);

    private static readonly Row[] Rows =
    [
        new("1", "Alpha", "alpha@example.com", 100),
        new("2", "Beta", "beta@example.com", 200),
        new("3", "Gamma", "gamma@example.com", 300),
        new("4", "Delta", "delta@example.com", 400),
        new("5", "Epsilon", "epsilon@example.com", 500),
    ];

    private static IReadOnlyList<DataTableColumn<Row>> CreateColumns() =>
    [
        new DataTableColumn<Row>
        {
            Id = "name",
            Header = "Name",
            Cell = row => builder => builder.AddContent(0, row.Name),
            SortKey = row => row.Name,
            ExportValue = row => row.Name,
            SearchText = row => row.Name,
        },
        new DataTableColumn<Row>
        {
            Id = "email",
            Header = "Email",
            Cell = row => builder => builder.AddContent(0, row.Email),
            SortKey = row => row.Email,
            ExportValue = row => row.Email,
            SearchText = row => row.Email,
            Editable = true,
            CellEditor = row => builder =>
            {
                builder.OpenElement(0, "input");
                builder.AddAttribute(1, "data-cell-editor", "true");
                builder.AddAttribute(2, "value", row.Email);
                builder.CloseElement();
            },
        },
        new DataTableColumn<Row>
        {
            Id = "amount",
            Header = "Amount",
            Cell = row => builder => builder.AddContent(0, row.Amount.ToString()),
            SortKey = row => row.Amount,
            ExportValue = row => row.Amount,
            SearchText = row => row.Amount.ToString(),
        },
    ];

    private IRenderedComponent<DataTable<Row>> RenderTable(
        Action<ComponentParameterCollectionBuilder<DataTable<Row>>>? configure = null)
    {
        return Render<DataTable<Row>>(parameters =>
        {
            parameters
                .Add(table => table.Items, Rows)
                .Add(table => table.Columns, CreateColumns())
                .Add(table => table.RowId, row => row.Id);
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public async Task SplitDetail_RowClickOpensAndSwitchesTheDetailPanel()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowDetailMode, DataTableRowDetailMode.Split)
            .Add(table => table.RowDetail, row => builder => builder.AddContent(0, "Detail of " + row.Email))
            .Add(table => table.DetailPanelTitle, "Selection"));

        Assert.Null(cut.Find("[data-slot='data-table-detail-panel']").QuerySelector("[data-testid='none']"));
        Assert.Contains("Select a row to view details.", cut.Find("[data-slot='data-table-detail-panel']").TextContent);
        Assert.Equal("true", cut.Find("[data-slot='data-table']").GetAttribute("data-detail-split"));

        var firstRow = cut.Find("tr[data-row-key='1']");
        await firstRow.ClickAsync(new MouseEventArgs());
        cut.WaitForAssertion(() =>
        {
            var panel = cut.Find("[data-slot='data-table-detail-panel']");
            Assert.Contains("Detail of alpha@example.com", panel.TextContent);
        });

        await cut.Find("tr[data-row-key='2']").ClickAsync(new MouseEventArgs());
        cut.WaitForAssertion(() =>
        {
            var panel = cut.Find("[data-slot='data-table-detail-panel']");
            Assert.Contains("Detail of beta@example.com", panel.TextContent);
            Assert.DoesNotContain("Detail of alpha@example.com", panel.TextContent);
        });

        // The active row is marked and the control points at the panel.
        Assert.Equal("true", cut.Find("tr[data-row-key='2']").GetAttribute("data-active-row"));
        var expander = cut.Find("tr[data-row-key='2'] button[aria-controls]");
        Assert.Equal(cut.Find("[data-slot='data-table-detail-panel']").Id, expander.GetAttribute("aria-controls"));
        Assert.Equal("true", expander.GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task SplitDetail_AsyncLoaderShowsLoadingThenContent()
    {
        var gate = new TaskCompletionSource<RenderFragment<Row>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowDetailMode, DataTableRowDetailMode.Split)
            .Add(table => table.LoadRowDetail, async row =>
            {
                calls++;
                await gate.Task;
                return (RenderFragment<Row>)(item => builder => builder.AddContent(0, "Loaded " + item.Email));
            })
            .Add(table => table.RowDetailLoadingTemplate,
                row => builder => builder.AddContent(0, "Loading " + row.Email)));

        await cut.Find("tr[data-row-key='1']").ClickAsync(new MouseEventArgs());
        cut.WaitForAssertion(() =>
            Assert.Contains("Loading alpha@example.com", cut.Find("[data-slot='data-table-detail-panel']").TextContent));
        Assert.Equal(1, calls);

        gate.SetResult((RenderFragment<Row>)(item => builder => builder.AddContent(0, "Loaded " + item.Email)));
        cut.WaitForAssertion(() =>
        {
            var panel = cut.Find("[data-slot='data-table-detail-panel']");
            Assert.Contains("Loaded alpha@example.com", panel.TextContent);
        });

        // Re-clicking the same row does not issue a second request.
        await cut.Find("tr[data-row-key='1']").ClickAsync(new MouseEventArgs());
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task SplitDetail_AsyncLoaderShowsErrorAndRetriesAfterClear()
    {
        var fail = true;
        var calls = 0;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowDetailMode, DataTableRowDetailMode.Split)
            .Add(table => table.LoadRowDetail, row =>
            {
                calls++;
                if (fail)
                {
                    throw new InvalidOperationException("boom");
                }

                return Task.FromResult((RenderFragment<Row>)(item => builder => builder.AddContent(0, "Recovered " + item.Email)));
            }));

        await cut.Find("tr[data-row-key='1']").ClickAsync(new MouseEventArgs());
        cut.WaitForAssertion(() =>
            Assert.Contains("Could not load row details.", cut.Find("[data-slot='data-table-detail-error']").TextContent));

        fail = false;
        cut.Instance.ClearRowDetailCache();
        cut.Render();
        cut.WaitForAssertion(() =>
        {
            var panel = cut.Find("[data-slot='data-table-detail-panel']");
            Assert.Contains("Recovered alpha@example.com", panel.TextContent);
        });
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task SplitDetail_ResizeUpdatesWidthAndCollapseClearsExpansion()
    {
        double? reported = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowDetailMode, DataTableRowDetailMode.Split)
            .Add(table => table.RowDetail, row => builder => builder.AddContent(0, "Detail"))
            .Add(table => table.DetailPanelWidth, 320d)
            .Add(table => table.DetailPanelWidthChanged, (double width) => reported = width));

        await cut.Find("tr[data-row-key='1']").ClickAsync(new MouseEventArgs());
        cut.WaitForAssertion(() => Assert.Contains("Detail", cut.Find("[data-slot='data-table-detail-panel']").TextContent));

        Assert.NotNull(cut.Find("[data-slot='data-table-detail-resizer']"));
        await cut.InvokeAsync(() => cut.Instance.OnDetailResize(420));
        Assert.Equal(420, reported);
        Assert.Contains("width: 420px", cut.Find("[data-slot='data-table-detail-panel']").GetAttribute("style"));

        await cut.InvokeAsync(() => cut.Instance.CollapseDetailAsync());
        Assert.Contains("Select a row to view details.", cut.Find("[data-slot='data-table-detail-panel']").TextContent);
        Assert.Null(cut.Find("tr[data-row-key='1']").GetAttribute("data-active-row"));
    }

    [Fact]
    public void InlineDetail_UsesAsyncLoaderAndAriaControls()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowDetailMode, DataTableRowDetailMode.Inline)
            .Add(table => table.LoadRowDetail, row =>
                Task.FromResult((RenderFragment<Row>)(item => builder => builder.AddContent(0, "Inline " + item.Email)))));

        var expander = cut.Find("tr[data-row-key='1'] button[aria-controls]");
        expander.Click();
        cut.WaitForAssertion(() => Assert.Contains("Inline alpha@example.com", cut.Find("[data-detail-row='true']").TextContent));
        Assert.Equal(expander.GetAttribute("aria-controls"), cut.Find("[data-detail-row='true']").Id);
    }

    [Fact]
    public void RowPinning_RendersTopAndBottomRowsAndExcludesThemFromThePage()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.PageSize, 2)
            .Add(table => table.PinnedRowIds, new HashSet<string> { "4" })
            .Add(table => table.PinnedBottomRowIds, new HashSet<string> { "5" }));

        var top = cut.Find("tr[data-row-key='4']");
        var bottom = cut.Find("tr[data-row-key='5']");
        Assert.Equal("top", top.GetAttribute("data-pinned-row"));
        Assert.Equal("bottom", bottom.GetAttribute("data-pinned-row"));
        Assert.Equal(2, cut.FindAll("[data-slot='table-body'] tr[data-row-key]").Count(r => r.GetAttribute("data-pinned-row") is null));

        // The pinned rows are not duplicated in the regular page rows: two page rows plus two pinned.
        Assert.Equal(4, cut.FindAll("[data-slot='table-body'] tr[data-row-key]").Count);
    }

    [Fact]
    public async Task RowPinning_ProgrammaticPinUnpinRaisesEventsAndState()
    {
        IReadOnlySet<string>? top = null;
        IReadOnlySet<string>? bottom = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.PinnedRowIdsChanged, value => top = value)
            .Add(table => table.PinnedBottomRowIdsChanged, value => bottom = value));

        await cut.InvokeAsync(() => cut.Instance.PinRowAsync("3", DataTableRowPosition.Top));
        Assert.Equal(["3"], top);
        Assert.Contains(cut.FindAll("tr[data-pinned-row='top']"), row => row.GetAttribute("data-row-key") == "3");
        Assert.Contains("3", cut.Instance.GetState().PinnedRowIds!);

        await cut.InvokeAsync(() => cut.Instance.PinRowAsync("5", DataTableRowPosition.Bottom));
        Assert.Equal(["5"], bottom);
        Assert.Equal("bottom", cut.Find("tr[data-row-key='5']").GetAttribute("data-pinned-row"));

        await cut.InvokeAsync(() => cut.Instance.PinRowAsync("3", DataTableRowPosition.None));
        Assert.Empty(top!);
        Assert.DoesNotContain("3", cut.Instance.GetState().PinnedRowIds!);
    }

    [Fact]
    public void CellRange_RendersGridAttributesAndClipboardValues()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.EnableCellRangeSelection, true));

        var cell = cut.Find("tr[data-row-key='1'] td[data-column-id='email']");
        Assert.Equal("true", cell.GetAttribute("data-grid-cell"));
        Assert.Equal("alpha@example.com", cell.GetAttribute("data-cell-value"));
        Assert.Equal("1", cut.Find("tr[data-row-key='1']").GetAttribute("data-row-key"));

        var plain = RenderTable();
        Assert.Null(plain.Find("tr[data-row-key='1'] td[data-column-id='email']").GetAttribute("data-grid-cell"));
    }

    [Fact]
    public async Task PasteAndFill_JsInvokableReportsResolvedCells()
    {
        DataTableCellsPasteEventArgs? pasted = null;
        DataTableCellsFillEventArgs? filled = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.EnableCellRangeSelection, true)
            .Add(table => table.CellsPasted, args => pasted = args)
            .Add(table => table.CellsFilled, args => filled = args));

        await cut.InvokeAsync(() => cut.Instance.OnPasteCellsAsync(
            "1",
            "email",
            "[{\"rowKey\":\"1\",\"columnId\":\"email\",\"value\":\"pasted@example.com\"},{\"rowKey\":\"2\",\"columnId\":\"amount\",\"value\":\"777\"}]"));
        Assert.NotNull(pasted);
        Assert.Equal("1", pasted!.StartRowKey);
        Assert.Equal("email", pasted.StartColumnId);
        Assert.Equal(2, pasted.Cells.Count);
        Assert.Equal("pasted@example.com", pasted.Cells[0].Value);
        Assert.Equal("777", pasted.Cells[1].Value);

        await cut.InvokeAsync(() => cut.Instance.OnFillCellsAsync(
            "1",
            "name",
            "[{\"rowKey\":\"3\",\"columnId\":\"name\",\"value\":\"Alpha\"}]"));
        Assert.NotNull(filled);
        Assert.Single(filled!.Cells);
        Assert.Equal("Alpha", filled.Cells[0].Value);
    }

    [Fact]
    public async Task UndoRedo_ReplaysInlineEditsThroughOnCellEdit()
    {
        var edits = new List<DataTableCellEdit<Row>>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.EnableUndoRedo, true)
            .Add(table => table.OnCellEdit, edit => edits.Add(edit)));

        var cell = cut.Find("tr[data-row-key='1'] td[data-column-id='email']");
        cell.TriggerEvent("ondblclick", new MouseEventArgs { Detail = 2 });
        cut.Find("div[data-editing='true']").TriggerEvent("oninput", new ChangeEventArgs { Value = "edited@example.com" });
        cut.Find("div[data-editing='true']").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Single(edits);
        Assert.Equal("edited@example.com", edits[0].Value);
        Assert.True(cut.Instance.CanUndo);
        Assert.False(cut.Instance.CanRedo);
        Assert.Equal(1, cut.Instance.UndoCount);

        await cut.InvokeAsync(() => cut.Instance.UndoAsync());
        Assert.Equal(2, edits.Count);
        Assert.Equal("alpha@example.com", edits[1].Value);
        Assert.False(cut.Instance.CanUndo);
        Assert.True(cut.Instance.CanRedo);

        await cut.InvokeAsync(() => cut.Instance.RedoAsync());
        Assert.Equal(3, edits.Count);
        Assert.Equal("edited@example.com", edits[2].Value);
        Assert.True(cut.Instance.CanUndo);
        Assert.False(cut.Instance.CanRedo);
    }

    [Fact]
    public async Task UndoRedo_DisabledDoesNotRecordHistory()
    {
        var edits = new List<DataTableCellEdit<Row>>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.OnCellEdit, edit => edits.Add(edit)));

        cut.Find("tr[data-row-key='1'] td[data-column-id='email']")
            .TriggerEvent("ondblclick", new MouseEventArgs { Detail = 2 });
        cut.Find("div[data-editing='true']").TriggerEvent("oninput", new ChangeEventArgs { Value = "edited@example.com" });
        cut.Find("div[data-editing='true']").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Single(edits);
        Assert.False(cut.Instance.CanUndo);
        await cut.InvokeAsync(() => cut.Instance.UndoAsync());
        Assert.Single(edits);
    }

    [Fact]
    public async Task GridShortcuts_UndoRedoActionsAreHandledByShortcutBridge()
    {
        var edits = new List<DataTableCellEdit<Row>>();
        var cut = RenderTable(parameters => parameters
            .Add(table => table.EnableUndoRedo, true)
            .Add(table => table.OnCellEdit, edit => edits.Add(edit)));

        cut.Find("tr[data-row-key='1'] td[data-column-id='email']")
            .TriggerEvent("ondblclick", new MouseEventArgs { Detail = 2 });
        cut.Find("div[data-editing='true']").TriggerEvent("oninput", new ChangeEventArgs { Value = "shortcut@example.com" });
        cut.Find("div[data-editing='true']").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("undo"));
        Assert.Equal("alpha@example.com", edits[^1].Value);
        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("redo"));
        Assert.Equal("shortcut@example.com", edits[^1].Value);
    }
}
