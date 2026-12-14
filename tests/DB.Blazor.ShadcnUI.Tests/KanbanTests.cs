using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Kanban"/> contract: the board/column/card markup, headers, WIP limits,
/// accents, add-card affordance, templates, orientation, the move callback (cross-column and
/// in-column), the disabled/sortable gates, and the JS module lifecycle.
/// </summary>
public class KanbanTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-kanban.js";

    public KanbanTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static KanbanCard Card(string id, string? assignee = null, string? description = null) => new()
    {
        Id = id,
        Title = id,
        Description = description,
        Assignee = assignee,
        Tags = ["tag"],
        Due = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero),
    };

    private static readonly KanbanColumn[] Board =
    [
        new() { Id = "todo", Title = "To do", Cards = [Card("a", "DP"), Card("b")] },
        new() { Id = "doing", Title = "Doing", Cards = [Card("c", "AM")], WipLimit = 1 },
        new() { Id = "done", Title = "Done", Cards = [] },
    ];

    private IRenderedComponent<Kanban> RenderBoard(
        Action<ComponentParameterCollectionBuilder<Kanban>>? configure = null)
    {
        return Render<Kanban>(parameters =>
        {
            parameters.Add(kanban => kanban.Columns, Board);
            parameters.Add(kanban => kanban.AriaLabel, "Board");
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void Kanban_RendersTheBoardColumnsAndCards()
    {
        var cut = RenderBoard();

        var root = cut.Find("[data-slot='kanban']");
        Assert.Equal("Board", root.GetAttribute("aria-label"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("group", root.GetAttribute("role"));

        var columns = cut.FindAll("[data-slot='kanban-column']");
        Assert.Equal(3, columns.Count);
        Assert.All(columns, column => Assert.Equal("group", column.GetAttribute("role")));

        var lists = cut.FindAll("[data-slot='kanban-column-content']");
        Assert.Equal(3, lists.Count);
        Assert.All(lists, list => Assert.Equal("list", list.GetAttribute("role")));
        Assert.Equal("todo", columns[0].GetAttribute("data-column-id"));

        var cards = cut.FindAll("[data-slot='kanban-card']");
        Assert.Equal(3, cards.Count);
        Assert.All(cards, card => Assert.Equal("listitem", card.GetAttribute("role")));
        Assert.Equal("a", cards[0].GetAttribute("data-card-id"));
        Assert.Equal("0", cards[0].GetAttribute("data-index"));
        Assert.Equal("0", cards[0].GetAttribute("tabindex"));
    }

    [Fact]
    public void Kanban_ColumnHeaderShowsTheCountAndWipLimit()
    {
        var cut = RenderBoard();

        var headers = cut.FindAll("[data-slot='kanban-column-header']");
        Assert.Equal(3, headers.Count);
        Assert.Contains("To do", headers[0].TextContent);
        Assert.Contains("2", headers[0].TextContent);
        Assert.Contains("1/1", headers[1].TextContent);

        var doing = cut.Find("[data-slot='kanban-column'][data-column-id='doing']");
        Assert.Equal("1", doing.GetAttribute("data-wip-limit"));
        Assert.Null(doing.GetAttribute("data-wip-exceeded"));

        var exceeded = Render<Kanban>(parameters => parameters
            .Add(kanban => kanban.Columns, new[]
            {
                new KanbanColumn
                {
                    Id = "over",
                    Title = "Over",
                    WipLimit = 1,
                    Cards = [Card("x"), Card("y")],
                },
            }));
        Assert.Equal("true", exceeded.Find("[data-slot='kanban-column']").GetAttribute("data-wip-exceeded"));
    }

    [Fact]
    public void Kanban_EmptyColumnRendersTheDropHint()
    {
        var cut = RenderBoard();

        var done = cut.Find("[data-slot='kanban-column'][data-column-id='done']");
        Assert.Contains("No cards.", done.TextContent);
        Assert.Single(done.QuerySelectorAll("[data-slot='kanban-empty']"));
    }

    [Fact]
    public void Kanban_CardRendersDescriptionTagsAssigneeAndDue()
    {
        var cut = RenderBoard();

        var card = cut.Find("[data-slot='kanban-card'][data-card-id='a']");
        Assert.Contains("DP", card.TextContent);
        Assert.Contains("tag", card.TextContent);
        Assert.NotNull(card.QuerySelector("[data-slot='kanban-card-due']"));
        Assert.Equal("2026-12-18T12:00:00.0000000+00:00",
            card.QuerySelector("[data-slot='kanban-card-due']")!.GetAttribute("datetime"));
    }

    [Fact]
    public void Kanban_CardTemplateReceivesTheCard()
    {
        var seen = new List<string>();
        var cut = RenderBoard(parameters => parameters
            .Add(kanban => kanban.CardTemplate, card =>
            {
                seen.Add(card.Id);
                return builder =>
                {
                    builder.OpenElement(0, "strong");
                    builder.AddAttribute(1, "data-custom", card.Id);
                    builder.AddContent(2, card.Title);
                    builder.CloseElement();
                };
            }));

        Assert.Equal(new[] { "a", "b", "c" }, seen.ToArray());
        Assert.Equal("a", cut.Find("[data-custom='a']").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-slot='kanban-card-title']"));
    }

    [Fact]
    public void Kanban_AddCardButtonInvokesTheCallback()
    {
        KanbanColumn? requested = null;
        var cut = RenderBoard(parameters => parameters
            .Add(kanban => kanban.AddCardAsync, column =>
            {
                requested = column;
                return Task.CompletedTask;
            }));

        var buttons = cut.FindAll("[data-slot='kanban-add-card']");
        Assert.Equal(3, buttons.Count);
        Assert.Contains("Add card", buttons[0].TextContent);

        buttons[1].Click();

        Assert.NotNull(requested);
        Assert.Equal("doing", requested!.Id);
    }

    [Fact]
    public void Kanban_AddCardCanBeHidden()
    {
        var cut = RenderBoard(parameters => parameters.Add(kanban => kanban.AddCard, false));

        Assert.Empty(cut.FindAll("[data-slot='kanban-add-card']"));
    }

    [Fact]
    public void Kanban_DisabledBoardBlocksInteraction()
    {
        var cut = RenderBoard(parameters => parameters.Add(kanban => kanban.Disabled, true));

        var root = cut.Find("[data-slot='kanban']");
        Assert.Equal("true", root.GetAttribute("aria-disabled"));
        Assert.Equal("true", root.GetAttribute("data-disabled"));
        Assert.All(cut.FindAll("[data-slot='kanban-card']"), card => Assert.Equal("-1", card.GetAttribute("tabindex")));
        Assert.All(cut.FindAll("[data-slot='kanban-add-card']"), button => Assert.True(button.HasAttribute("disabled")));
    }

    [Fact]
    public void Kanban_SortableFalseMarksTheBoardAndRemovesTabbing()
    {
        var cut = RenderBoard(parameters => parameters.Add(kanban => kanban.Sortable, false));

        Assert.Equal("false", cut.Find("[data-slot='kanban']").GetAttribute("data-sortable"));
        Assert.All(cut.FindAll("[data-slot='kanban-card']"), card => Assert.Equal("-1", card.GetAttribute("tabindex")));
    }

    [Fact]
    public void Kanban_OrientationChangesTheLayout()
    {
        var vertical = RenderBoard(parameters => parameters
            .Add(kanban => kanban.Orientation, KanbanOrientation.Vertical));

        Assert.Equal("vertical", vertical.Find("[data-slot='kanban']").GetAttribute("data-orientation"));
        Assert.Contains("flex-col", vertical.Find("[data-slot='kanban']").ClassName);
        Assert.Contains("w-full", vertical.Find("[data-slot='kanban-column']").ClassName);
    }

    [Fact]
    public async Task Kanban_MoveAcrossColumnsRaisesTheCallbackAndReorders()
    {
        KanbanMove? moved = null;
        var cut = RenderBoard(parameters => parameters
            .Add(kanban => kanban.CardMoved, args => moved = args));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync("a", "todo", 0, "doing", 1));

        Assert.NotNull(moved);
        Assert.Equal("a", moved!.CardId);
        Assert.Equal("todo", moved.FromColumnId);
        Assert.Equal(0, moved.FromIndex);
        Assert.Equal("doing", moved.ToColumnId);
        Assert.Equal(1, moved.ToIndex);

        var doing = cut.Find("[data-slot='kanban-column'][data-column-id='doing']");
        Assert.Equal(new[] { "c", "a" }, doing.QuerySelectorAll("[data-slot='kanban-card']")
            .Select(card => card.GetAttribute("data-card-id")));
        Assert.Single(cut.Find("[data-slot='kanban-column'][data-column-id='todo']")
            .QuerySelectorAll("[data-slot='kanban-card']"));
    }

    [Fact]
    public async Task Kanban_MoveInsideAColumnReordersAndRaisesTheCallback()
    {
        KanbanMove? moved = null;
        var cut = RenderBoard(parameters => parameters
            .Add(kanban => kanban.CardMoved, args => moved = args));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync("a", "todo", 0, "todo", 1));

        Assert.NotNull(moved);
        Assert.Equal(0, moved!.FromIndex);
        Assert.Equal(1, moved.ToIndex);
        Assert.Equal(new[] { "b", "a" },
            cut.Find("[data-slot='kanban-column'][data-column-id='todo']")
                .QuerySelectorAll("[data-slot='kanban-card']")
                .Select(card => card.GetAttribute("data-card-id")));
    }

    [Fact]
    public async Task Kanban_OnMoveAsyncIsTheJsEntryPoint()
    {
        KanbanMove? moved = null;
        var cut = RenderBoard(parameters => parameters
            .Add(kanban => kanban.CardMoved, args => moved = args));

        await cut.InvokeAsync(() => cut.Instance.OnMoveAsync("c", "doing", 0, "done", 0));

        Assert.NotNull(moved);
        Assert.Equal("c", moved!.CardId);
        Assert.Equal("done", moved.ToColumnId);
        Assert.Single(cut.Find("[data-slot='kanban-column'][data-column-id='done']")
            .QuerySelectorAll("[data-slot='kanban-card']"));
    }

    [Fact]
    public async Task Kanban_InvalidMovesAreIgnored()
    {
        var cut = RenderBoard(parameters => parameters
            .Add(kanban => kanban.CardMoved, _ => throw new InvalidOperationException("must not fire")));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync("missing", "todo", 0, "doing", 0));
        await cut.InvokeAsync(() => cut.Instance.MoveAsync("a", "missing", 0, "doing", 0));
        await cut.InvokeAsync(() => cut.Instance.MoveAsync("a", "todo", 0, "missing", 0));

        Assert.Equal(3, cut.FindAll("[data-slot='kanban-card']").Count);
    }

    [Fact]
    public async Task Kanban_DisabledOrNonSortableBoardIgnoresMoves()
    {
        var disabled = RenderBoard(parameters => parameters.Add(kanban => kanban.Disabled, true));
        await disabled.InvokeAsync(() => disabled.Instance.MoveAsync("a", "todo", 0, "doing", 0));
        Assert.Equal(new[] { "todo", "todo", "doing" },
            disabled.FindAll("[data-slot='kanban-card']").Select(card => card.GetAttribute("data-column-id")));

        var fixedBoard = RenderBoard(parameters => parameters.Add(kanban => kanban.Sortable, false));
        await fixedBoard.InvokeAsync(() => fixedBoard.Instance.MoveAsync("a", "todo", 0, "doing", 0));
        Assert.Equal(3, fixedBoard.FindAll("[data-slot='kanban-card']").Count);
    }

    [Fact]
    public void Kanban_AccentIsRenderedOnTheColumn()
    {
        var cut = Render<Kanban>(parameters => parameters
            .Add(kanban => kanban.Columns, new[]
            {
                new KanbanColumn { Id = "one", Title = "One", Accent = "var(--primary)" },
            }));

        var column = cut.Find("[data-slot='kanban-column']");
        Assert.Equal("var(--primary)", column.GetAttribute("data-accent"));
        Assert.Contains("border-top: 3px solid var(--primary)", column.GetAttribute("style"));
    }

    [Fact]
    public void Kanban_ExternalColumnsWinOnTheNextRender()
    {
        var cut = RenderBoard();

        cut.Render(parameters => parameters
            .Add(kanban => kanban.Columns, new[]
            {
                new KanbanColumn { Id = "other", Title = "Other", Cards = [Card("z")] },
            }));

        Assert.Single(cut.FindAll("[data-slot='kanban-column']"));
        Assert.Equal("other", cut.Find("[data-slot='kanban-column']").GetAttribute("data-column-id"));
        Assert.Equal(new[] { "z" }, cut.Instance.CurrentColumns.SelectMany(column => column.Cards).Select(card => card.Id));
    }

    [Fact]
    public void Kanban_ImportsTheModuleAndSnapshotsTheOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindKanban");

        var cut = RenderBoard(parameters => parameters
            .Add(kanban => kanban.Disabled, true)
            .Add(kanban => kanban.Sortable, false)
            .Add(kanban => kanban.Orientation, KanbanOrientation.Vertical));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindKanban"]));
        Assert.Contains(JSInterop.Invocations["import"], invocation =>
            invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var bind = Assert.Single(module.Invocations["bindKanban"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<Kanban>>(bind.Arguments[1]);
        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.True((bool)type.GetProperty("disabled")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("sortable")!.GetValue(options)!);
        Assert.Equal("vertical", type.GetProperty("orientation")!.GetValue(options));
        Assert.Equal(3, ((Array)type.GetProperty("columns")!.GetValue(options)!).Length);
    }

    [Fact]
    public async Task Kanban_UnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindKanban");
        module.SetupVoid("unbindKanban");

        var cut = RenderBoard();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindKanban"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindKanban"]);
    }
}
