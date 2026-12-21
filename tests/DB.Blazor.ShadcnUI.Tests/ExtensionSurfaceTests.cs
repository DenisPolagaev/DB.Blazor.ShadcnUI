using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Calendar = DB.Blazor.ShadcnUI.Components.Calendar;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Covers the extension surface added on top of the existing component families: slot/asChild
/// contracts, data-driven lists, collision/portal/direction options, natural-language DatePicker
/// and presets, async validators, typed EditForm DataTable rows, composite cells, tree drag/drop,
/// Resizable/Chart state, Trace/Timeline data link, MessageScroller state, Questionnaire conditions
/// and Calendar/Sidebar imperative APIs.
/// </summary>
public class ExtensionSurfaceTests : BunitContext
{
    public ExtensionSurfaceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void Button_SlotTemplateReplacesTheRootElement()
    {
        var cut = Render<Button>(parameters => parameters
            .Add(button => button.SlotTemplate, context => builder =>
            {
                builder.OpenElement(0, "a");
                builder.AddAttribute(1, "class", context.Class);
                builder.AddAttribute(2, "data-testid", "custom-slot");
                builder.AddAttribute(3, "data-slot", context.DataSlot);
                builder.AddContent(4, "Go");
                builder.CloseElement();
            }));

        var anchor = cut.Find("a[data-testid='custom-slot']");
        Assert.Equal("button", anchor.GetAttribute("data-slot"));
        Assert.Contains("cn-button", anchor.GetAttribute("class"));
        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public void Button_NavLinkRendersAnAnchorWithActiveClass()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/docs/buttons");

        var cut = Render<Button>(parameters => parameters
            .Add(button => button.Href, "/docs")
            .Add(button => button.NavLink, true)
            .Add(button => button.ActiveClass, "is-active")
            .Add(button => button.ChildContent, "Docs"));

        var anchor = cut.Find("a");
        Assert.Equal("/docs", anchor.GetAttribute("href"));
        Assert.Contains("is-active", anchor.GetAttribute("class"));
    }

    [Fact]
    public void Popover_SendsCollisionOptionsPortalAndDirectionToJs()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("openDismissable");
        module.SetupVoid("closeDismissable");
        module.SetupVoid("portalToBody");
        module.SetupVoid("restorePortal");

