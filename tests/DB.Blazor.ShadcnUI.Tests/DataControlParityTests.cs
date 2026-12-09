using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Data-component additions: DataTable selection modes, row/cell events, loading,
/// custom rows and header visibility; the EventCalendar, Kanban and Gantt templates and callbacks;
/// and the Tree lazy-load retry, expand-all and item events.
/// </summary>
public class DataControlParityTests : BunitContext
{
    private const string TreeModulePath = "./_content/DB.Blazor.ShadcnUI/dp-tree.js";

    public DataControlParityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        var tree = JSInterop.SetupModule(TreeModulePath);
        tree.SetupVoid("bindTree");
        tree.SetupVoid("unbindTree");
        tree.SetupVoid("focusTreeItem");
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
            Cell = payment => builder => builder.AddContent(0, payment.Amount.ToString(CultureInfo.InvariantCulture)),
            SortKey = payment => payment.Amount,
            SearchText = payment => payment.Amount.ToString(CultureInfo.InvariantCulture),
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

    [Fact]
    public void DataTable_DefaultSelectionModeIsTheCheckBoxColumn()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id));

        Assert.Equal(5, cut.FindAll("button[aria-label='Select row']").Count);
        Assert.Single(cut.FindAll("button[aria-label='Select all']"));
    }

    [Fact]
    public void DataTable_SelectionModeNoneDisablesSelectionButKeepsRowClick()
    {
        Payment? clicked = null;
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.SelectionMode, DataTableSelectionMode.None)
            .Add(table => table.RowClick, item => clicked = item)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        Assert.Empty(cut.FindAll("button[aria-label='Select row']"));
        Assert.Empty(cut.FindAll("button[aria-label='Select all']"));

        cut.FindAll("tbody [data-slot='table-row']")[0].Click();

        Assert.Equal("1", clicked?.Id);
        Assert.Null(selection);
        Assert.NotEqual("selected", cut.FindAll("tbody [data-slot='table-row']")[0].GetAttribute("data-state"));
    }

    [Fact]
    public void DataTable_SingleSelectionReplacesTheSelectedRow()
    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.SelectionMode, DataTableSelectionMode.Single)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        Assert.Empty(cut.FindAll("button[aria-label='Select row']"));

        var rows = cut.FindAll("tbody [data-slot='table-row']");
        rows[0].Click();

        Assert.Equal("1", Assert.Single(selection!));
        Assert.Equal("selected", cut.FindAll("tbody [data-slot='table-row']")[0].GetAttribute("data-state"));

        cut.FindAll("tbody [data-slot='table-row']")[1].Click();

        Assert.Equal("2", Assert.Single(selection!));
        Assert.Equal("selected", cut.FindAll("tbody [data-slot='table-row']")[1].GetAttribute("data-state"));
        Assert.Null(cut.FindAll("tbody [data-slot='table-row']")[0].GetAttribute("data-state"));
    }

    [Fact]
    public void DataTable_SelectableFalseOverridesAnySelectionMode()
    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.SelectionMode, DataTableSelectionMode.Single)
            .Add(table => table.Selectable, false)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        cut.FindAll("tbody [data-slot='table-row']")[0].Click();

        Assert.Null(selection);
        Assert.Null(cut.FindAll("tbody [data-slot='table-row']")[0].GetAttribute("data-state"));
    }

    [Fact]
    public void DataTable_MultipleSelectionTogglesTheClickedRow()    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.SelectionMode, DataTableSelectionMode.Multiple)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        cut.FindAll("tbody [data-slot='table-row']")[0].Click();
        Assert.Equal("1", Assert.Single(selection!));

        cut.FindAll("tbody [data-slot='table-row']")[0].Click();
        Assert.Empty(selection!);
        Assert.Null(cut.FindAll("tbody [data-slot='table-row']")[0].GetAttribute("data-state"));
    }

    [Fact]
    public void DataTable_RowAndCellEventsCarryTheItemAndColumn()
    {
        Payment? clicked = null;
        Payment? doubleClicked = null;
        DataTableCellEventArgs<Payment>? cellClicked = null;
        DataTableCellEventArgs<Payment>? contextMenu = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowClick, item => clicked = item)
            .Add(table => table.RowDoubleClick, item => doubleClicked = item)
            .Add(table => table.CellClick, args => cellClicked = args)
            .Add(table => table.CellContextMenu, args => contextMenu = args));

        cut.FindAll("tbody [data-slot='table-row']")[0].Click();
        cut.FindAll("tbody [data-slot='table-row']")[0].TriggerEvent("ondblclick", new MouseEventArgs());

        Assert.Equal("1", clicked?.Id);
        Assert.Equal("1", doubleClicked?.Id);

        cut.FindAll("tbody [data-slot='table-cell']")[1].Click();
        cut.FindAll("tbody [data-slot='table-cell']")[1].TriggerEvent("oncontextmenu", new MouseEventArgs());

        Assert.NotNull(cellClicked);
        Assert.Equal("1", cellClicked!.Item.Id);
        Assert.Equal("email", cellClicked.Column.Id);
        Assert.NotNull(contextMenu);
        Assert.Equal("email", contextMenu!.Column.Id);
    }

    [Fact]
    public void DataTable_ClickableRowActivatesFromTheKeyboard()
    {
        Payment? clicked = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowClick, item => clicked = item));

        var row = cut.FindAll("tbody [data-slot='table-row']")[0];
        Assert.Equal("0", row.GetAttribute("tabindex"));

        row.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("1", clicked?.Id);

        clicked = null;
        cut.FindAll("tbody [data-slot='table-row']")[0].KeyDown(new KeyboardEventArgs { Key = " " });
        Assert.Equal("1", clicked?.Id);
    }

    [Fact]
    public void DataTable_SelectionSurvivesFilteringAndPaging()
    {
        IReadOnlySet<string>? selection = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.PageSize, 2)
            .Add(table => table.SelectedIdsChanged, ids => selection = ids));

        cut.FindAll("button[aria-label='Select row']")[0].Click();
        Assert.Equal("1", Assert.Single(selection!));

        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Equal("1", Assert.Single(selection!));

        cut.Find("button[aria-label='Go to previous page']").Click();
        Assert.Equal("selected", cut.FindAll("tbody [data-slot='table-row']")[0].GetAttribute("data-state"));

        cut.Find("input[data-slot='input']").Input("processing");
        cut.Find("input[data-slot='input']").Input(string.Empty);

        Assert.Equal("selected", cut.FindAll("tbody [data-slot='table-row']")[0].GetAttribute("data-state"));
        Assert.Equal("1", Assert.Single(selection!));
    }

    [Fact]
    public void DataTable_ShowHeaderFalseHidesTheHeaderOnly()
    {
        var cut = RenderTable(parameters => parameters.Add(table => table.ShowHeader, false));

        Assert.Empty(cut.FindAll("[data-slot='table-header']"));
        Assert.Single(cut.FindAll("[data-slot='table-body']"));
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
    }

    [Fact]
    public void DataTable_IsLoadingRendersTheLoadingRowAndAriaBusy()
    {
        var cut = RenderTable(parameters => parameters.Add(table => table.IsLoading, true));

        Assert.Equal("true", cut.Find("[data-slot='data-table']").GetAttribute("aria-busy"));
        Assert.Single(cut.FindAll("[data-slot='data-table-loading']"));
        Assert.Contains("Loading", cut.Find("[data-slot='data-table-loading']").TextContent);

        var empty = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Array.Empty<Payment>())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.IsLoading, true));
        Assert.Single(empty.FindAll("[data-slot='data-table-loading']"));
        Assert.DoesNotContain("No results.", empty.Markup);
    }

    [Fact]
    public void DataTable_RowRenderReplacesTheVisibleColumnCells()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowRender, payment => builder => builder.AddContent(0, "CUSTOM-" + payment.Id)));

        var row = cut.FindAll("tbody [data-slot='table-row']")[0];
        Assert.Contains("CUSTOM-1", row.TextContent);
        Assert.Single(row.QuerySelectorAll("[data-slot='table-cell']"));
    }

    [Fact]
    public void EventCalendar_RendersTheAppointmentAndHeaderTemplates()
    {
        var anchor = new DateOnly(2026, 12, 14);
        var cut = Render<EventCalendar>(parameters => parameters
            .Add(calendar => calendar.Appointments, new[]
            {
                new CalendarAppointment
                {
                    Id = "standup",
                    Title = "Standup",
                    Start = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero),
                    End = new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero),
                },
            })
            .Add(calendar => calendar.Date, anchor)
            .Add(calendar => calendar.View, EventCalendarView.Week)
            .Add(calendar => calendar.Culture, CultureInfo.InvariantCulture)
            .Add(calendar => calendar.WeekStartsOn, DayOfWeek.Sunday)
            .Add(calendar => calendar.AppointmentTemplate,
                appointment => builder => builder.AddContent(0, "APPT-" + appointment.Id))
            .Add(calendar => calendar.HeaderTemplate,
                context => builder => builder.AddContent(0, "HEADER-" + context.Title)));

        Assert.Contains("APPT-standup", cut.Find("[data-slot='event-calendar-appointment'][data-id='standup']").TextContent);
        Assert.Contains("HEADER-", cut.Find("[data-slot='event-calendar-title']").TextContent);
        Assert.Contains("HEADER-", cut.Find("[data-slot='event-calendar-day-header']").TextContent);
    }

    [Fact]
    public void Kanban_RaisesCardClickedAndRendersTheColumnTemplate()
    {
        KanbanCard? clicked = null;
        var cut = Render<Kanban>(parameters => parameters
            .Add(kanban => kanban.Columns, Board())
            .Add(kanban => kanban.CardClicked, card => clicked = card));

        cut.Find("[data-slot='kanban-card'][data-card-id='a']").Click();
        Assert.Equal("a", clicked?.Id);

        var templated = Render<Kanban>(parameters => parameters
            .Add(kanban => kanban.Columns, Board())
            .Add(kanban => kanban.ColumnTemplate,
                column => builder => builder.AddContent(0, "COL-" + column.Id)));

        Assert.Contains("COL-todo", templated.Find("[data-slot='kanban-column'][data-column-id='todo']").TextContent);
        Assert.Empty(templated.FindAll("[data-slot='kanban-column-header']"));
    }

    [Fact]
    public void Kanban_AddCardTextAndShowAddCardControlTheButton()
    {
        var cut = Render<Kanban>(parameters => parameters
            .Add(kanban => kanban.Columns, Board())
            .Add(kanban => kanban.AddCardText, "New card"));

        Assert.Contains("New card", cut.Find("[data-slot='kanban-add-card']").TextContent);

        var hidden = Render<Kanban>(parameters => parameters
            .Add(kanban => kanban.Columns, Board())
            .Add(kanban => kanban.ShowAddCard, false));

        Assert.Empty(hidden.FindAll("[data-slot='kanban-add-card']"));
    }

    [Fact]
    public void Gantt_TaskTemplateReplacesTheBarAndTaskLabel()
    {
        var cut = Render<Gantt>(parameters => parameters
            .Add(gantt => gantt.Tasks, new[]
            {
                new GanttTask
                {
                    Id = "research",
                    Title = "Research",
                    Start = new DateOnly(2026, 12, 1),
                    End = new DateOnly(2026, 12, 6),
                    Progress = 50,
                },
            })
            .Add(gantt => gantt.Anchor, new DateOnly(2026, 12, 14))
            .Add(gantt => gantt.Culture, CultureInfo.InvariantCulture)
            .Add(gantt => gantt.TaskTemplate,
                task => builder => builder.AddContent(0, "TASK-" + task.Id)));

        Assert.Contains("TASK-research", cut.Find("[data-slot='gantt-bar'][data-task-id='research']").TextContent);
        Assert.Contains("TASK-research", cut.Find("[data-slot='gantt-task'][data-task-id='research']").TextContent);
    }

    [Fact]
    public async Task Tree_FailedLazyLoadRaisesLoadErrorAndRetrySucceeds()
    {
        var calls = 0;
        Exception? loadError = null;
        var lazy = new TreeItem<string> { Id = "lazy", Label = "Lazy", HasChildren = true };

        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { lazy })
            .Add(tree => tree.ExpandAsync, _ =>
            {
                calls++;
                if (calls == 1)
                {
                    throw new InvalidOperationException("boom");
                }

                return Task.FromResult<IReadOnlyList<TreeItem<string>>>(new[] { Node("child", "Child") });
            })
            .Add(tree => tree.LoadError, exception => loadError = exception)
            .Add(tree => tree.ChildLoadErrorText, "Load failed"));

        await cut.InvokeAsync(() => cut.Instance.ToggleExpandAsync(lazy));

        Assert.Equal(1, calls);
        Assert.NotNull(loadError);
        Assert.Equal("boom", loadError!.Message);
        Assert.Equal("false", cut.Find("[data-tree-key='lazy']").GetAttribute("aria-expanded"));
        Assert.Contains("Load failed", cut.Find("[data-slot='tree-load-error']").TextContent);
        Assert.NotNull(cut.Find("[data-slot='tree-load-retry']"));

        cut.Find("[data-slot='tree-load-retry']").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-tree-key='child']")));
        Assert.Equal(2, calls);
        Assert.Equal("true", cut.Find("[data-tree-key='lazy']").GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("[data-slot='tree-load-error-row']"));
    }

    [Fact]
    public void Tree_ShowExpandAllExpandsAndCollapsesEveryBranch()
    {
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Branch("p", "Parent", Node("c1", "One"), Node("c2", "Two")) })
            .Add(tree => tree.ShowExpandAll, true));

        var toggle = cut.Find("[data-slot='tree-expand-all']");
        Assert.Equal("false", toggle.GetAttribute("aria-pressed"));

        toggle.Click();

        Assert.Equal("true", cut.Find("[data-tree-key='p']").GetAttribute("aria-expanded"));
        Assert.NotNull(cut.Find("[data-tree-key='c1']"));
        Assert.Equal("true", cut.Find("[data-slot='tree-expand-all']").GetAttribute("aria-pressed"));

        cut.Find("[data-slot='tree-expand-all']").Click();

        Assert.Equal("false", cut.Find("[data-tree-key='p']").GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("[data-tree-key='c1']"));
    }

    [Fact]
    public void Tree_ItemClickAndContextMenuSkipDisabledNodes()
    {
        TreeItem<string>? clicked = null;
        TreeItem<string>? contextClicked = null;
        var disabled = Node("locked", "Locked");
        disabled.Disabled = true;

        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { Node("open", "Open"), disabled })
            .Add(tree => tree.ItemClick, item => clicked = item)
            .Add(tree => tree.ItemContextMenu, item => contextClicked = item));

        cut.Find("[data-tree-key='open']").Click();
        Assert.Equal("open", clicked?.Id);

        clicked = null;
        cut.Find("[data-tree-key='locked']").Click();
        Assert.Null(clicked);

        cut.Find("[data-tree-key='open']").TriggerEvent("oncontextmenu", new MouseEventArgs());
        Assert.Equal("open", contextClicked?.Id);

        contextClicked = null;
        cut.Find("[data-tree-key='locked']").TriggerEvent("oncontextmenu", new MouseEventArgs());
        Assert.Null(contextClicked);
    }

    private static KanbanColumn[] Board() =>
    [
        new()
        {
            Id = "todo",
            Title = "To do",
            Cards = [new KanbanCard { Id = "a", Title = "Card A" }],
        },
    ];

    private static TreeItem<string> Node(string id, string label) =>
        new() { Id = id, Label = label, Value = $"{id}-value" };

    private static TreeItem<string> Branch(string id, string label, params TreeItem<string>[] children) =>
        new() { Id = id, Label = label, Value = $"{id}-value", Children = children };
}
