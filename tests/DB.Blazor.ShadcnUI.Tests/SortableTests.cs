using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Sortable"/> contract: the list/listitem markup, handles, the axis and
/// handle-only markers, the reorder callback (pointer drop and keyboard drop both arrive through
/// <see cref="Sortable.OnReorderAsync"/>) and the JS module bind/unbind lifecycle.
/// </summary>
public class SortableTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-sortable.js";

    public SortableTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static readonly SortableItem[] Three =
    [
        new() { Id = "a", Label = "Alpha", Value = 1 },
        new() { Id = "b", Label = "Beta", Value = 2 },
        new() { Id = "c", Label = "Gamma", Value = 3 },
    ];

    [Fact]
    public void Sortable_RendersTheListAndItemSemantics()
    {
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.AriaLabel, "Tasks"));

        var root = cut.Find("[data-slot='sortable']");
        Assert.Null(root.GetAttribute("role"));
        Assert.Equal("vertical", root.GetAttribute("data-axis"));

        var list = cut.Find("[data-slot='sortable-list']");
        Assert.Equal("list", list.GetAttribute("role"));
        Assert.Equal("Tasks", list.GetAttribute("aria-label"));
        Assert.False(string.IsNullOrWhiteSpace(list.GetAttribute("aria-describedby")));

        var items = cut.FindAll("[data-slot='sortable-item']");
        Assert.Equal(3, items.Count);
        Assert.All(items, item => Assert.Equal("listitem", item.GetAttribute("role")));
        Assert.Equal("a", items[0].GetAttribute("data-id"));
        Assert.Equal("0", items[0].GetAttribute("data-index"));
        Assert.Equal("Alpha", items[0].QuerySelector("[data-slot='sortable-item-label']")!.TextContent.Trim());
        Assert.Equal("0", items[0].GetAttribute("tabindex"));
        Assert.Equal("sortable item", items[0].GetAttribute("aria-roledescription"));
        Assert.Empty(cut.FindAll("[data-slot='sortable-handle']"));
    }

    [Fact]
    public void Sortable_RendersHandlesWithLabelsAndAriaControls()
    {
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.ShowHandle, true));

        var handles = cut.FindAll("[data-slot='sortable-handle']");
        Assert.Equal(3, handles.Count);
        Assert.Equal("Move Alpha", handles[0].GetAttribute("aria-label"));
        Assert.Equal(cut.FindAll("[data-slot='sortable-item']")[0].GetAttribute("id"), handles[0].GetAttribute("aria-controls"));
        Assert.Equal("button", handles[0].TagName.ToLowerInvariant());
        Assert.False(handles[0].HasAttribute("disabled"));
    }

    [Fact]
    public void Sortable_DisabledListAndItemAreMarkedAndNotFocusable()
    {
        var disabled = new SortableItem { Id = "d", Label = "Done", Disabled = true };
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, new[] { Three[0], disabled })
            .Add(sortable => sortable.Disabled, true)
            .Add(sortable => sortable.ShowHandle, true));

        var root = cut.Find("[data-slot='sortable']");
        Assert.Equal("true", root.GetAttribute("data-disabled"));
        Assert.Equal("true", cut.Find("[data-slot='sortable-list']").GetAttribute("aria-disabled"));

        var items = cut.FindAll("[data-slot='sortable-item']");
        Assert.All(items, item => Assert.Equal("-1", item.GetAttribute("tabindex")));
        Assert.Equal("true", items[1].GetAttribute("aria-disabled"));
        Assert.All(cut.FindAll("[data-slot='sortable-handle']"), handle => Assert.True(handle.HasAttribute("disabled")));
    }

    [Fact]
    public async Task Sortable_MoveAsyncReordersAndRaisesTheCallback()
    {
        SortableReorderEventArgs? reported = null;
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.Reorder, args => reported = args));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync(0, 2));

        Assert.NotNull(reported);
        Assert.Equal(0, reported!.OldIndex);
        Assert.Equal(2, reported.NewIndex);
        Assert.Equal("a", reported.Id);
        Assert.Equal(1, reported.Item.Value);

        var ids = cut.FindAll("[data-slot='sortable-item']")
            .Select(item => item.GetAttribute("data-id"))
            .ToArray();
        Assert.Equal(new[] { "b", "c", "a" }, ids);
        Assert.Equal(new[] { "0", "1", "2" }, cut.FindAll("[data-slot='sortable-item']").Select(item => item.GetAttribute("data-index")));
    }

    [Fact]
    public async Task Sortable_OnReorderAsyncIsTheJsEntryPoint()
    {
        SortableReorderEventArgs? reported = null;
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.Reorder, args => reported = args));

        await cut.InvokeAsync(() => cut.Instance.OnReorderAsync(2, 0));

        Assert.NotNull(reported);
        Assert.Equal("c", reported!.Id);
        Assert.Equal(new[] { "c", "a", "b" }, cut.FindAll("[data-slot='sortable-item']").Select(item => item.GetAttribute("data-id")));
    }

    [Fact]
    public async Task Sortable_MoveIgnoresInvalidIndicesAndDisabledLists()
    {
        var cut = Render<Sortable>(parameters => parameters.Add(sortable => sortable.Items, Three));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync(0, 0));
        await cut.InvokeAsync(() => cut.Instance.MoveAsync(-1, 2));
        await cut.InvokeAsync(() => cut.Instance.MoveAsync(0, 3));

        Assert.Equal(new[] { "a", "b", "c" }, cut.FindAll("[data-slot='sortable-item']").Select(item => item.GetAttribute("data-id")));

        var disabled = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.Disabled, true));
        await disabled.InvokeAsync(() => disabled.Instance.MoveAsync(0, 2));
        Assert.Equal(new[] { "a", "b", "c" }, disabled.FindAll("[data-slot='sortable-item']").Select(item => item.GetAttribute("data-id")));
    }

    [Fact]
    public void Sortable_HorizontalAndGridAxesChangeTheMarkerAndClasses()
    {
        var horizontal = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.Axis, SortableAxis.Horizontal));
        Assert.Equal("horizontal", horizontal.Find("[data-slot='sortable']").GetAttribute("data-axis"));
        Assert.Contains("flex-row", horizontal.Find("[data-slot='sortable-list']").ClassName);

        var grid = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.Axis, SortableAxis.Grid));
        Assert.Equal("grid", grid.Find("[data-slot='sortable']").GetAttribute("data-axis"));
        Assert.Contains("grid-cols-2", grid.Find("[data-slot='sortable-list']").ClassName);
    }

    [Fact]
    public void Sortable_HandleOnlyIsMarkedForTheModule()
    {
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.HandleOnly, true)
            .Add(sortable => sortable.ShowHandle, true));

        Assert.Equal("true", cut.Find("[data-slot='sortable']").GetAttribute("data-handle-only"));
    }

    [Fact]
    public void Sortable_CustomTemplateReceivesTheItemAndIndex()
    {
        var seen = new List<(string Id, int Index)>();
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.ItemTemplate, context =>
            {
                seen.Add((context.Item.Id, context.Index));
                return builder =>
                {
                    builder.OpenElement(0, "strong");
                    builder.AddAttribute(1, "data-custom", context.Item.Id);
                    builder.AddContent(2, context.Item.Label);
                    builder.CloseElement();
                };
            }));

        Assert.Equal(new[] { ("a", 0), ("b", 1), ("c", 2) }, seen.ToArray());
        Assert.Equal("Alpha", cut.Find("[data-custom='a']").TextContent.Trim());
    }

    [Fact]
    public void Sortable_EmptyListRendersTheEmptySlot()
    {
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Array.Empty<SortableItem>()));

        Assert.Empty(cut.FindAll("[data-slot='sortable-item']"));
        Assert.Equal("No results.", cut.Find("[data-slot='sortable-empty']").TextContent.Trim());
    }

    [Fact]
    public void Sortable_ImportsTheModuleAndSnapshotsTheOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSortable");

        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .Add(sortable => sortable.Axis, SortableAxis.Horizontal)
            .Add(sortable => sortable.HandleOnly, true)
            .Add(sortable => sortable.ShowHandle, true)
            .Add(sortable => sortable.Animated, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSortable"]));
        Assert.Contains(JSInterop.Invocations["import"], invocation =>
            invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var bind = Assert.Single(module.Invocations["bindSortable"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<Sortable>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("horizontal", type.GetProperty("axis")!.GetValue(options));
        Assert.True((bool)type.GetProperty("handleOnly")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("showHandle")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("animated")!.GetValue(options)!);
        Assert.Equal(3, ((string[])type.GetProperty("itemIds")!.GetValue(options)!).Length);
    }

    [Fact]
    public async Task Sortable_UnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindSortable");
        module.SetupVoid("unbindSortable");

        var cut = Render<Sortable>(parameters => parameters.Add(sortable => sortable.Items, Three));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSortable"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindSortable"]);
    }

    [Fact]
    public void Sortable_ExternalItemsOrderWins()
    {
        var cut = Render<Sortable>(parameters => parameters.Add(sortable => sortable.Items, Three));

        cut.Render(parameters => parameters.Add(sortable => sortable.Items, new[]
        {
            Three[2],
            Three[0],
            Three[1],
        }));

        Assert.Equal(new[] { "c", "a", "b" }, cut.FindAll("[data-slot='sortable-item']").Select(item => item.GetAttribute("data-id")));
        Assert.Equal(new[] { "c", "a", "b" }, cut.Instance.CurrentItems.Select(item => item.Id));
    }

    [Fact]
    public void Sortable_ConsumerContentFollowsTheItems()
    {
        var cut = Render<Sortable>(parameters => parameters
            .Add(sortable => sortable.Items, Three)
            .AddChildContent("<p data-testid='footer'>Footer</p>"));

        Assert.Equal(3, cut.FindAll("[data-slot='sortable-item']").Count);
        Assert.Equal("Footer", cut.Find("[data-testid='footer']").TextContent.Trim());
    }
}