        var cut = Render<Popover>(parameters => parameters
            .Add(popover => popover.DefaultOpen, true)
            .Add(popover => popover.Portal, true)
            .Add(popover => popover.Dir, "rtl")
            .AddChildContent(builder =>
            {
                builder.OpenComponent<PopoverTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
                builder.CloseComponent();
                builder.OpenComponent<PopoverContent>(2);
                builder.AddAttribute(3, "AvoidCollisions", false);
                builder.AddAttribute(4, "CollisionPadding", 24d);
                builder.AddAttribute(5, "Sticky", true);
                builder.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["openDismissable"]));
        var options = module.Invocations["openDismissable"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.False((bool)type.GetProperty("avoidCollisions")!.GetValue(options)!);
        Assert.Equal(24d, (double)type.GetProperty("collisionPadding")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("sticky")!.GetValue(options)!);
        Assert.Equal("rtl", cut.Find("[data-slot='popover-content']").GetAttribute("dir"));
        Assert.NotNull(cut.Find("[data-slot='popover-portal-host']"));
    }

    [Fact]
    public void Breadcrumb_DataDrivenItemsRenderLinksSeparatorsAndCurrentPage()
    {
        var cut = Render<Breadcrumb>(parameters => parameters
            .Add(breadcrumb => breadcrumb.Items, new[]
            {
                new BreadcrumbEntry("Home", "/"),
                new BreadcrumbEntry("Docs", "/docs"),
                new BreadcrumbEntry("Breadcrumb", IsCurrent: true),
            }));

        Assert.Equal(3, cut.FindAll("[data-slot='breadcrumb-item']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='breadcrumb-separator']").Count);
        Assert.Equal("page", cut.Find("[data-slot='breadcrumb-page']").GetAttribute("aria-current"));
        Assert.Equal("/docs", cut.FindAll("[data-slot='breadcrumb-link']")[1].GetAttribute("href"));
    }

    [Fact]
    public void Pagination_DataDrivenItemsRaisePageChanged()
    {
        var page = 0;
        var cut = Render<Pagination>(parameters => parameters
            .Add(pagination => pagination.PageChanged, EventCallback.Factory.Create<int>(this, value => page = value))
            .Add(pagination => pagination.Items, new[]
            {
                new PaginationEntry("1", IsActive: true, Page: 1),
                new PaginationEntry("2", Page: 2),
                new PaginationEntry("3", Disabled: true, Page: 3),
            }));

        var links = cut.FindAll("[data-slot='pagination-link']");
        Assert.Equal(3, links.Count);
        Assert.Equal("page", links[0].GetAttribute("aria-current"));
        links[1].Click();
        Assert.Equal(2, page);
        links[2].Click();
        Assert.Equal(2, page);
    }

    [Fact]
    public void Stepper_DataDrivenItemsRenderAndNavigate()
    {
        var changed = -1;
        var cut = Render<Stepper>(parameters => parameters
            .Add(stepper => stepper.StepChanged, EventCallback.Factory.Create<int>(this, value => changed = value))
            .Add(stepper => stepper.ItemTemplate, (RenderFragment<StepperStepDefinition>)(step =>
                builder => builder.AddContent(0, $"hint:{step.Title}")))
            .Add(stepper => stepper.Items, new[]
            {
                new StepperStepDefinition { Title = "Account", Description = "Create login" },
                new StepperStepDefinition { Title = "Billing", Description = "Add card" },
            }));

        Assert.Equal(2, cut.FindAll("[data-slot='stepper-item']").Count);
        Assert.Contains("hint:Account", cut.Markup);
        cut.FindAll("[data-slot='stepper-trigger']")[1].Click();
        Assert.Equal(1, changed);
    }

    [Fact]
    public void Command_DataDrivenItemsGroupAndSelect()
    {
        var selected = new List<string>();
        var cut = Render<Command>(parameters => parameters
            .Add(command => command.OnSelect, EventCallback.Factory.Create<CommandEntry>(this, entry => selected.Add(entry.Value ?? "")))
            .Add(command => command.Items, new[]
            {
                new CommandEntry { Value = "new", Label = "New file", Group = "File" },
                new CommandEntry { Value = "save", Label = "Save file", Group = "File", Shortcut = "Ctrl+S" },
                new CommandEntry { Value = "settings", Label = "Settings", Group = "App", OnSelect = _ => { selected.Add("own"); return Task.CompletedTask; } },
            }));

        Assert.Equal(2, cut.FindAll("[data-slot='command-group']").Count);
        Assert.Equal(3, cut.FindAll("[data-slot='command-item']").Count);
        cut.FindAll("[data-slot='command-item']")[2].Click();
        Assert.Equal(new[] { "settings", "own" }, selected);
    }

    [Fact]
    public void SidebarMenu_DataDrivenItemsRenderNestedChildren()
    {
        var cut = Render<SidebarMenu>(parameters => parameters
            .Add(menu => menu.Items, new[]
            {
                new SidebarMenuEntry
                {
                    Label = "Dashboard",
                    Href = "/",
                    IsActive = true,
                    Badge = "3",
                    Children = [new SidebarMenuEntry { Label = "Overview", Href = "/overview" }],
                },
            }));

        Assert.Single(cut.FindAll("[data-slot='sidebar-menu-item']"));
        Assert.Single(cut.FindAll("[data-slot='sidebar-menu-badge']"));
        Assert.Contains("Overview", cut.Find("[data-slot='sidebar-menu-sub-button']").TextContent);
        Assert.Equal("true", cut.Find("[data-slot='sidebar-menu-button']").GetAttribute("data-active"));
    }

    [Fact]
    public void DateNaturalLanguage_ParsesRelativePhrases()
    {
        var today = new DateTime(2026, 12, 21);
        Assert.True(DateNaturalLanguage.TryParse("today", today, CultureInfo.InvariantCulture, out var value));
        Assert.Equal(today, value);
        Assert.True(DateNaturalLanguage.TryParse("in 3 days", today, CultureInfo.InvariantCulture, out value));
        Assert.Equal(today.AddDays(3), value);
        Assert.True(DateNaturalLanguage.TryParse("через 2 недели", today, CultureInfo.InvariantCulture, out value));
        Assert.Equal(today.AddDays(14), value);
        Assert.True(DateNaturalLanguage.TryParse("next monday", today, CultureInfo.InvariantCulture, out value));
        Assert.Equal(DayOfWeek.Monday, value.DayOfWeek);
        Assert.True(value > today);
    }

    [Fact]
    public void DatePicker_NaturalLanguageInputCommitsRelativeDate()
    {
        DateTime? captured = null;
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Inline, true)
            .Add(picker => picker.NaturalLanguageInput, true)
            .Add(picker => picker.ValueChanged, EventCallback.Factory.Create<DateTime?>(this, value => captured = value)));

        var input = cut.Find("[data-slot='date-picker-input']");
        input.Input("tomorrow");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(DateTime.Today.AddDays(1), captured);
    }

    [Fact]
    public void DatePicker_PresetSelectsTheResolvedDate()
    {
        DateTime? captured = null;
        var cut = Render<DatePicker>(parameters => parameters
            .Add(picker => picker.Inline, true)
            .Add(picker => picker.Presets, new[] { DatePickerPreset.Today(), DatePickerPreset.ClearValue() })
            .Add(picker => picker.ValueChanged, EventCallback.Factory.Create<DateTime?>(this, value => captured = value)));

        cut.FindAll("[data-slot='date-picker-preset']")[0].Click();
        Assert.Equal(DateTime.Today, captured);
        cut.FindAll("[data-slot='date-picker-preset']")[1].Click();
        Assert.Null(captured);
    }

    private sealed class ValidationModel
    {
        public string? Email { get; set; }
    }

    [Fact]
    public async Task Validation_AsyncValidatorCancelsPreviousRunAndWritesMessage()
    {
        var model = new ValidationModel { Email = "first" };
        var context = new EditContext(model);
        var field = FieldIdentifier.Create(() => model.Email);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstCancelled = false;
        var second = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;

        Expression<Func<object?>> forField = () => model.Email;
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<ShadcnCustomValidator>(0);
                builder.AddAttribute(1, "For", forField);
                builder.AddAttribute(2, "ValidateAsync",
                    (Func<object?, CancellationToken, Task<string?>>)((_, token) =>
                    {
                        var call = Interlocked.Increment(ref calls);
                        if (call == 1)
                        {
                            token.Register(() => firstCancelled = true);
                            firstStarted.TrySetResult(true);
                            return new TaskCompletionSource<string?>().Task;
                        }

                        secondStarted.TrySetResult(true);
                        return second.Task;
                    }));
                builder.CloseComponent();
            })));

        context.NotifyFieldChanged(field);
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        model.Email = "second";
        context.NotifyFieldChanged(field);
        await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        Assert.True(firstCancelled);

        await cut.InvokeAsync(() => second.SetResult("Email is already taken"));
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!context.GetValidationMessages(field).Contains("Email is already taken") && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, Xunit.TestContext.Current.CancellationToken);
        }

        Assert.Contains("Email is already taken", context.GetValidationMessages(field));
        Assert.Empty(cut.FindAll("[data-slot='field-error']"));
    }

    private sealed class EditableRow
    {
        public string Id { get; set; } = "";
        [Required]
        public string Name { get; set; } = "";
        public int Amount { get; set; }
    }

    private static IReadOnlyList<DataTableColumn<EditableRow>> EditableColumns() => new[]
    {
        new DataTableColumn<EditableRow>
        {
            Id = "Name",
            Header = "Name",
            Cell = row => builder => builder.AddContent(0, row.Name),
            ExportValue = row => row.Name,
        },
        new DataTableColumn<EditableRow>
        {
            Id = "Amount",
            Header = "Amount",
            Type = DataTableColumnType.Number,
            Cell = row => builder => builder.AddContent(0, row.Amount.ToString(CultureInfo.InvariantCulture)),
            ExportValue = row => row.Amount,
        },
    };

    [Fact]
    public void DataTable_TypedEditFormValidatesAndSavesMutableRow()
    {
        var rows = new[]
        {
            new EditableRow { Id = "1", Name = "First", Amount = 10 },
            new EditableRow { Id = "2", Name = "Second", Amount = 20 },
        };
        EditableRow? updated = null;
        var cut = Render<DataTable<EditableRow>>(parameters => parameters
            .Add(table => table.Items, rows)
            .Add(table => table.Columns, EditableColumns())
            .Add(table => table.RowId, row => row.Id)
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.UseEditForm, true)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.RowUpdate, EventCallback.Factory.Create<EditableRow>(this, row => updated = row)));

        cut.FindAll("[data-slot='data-table-row-edit']")[0].Click();
        Assert.NotNull(cut.Find("[data-slot='data-table-row-edit-edit-form']"));

        cut.Find("input[data-row-edit-column='Name']").Input("");
        cut.Find("[data-row-edit-action='save']").Click();
        Assert.Null(updated);
        Assert.Contains("Name", cut.Find(".validation-message").TextContent);

        cut.Find("input[data-row-edit-column='Name']").Input("Renamed");
        cut.Find("input[data-row-edit-column='Amount']").Input("42");
        cut.Find("[data-row-edit-action='save']").Click();

        Assert.NotNull(updated);
        Assert.Equal("Renamed", updated!.Name);
        Assert.Equal(42, updated.Amount);
        Assert.Null(cut.Instance.CurrentRowEdit);
    }

    [Fact]
    public void DataTable_CompositeCellsEmitColspanAndRowspanAndSkipCoveredCells()
    {
        var items = new[]
        {
            new EditableRow { Id = "1", Name = "A", Amount = 1 },
            new EditableRow { Id = "2", Name = "B", Amount = 2 },
            new EditableRow { Id = "3", Name = "C", Amount = 3 },
        };
        var columns = new[]
        {
            new DataTableColumn<EditableRow>
            {
                Id = "Name",
                Header = "Name",
                RowSpan = row => row.Id == "1" ? 2 : 1,
                Cell = row => builder => builder.AddContent(0, row.Name),
                ExportValue = row => row.Name,
            },
            new DataTableColumn<EditableRow>
            {
                Id = "Amount",
                Header = "Amount",
                ColSpan = row => row.Id == "1" ? 1 : 1,
                Cell = row => builder => builder.AddContent(0, row.Amount.ToString(CultureInfo.InvariantCulture)),
                ExportValue = row => row.Amount,
            },
            new DataTableColumn<EditableRow>
            {
                Id = "Extra",
                Header = "Extra",
                Cell = row => builder => builder.AddContent(0, row.Id),
                ExportValue = row => row.Id,
            },
        };
        var cut = Render<DataTable<EditableRow>>(parameters => parameters
            .Add(table => table.Items, items)
            .Add(table => table.Columns, columns)
            .Add(table => table.RowId, row => row.Id)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowPagination, false));

        var bodyRows = cut.FindAll("tbody tr");
        Assert.Equal("2", bodyRows[0].QuerySelector("td[data-column-id='Name']")!.GetAttribute("rowspan"));
        Assert.Null(bodyRows[1].QuerySelector("td[data-column-id='Name']"));
        Assert.Equal("2", bodyRows[1].QuerySelector("td[data-column-id='Amount']")!.TextContent.Trim());
        Assert.Equal("C", bodyRows[2].QuerySelector("td[data-column-id='Name']")!.TextContent.Trim());
    }

    [Fact]
    public async Task Tree_DragAndDropRaisesItemDropAndRejectsDescendantTargets()
    {
        var child = new TreeItem<string> { Id = "child", Label = "Child", Value = "child" };
        var root = new TreeItem<string> { Id = "root", Label = "Root", Value = "root", IsExpanded = true, Children = [child] };
        var other = new TreeItem<string> { Id = "other", Label = "Other", Value = "other" };
        TreeDropEventArgs<string>? dropped = null;
        var cut = Render<Tree<string>>(parameters => parameters
            .Add(tree => tree.Items, new[] { root, other })
            .Add(tree => tree.AllowDragDrop, true)
            .Add(tree => tree.ItemDrop, EventCallback.Factory.Create<TreeDropEventArgs<string>>(this, args => dropped = args)));

        await cut.InvokeAsync(() => cut.Instance.DropAsync(child, other, TreeDropPosition.After));
        Assert.NotNull(dropped);
        Assert.Same(child, dropped!.DraggedItem);
        Assert.Same(other, dropped.TargetItem);
        Assert.Equal(TreeDropPosition.After, dropped.Position);

        dropped = null;
        await cut.InvokeAsync(() => cut.Instance.DropAsync(root, child, TreeDropPosition.Inside));
        Assert.Null(dropped);
    }

    [Fact]
    public async Task Resizable_LoadsAndSavesLayoutAndAppliesControlledLayout()
    {
        var saved = new List<IReadOnlyDictionary<string, double>>();
        var loaded = false;
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .Add(group => group.LoadLayout, () =>
            {
                loaded = true;
                return Task.FromResult<IReadOnlyDictionary<string, double>?>(new Dictionary<string, double>
                {
                    ["a"] = 70,
                    ["b"] = 30,
                });
            })
            .Add(group => group.SaveLayout, layout =>
            {
                saved.Add(layout);
                return Task.CompletedTask;
            })
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ResizablePanel>(0);
                builder.AddAttribute(1, "Id", "a");
                builder.CloseComponent();
                builder.OpenComponent<ResizableHandle>(2);
                builder.CloseComponent();
                builder.OpenComponent<ResizablePanel>(3);
                builder.AddAttribute(4, "Id", "b");
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.True(loaded));
        cut.WaitForAssertion(() => Assert.Equal(70d, cut.Instance.Sizes[0]));
        await cut.InvokeAsync(() => cut.Instance.SetLayoutAsync(new Dictionary<string, double> { ["a"] = 40, ["b"] = 60 }));
        Assert.Equal(40d, cut.Instance.Sizes[0]);
        Assert.Contains(saved, layout => Math.Abs(layout["a"] - 40d) < 0.01);
    }

    [Fact]
    public async Task Chart_LogScaleZoomAndLoadData()
    {
        var loaded = new ChartLoadResult(
            new[] { new ChartDatum("A", ("value", 100d)) },
            new[] { new ChartSeries { DataKey = "value" } });
        ChartLoadResult? result = null;
        var cut = Render<Chart>(parameters => parameters
            .Add(chart => chart.Data, Array.Empty<ChartDatum>())
            .Add(chart => chart.Series, Array.Empty<ChartSeries>())
            .Add(chart => chart.YAxisScale, ChartScale.Log)
            .Add(chart => chart.EnableZoom, true)
            .Add(chart => chart.Dir, "rtl")
            .Add(chart => chart.LoadData, _ => Task.FromResult<ChartLoadResult?>(loaded))
            .Add(chart => chart.DataLoaded, EventCallback.Factory.Create<ChartLoadResult>(this, value => result = value)));

        cut.WaitForAssertion(() => Assert.NotNull(result));
        Assert.Single(cut.Instance.Data);
        Assert.Equal("log", cut.Find("[data-slot='chart-root']").GetAttribute("data-scale"));
        Assert.Equal("rtl", cut.Find("[data-slot='chart-root']").GetAttribute("dir"));
        var before = cut.Find("[data-slot='chart-svg']").GetAttribute("viewBox");
        await cut.InvokeAsync(() => cut.Instance.ZoomInAsync());
        Assert.True(cut.Instance.Zoom > 1);
        Assert.NotEqual(before, cut.Find("[data-slot='chart-svg']").GetAttribute("viewBox"));
        await cut.InvokeAsync(() => cut.Instance.ResetZoomAsync());
        Assert.Equal(1d, cut.Instance.Zoom);
    }

    [Fact]
    public void Chart_ExtraSeriesTypesRenderTheirMarks()
    {
        var data = new[]
        {
            new ChartDatum("A",
                ("value", 10d), ("size", 2d), ("open", 8d), ("high", 12d), ("low", 7d), ("close", 11d),
                ("q1", 8d), ("median", 9d), ("q3", 11d)),
            new ChartDatum("B",
                ("value", 20d), ("size", 6d), ("open", 12d), ("high", 22d), ("low", 10d), ("close", 18d),
                ("q1", 14d), ("median", 17d), ("q3", 20d)),
        };
        var series = new[]
        {
            new ChartSeries { DataKey = "value", Type = ChartSeriesType.Scatter },
            new ChartSeries { DataKey = "value", Type = ChartSeriesType.Bubble, SizeKey = "size" },
            new ChartSeries { DataKey = "value", Type = ChartSeriesType.Waterfall },
            new ChartSeries { DataKey = "close", Type = ChartSeriesType.Candlestick },
            new ChartSeries { DataKey = "value", Type = ChartSeriesType.Funnel },
            new ChartSeries { DataKey = "value", Type = ChartSeriesType.Heatmap },
            new ChartSeries { DataKey = "value", Type = ChartSeriesType.Treemap },
            new ChartSeries { DataKey = "value", Type = ChartSeriesType.Sankey },
            new ChartSeries { DataKey = "close", Type = ChartSeriesType.BoxPlot },
        };
        var cut = Render<Chart>(parameters => parameters
            .Add(chart => chart.Data, data)
            .Add(chart => chart.Series, series)
            .Add(chart => chart.SankeyLinks, new[] { new ChartSankeyLink("A", "B", 5) }));

        Assert.Equal(4, cut.FindAll("[data-slot='chart-scatter-dot']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='chart-waterfall-bar']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='chart-funnel-bar']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='chart-candlestick']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='chart-box-plot']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='chart-heatmap-cell']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='chart-treemap-tile']").Count);
        Assert.Single(cut.FindAll("[data-slot='chart-sankey-link']"));
        Assert.Equal(2, cut.FindAll("[data-slot='chart-sankey-node']").Count);
    }

    [Fact]
    public void Trace_DataDrivenItemsMapTimelineStates()
    {
        var clicked = "";
        var cut = Render<Trace>(parameters => parameters
            .Add(trace => trace.Items, new[]
            {
                new TimelineItem("a", "Running", State: TimelineItemState.Active),
                new TimelineItem("b", "Failed", Description: "boom", State: TimelineItemState.Error),
            })
            .Add(trace => trace.ItemClicked, EventCallback.Factory.Create<TimelineItem>(this, item => clicked = item.Id)));

        var lines = cut.FindAll("[data-slot='trace-line']");
        Assert.Equal(2, lines.Count);
        Assert.Equal("running", lines[0].GetAttribute("data-status"));
        Assert.Equal("error", lines[1].GetAttribute("data-status"));
        cut.FindAll("[data-slot='trace-collapsible-trigger']")[0].Click();
        cut.WaitForAssertion(() => Assert.Contains("boom", cut.Markup));
        lines[0].Click();
        Assert.Equal("a", clicked);
    }

    [Fact]
    public async Task Calendar_ImperativeNavigationSelectionAndFocus()
    {
        DateOnly? month = null;
        DateOnly? selected = null;
        DateOnly? focused = null;
        var cut = Render<Calendar>(parameters => parameters
            .Add(calendar => calendar.Month, new DateOnly(2026, 1, 1))
            .Add(calendar => calendar.MonthChanged, EventCallback.Factory.Create<DateOnly?>(this, value => month = value))
            .Add(calendar => calendar.SelectedChanged, EventCallback.Factory.Create<DateOnly?>(this, value => selected = value))
            .Add(calendar => calendar.DayFocused, EventCallback.Factory.Create<DateOnly>(this, value => focused = value)));

        await cut.InvokeAsync(() => cut.Instance.GoToMonthAsync(new DateOnly(2026, 3, 10)));
        Assert.Equal(new DateOnly(2026, 3, 1), month);
        await cut.InvokeAsync(() => cut.Instance.SelectDateAsync(new DateOnly(2026, 3, 12)));
        Assert.Equal(new DateOnly(2026, 3, 12), selected);
        await cut.InvokeAsync(() => cut.Instance.FocusDateAsync(new DateOnly(2026, 3, 13)));
        Assert.Equal(new DateOnly(2026, 3, 13), focused);
        await cut.InvokeAsync(() => cut.Instance.ClearSelectionAsync());
        Assert.Null(selected);
    }

    [Fact]
    public async Task SidebarProvider_RaisesOpenMobileChangedAndExposesContext()
    {
        var changes = new List<bool>();
        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(provider => provider.OpenMobileChanged, EventCallback.Factory.Create<bool>(this, value => changes.Add(value))));

        Assert.False(cut.Instance.Context.OpenMobile);
        await cut.InvokeAsync(() => cut.Instance.Context.SetOpenMobileAsync(true));
        Assert.Equal(new[] { true }, changes);
        Assert.True(cut.Instance.Context.OpenMobile);
    }

    [Fact]
    public void PromptInput_RendersAttachmentsThroughAttachmentGroup()
    {
        var cut = Render<PromptInput>(parameters => parameters
            .Add(input => input.Attachments, new[]
            {
                new PromptAttachment { Id = "1", Name = "report.pdf", Size = 1024 },
            }));

        Assert.NotNull(cut.Find("[data-slot='prompt-input-attachments'] [data-slot='attachment-group']"));
        Assert.Single(cut.FindAll("[data-slot='attachment']"));
    }

    [Fact]
    public void Questionnaire_ConditionalItemAndAsyncValidatorBlockSubmit()
    {
        var submitted = false;
        var cut = Render<Questionnaire>(parameters => parameters
            .Add(questionnaire => questionnaire.Unstyled, true)
            .Add(questionnaire => questionnaire.Submitted, EventCallback.Factory.Create<QuestionnaireAnswers>(this, _ => submitted = true))
            .Add(questionnaire => questionnaire.ChildContent, builder =>
            {
                builder.OpenComponent<QuestionnaireItem>(0);
                builder.AddAttribute(1, "Name", "first");
                builder.AddAttribute(2, "Required", true);
                builder.AddAttribute(3, "ValidateAsync",
                    (Func<QuestionnaireAnswers, CancellationToken, Task<string?>>)((_, _) => Task.FromResult<string?>("Async rejection")));
                builder.AddAttribute(4, "ChildContent", (RenderFragment)(item =>
                {
                    item.OpenComponent<QuestionnaireInput>(0);
                    item.CloseComponent();
                    item.OpenComponent<QuestionnaireError>(1);
                    item.CloseComponent();
                }));
                builder.CloseComponent();

                builder.OpenComponent<QuestionnaireItem>(10);
                builder.AddAttribute(11, "Name", "second");
                builder.AddAttribute(12, "VisibleWhen", (Func<QuestionnaireAnswers, bool>)(_ => false));
                builder.AddAttribute(13, "ChildContent", (RenderFragment)(item =>
                {
                    item.OpenComponent<QuestionnaireInput>(0);
                    item.CloseComponent();
                }));
                builder.CloseComponent();

                builder.OpenComponent<QuestionnaireActions>(20);
                builder.AddAttribute(21, "ChildContent", (RenderFragment)(actions =>
                {
                    actions.OpenComponent<QuestionnaireSubmit>(0);
                    actions.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        Assert.Equal("true", cut.Find("[data-slot='questionnaire']").GetAttribute("data-unstyled"));
        Assert.Null(cut.Find("[data-slot='questionnaire']").GetAttribute("class"));
        var items = cut.FindAll("[data-slot='questionnaire-item']");
        Assert.Equal(2, items.Count);
        Assert.NotNull(items[1].GetAttribute("hidden"));

        cut.Find("[data-slot='questionnaire-input']").Input("answer");
        cut.Find("[data-slot='questionnaire-submit']").Click();

        Assert.False(submitted);
        Assert.Contains("Async rejection", cut.Markup);
    }
}
