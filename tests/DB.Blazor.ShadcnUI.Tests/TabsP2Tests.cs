using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the P2 Tabs extensions: close/removal, the close predicate and hover affordance, pointer and
/// keyboard reorder, the measured and pinned overflow modes, lazy/visited panels and the generated
/// <c>Items</c> mode. The original roving-focus, controlled/uncontrolled and ARIA contract is
/// covered by <see cref="LayoutNavigationTests"/> and <see cref="GenericValueTests"/>.
/// </summary>
public class TabsP2Tests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-tabs.js";

    public TabsP2Tests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Tabs_ClosableRendersAriaLabelledCloseControl()
    {
        var cut = RenderManual(tabs => tabs.Add(tab => tab.Closable, true));

        var close = cut.FindAll("[data-slot='tabs-close']")[0];
        Assert.Equal("BUTTON", close.TagName);
        Assert.Null(close.GetAttribute("role"));
        Assert.Equal("Close one", close.GetAttribute("aria-label"));
        Assert.Equal("tabs-close", close.GetAttribute("data-slot"));
        Assert.Null(close.GetAttribute("aria-disabled"));
    }

    [Fact]
    public void Tabs_CloseableAliasAndHoverAffordanceAreMarked()
    {
        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.Closeable, true)
            .Add(tab => tab.ShowCloseOnHover, true));

        var close = cut.FindAll("[data-slot='tabs-close']")[0];
        Assert.Contains("opacity-0", close.ClassName);
        Assert.Contains("group-hover/tabs-trigger:opacity-100", close.ClassName);
    }

    [Fact]
    public void Tabs_CloseButtonRemovesTheTriggerAndPanel()
    {
        var cut = RenderManual(tabs => tabs.Add(tab => tab.Closable, true));

        cut.FindAll("[data-slot='tabs-close']")[0].Click();

        Assert.Equal(2, cut.FindAll("[data-slot='tabs-trigger']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='tabs-content']").Count);
        Assert.DoesNotContain("One", cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.TextContent));
    }

    [Fact]
    public void Tabs_CloseAsyncRaisesTheEventWithTheOldIndex()
    {
        TabsCloseEventArgs<string>? closed = null;
        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.Closable, true)
            .Add(tab => tab.Closed, args => closed = args));

        cut.InvokeAsync(() => cut.Instance.CloseAsync("two"));

        Assert.NotNull(closed);
        Assert.Equal("two", closed!.Value);
        Assert.Equal("two", closed.Item);
        Assert.Equal(1, closed.Index);
        Assert.Equal("one", cut.Instance.SelectedValue);
        Assert.Equal(new[] { "One", "Three" }, cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.TextContent.Trim()));
    }

    [Fact]
    public void Tabs_ClosingTheActiveTabSelectsTheNextRemainingTab()
    {
        var cut = RenderManual(tabs => tabs.Add(tab => tab.Closable, true));

        cut.InvokeAsync(() => cut.Instance.CloseAsync("one"));

        Assert.Equal("two", cut.Instance.SelectedValue);
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[0].GetAttribute("data-state"));
        Assert.Equal("Two", cut.Find("[data-slot='tabs-content'][data-state='active']").TextContent.Trim());
    }

    [Fact]
    public void Tabs_CanCloseFalseDisablesTheControlAndBlocksCloseAsync()
    {
        var closed = 0;
        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.Closable, true)
            .Add(tab => tab.CanClose, value => value != "one")
            .Add(tab => tab.Closed, _ => closed++));

        var close = cut.FindAll("[data-slot='tabs-close']")[0];
        Assert.Equal("true", close.GetAttribute("aria-disabled"));
        Assert.Equal("true", close.GetAttribute("data-disabled"));

        close.Click();
        cut.InvokeAsync(() => cut.Instance.CloseAsync("one"));

        Assert.Equal(0, closed);
        Assert.Equal(3, cut.FindAll("[data-slot='tabs-trigger']").Count);
    }

    [Fact]
    public async Task Tabs_ReorderAsyncRaisesTheEventAndKeepsTheSelection()
    {
        TabsReorderEventArgs<string>? reordered = null;
        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.Reorderable, true)
            .Add(tab => tab.Reordered, args => reordered = args));

        await cut.InvokeAsync(() => cut.Instance.ReorderAsync(0, 2));

        Assert.NotNull(reordered);
        Assert.Equal("one", reordered!.Value);
        Assert.Equal(0, reordered.OldIndex);
        Assert.Equal(2, reordered.NewIndex);
        Assert.Equal("one", cut.Instance.SelectedValue);
        Assert.Equal(new[] { "2", "0", "1" }, cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.GetAttribute("data-order")));
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[0].GetAttribute("data-state"));
    }

    [Fact]
    public async Task Tabs_AllowReorderAliasAndJsEntryPointShareTheSamePath()
    {
        TabsReorderEventArgs<string>? reordered = null;
        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.AllowReorder, true)
            .Add(tab => tab.Reordered, args => reordered = args));

        await cut.InvokeAsync(() => cut.Instance.OnReorderAsync(2, 0));

        Assert.Equal("three", reordered!.Value);
        Assert.Equal(2, reordered.OldIndex);
        Assert.Equal(0, reordered.NewIndex);
        Assert.Equal(new[] { "1", "2", "0" }, cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.GetAttribute("data-order")));
    }

    [Fact]
    public void Tabs_AltArrowReordersWithoutChangingTheSelection()
    {
        TabsReorderEventArgs<string>? reordered = null;
        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.Reorderable, true)
            .Add(tab => tab.Reordered, args => reordered = args));

        cut.FindAll("[data-slot='tabs-trigger']")[0].KeyDown(new KeyboardEventArgs
        {
            Key = "ArrowRight",
            AltKey = true,
        });

        Assert.NotNull(reordered);
        Assert.Equal(0, reordered!.OldIndex);
        Assert.Equal(1, reordered.NewIndex);
        Assert.Equal("one", cut.Instance.SelectedValue);
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[0].GetAttribute("data-state"));
        Assert.Equal(new[] { "1", "0", "2" }, cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.GetAttribute("data-order")));
    }

    [Fact]
    public void Tabs_OverflowMoreUsesTheMaxVisibleFallback()
    {
        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.OverflowMode, TabsOverflowMode.More)
            .Add(tab => tab.MaxVisibleTabs, 2), four: true);

        var triggers = cut.FindAll("[data-slot='tabs-trigger']");
        Assert.Equal(4, triggers.Count);
        Assert.False(triggers[0].HasAttribute("hidden"));
        Assert.False(triggers[1].HasAttribute("hidden"));
        Assert.True(triggers[2].HasAttribute("hidden"));
        Assert.Equal("more", cut.Find("[data-slot='tabs-list']").GetAttribute("data-overflow"));
        Assert.Equal("more", cut.Find("[data-slot='tabs']").GetAttribute("data-overflow"));

        Assert.NotNull(cut.Find("[data-slot='tabs-more']"));
        Assert.Equal("More", cut.Find("[data-slot='tabs-more']").GetAttribute("aria-label"));

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='tabs-more-item']").Count));
        Assert.Equal(new[] { "three", "four" }, cut.FindAll("[data-slot='tabs-more-item']").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public void Tabs_MoreDropdownSelectsAHiddenTab()
    {
        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.OverflowMode, TabsOverflowMode.More)
            .Add(tab => tab.MaxVisibleTabs, 2), four: true);

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='tabs-more-item']").Count));

        cut.FindAll("[data-slot='tabs-more-item']")[0].Click();

        Assert.Equal("three", cut.Instance.SelectedValue);
        Assert.Equal("active", cut.FindAll("[data-slot='tabs-trigger']")[2].GetAttribute("data-state"));
        Assert.False(cut.FindAll("[data-slot='tabs-trigger']")[2].HasAttribute("hidden"));
    }

    [Fact]
    public async Task Tabs_OverflowJsCallbackMapsDisplayIndicesToValues()
    {
        var cut = RenderManual(
            tabs => tabs.Add(tab => tab.OverflowMode, TabsOverflowMode.More),
            four: true);

        await cut.InvokeAsync(() => cut.Instance.OnOverflowChangedAsync([2, 3]));

        var triggers = cut.FindAll("[data-slot='tabs-trigger']");
        Assert.False(triggers[1].HasAttribute("hidden"));
        Assert.True(triggers[2].HasAttribute("hidden"));
        Assert.True(triggers[3].HasAttribute("hidden"));
        Assert.Equal("true", triggers[2].GetAttribute("aria-hidden"));

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='tabs-more-item']").Count));
        Assert.Equal(new[] { "three", "four" }, cut.FindAll("[data-slot='tabs-more-item']").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public void Tabs_LazyInitiallyMountsOnlyTheSelectedPanel()
    {
        var cut = RenderManual(
            _ => { },
            lazy: true);

        var panels = cut.FindAll("[data-slot='tabs-content']");
        Assert.Single(panels);
        Assert.Equal("One", panels[0].TextContent.Trim());
        Assert.Equal("active", panels[0].GetAttribute("data-state"));
    }

    [Fact]
    public void Tabs_LazyMountsAVisitedPanelAndUnmountsItWithoutKeepMounted()
    {
        var cut = RenderManual(
            _ => { },
            lazy: true);

        cut.FindAll("[data-slot='tabs-trigger']")[1].Click();
        Assert.Single(cut.FindAll("[data-slot='tabs-content']"));
        Assert.Equal("Two", cut.Find("[data-slot='tabs-content']").TextContent.Trim());

        cut.FindAll("[data-slot='tabs-trigger']")[0].Click();
        Assert.Single(cut.FindAll("[data-slot='tabs-content']"));
        Assert.Equal("One", cut.Find("[data-slot='tabs-content']").TextContent.Trim());
    }

    [Fact]
    public void Tabs_LazyKeepMountedRetainsVisitedPanels()
    {
        var cut = RenderManual(
            _ => { },
            lazy: true,
            keepMounted: true);

        cut.FindAll("[data-slot='tabs-trigger']")[1].Click();

        var panels = cut.FindAll("[data-slot='tabs-content']");
        Assert.Equal(2, panels.Count);
        Assert.Equal("inactive", panels[0].GetAttribute("data-state"));
        Assert.True(panels[0].HasAttribute("hidden"));
        Assert.Equal("active", panels[1].GetAttribute("data-state"));
        Assert.Equal("true", panels[1].GetAttribute("data-keep-mounted"));
    }

    [Fact]
    public void Tabs_LazyForceMountRendersAnUnvisitedPanel()
    {
        var cut = RenderManual(
            _ => { },
            lazy: true,
            forceThird: true);

        var panels = cut.FindAll("[data-slot='tabs-content']");
        Assert.Equal(2, panels.Count);
        var third = panels.Single(panel => panel.TextContent.Trim() == "Three");
        Assert.Equal("inactive", third.GetAttribute("data-state"));
        Assert.True(third.HasAttribute("hidden"));
    }

    [Fact]
    public void Tabs_NonLazyKeepsTheOriginalEagerPanelBehaviour()
    {
        var cut = RenderManual(_ => { });

        var panels = cut.FindAll("[data-slot='tabs-content']");
        Assert.Equal(3, panels.Count);
        Assert.Equal(2, panels.Count(panel => panel.HasAttribute("hidden")));
    }

    [Fact]
    public void Tabs_GeneratedItemsSupportClose()
    {
        TabsCloseEventArgs<string>? closed = null;
        var cut = Render<Tabs<string>>(parameters => parameters
            .Add(tab => tab.Items, new[] { "alpha", "beta", "gamma" })
            .Add(tab => tab.DefaultValue, "alpha")
            .Add(tab => tab.Closable, true)
            .Add(tab => tab.Closed, args => closed = args));

        cut.InvokeAsync(() => cut.Instance.CloseAsync("beta"));

        Assert.NotNull(closed);
        Assert.Equal("beta", closed!.Value);
        Assert.Equal(new[] { "alpha", "gamma" }, cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.TextContent.Trim()));
        Assert.Equal(2, cut.FindAll("[data-slot='tabs-content']").Count);
    }

    [Fact]
    public async Task Tabs_GeneratedItemsSupportReorder()
    {
        TabsReorderEventArgs<string>? reordered = null;
        var cut = Render<Tabs<string>>(parameters => parameters
            .Add(tab => tab.Items, new[] { "alpha", "beta", "gamma" })
            .Add(tab => tab.DefaultValue, "alpha")
            .Add(tab => tab.Reorderable, true)
            .Add(tab => tab.Reordered, args => reordered = args));

        await cut.InvokeAsync(() => cut.Instance.ReorderAsync(0, 2));

        Assert.Equal("alpha", reordered!.Value);
        Assert.Equal("alpha", cut.Instance.SelectedValue);
        Assert.Equal(new[] { "beta", "gamma", "alpha" }, cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.TextContent.Trim()));
    }

    [Fact]
    public void Tabs_GeneratedItemsSupportOverflow()
    {
        var cut = Render<Tabs<string>>(parameters => parameters
            .Add(tab => tab.Items, new[] { "alpha", "beta", "gamma", "delta" })
            .Add(tab => tab.OverflowMode, TabsOverflowMode.More)
            .Add(tab => tab.MaxVisibleTabs, 2));

        Assert.Equal("more", cut.Find("[data-slot='tabs-list']").GetAttribute("data-overflow"));

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='tabs-more-item']").Count));
        Assert.Equal(new[] { "gamma", "delta" }, cut.FindAll("[data-slot='tabs-more-item']").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public void Tabs_ExternalItemsOrderWins()
    {
        var cut = Render<Tabs<string>>(parameters => parameters
            .Add(tab => tab.Items, new[] { "alpha", "beta", "gamma" }));

        cut.Render(parameters => parameters
            .Add(tab => tab.Items, new[] { "gamma", "alpha", "beta" }));

        Assert.Equal(new[] { "gamma", "alpha", "beta" }, cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.TextContent.Trim()));
    }

    [Fact]
    public void Tabs_NoFeaturesKeepsTheOriginalMarkup()
    {
        var cut = RenderManual(_ => { });

        Assert.Empty(cut.FindAll("[data-slot='tabs-close']"));
        Assert.Empty(cut.FindAll("[data-slot='tabs-more']"));
        Assert.Equal("none", cut.Find("[data-slot='tabs']").GetAttribute("data-overflow"));
        Assert.Null(cut.Find("[data-slot='tabs-trigger']").GetAttribute("data-reorderable"));
        Assert.Equal("active", cut.Find("[data-slot='tabs-content']").GetAttribute("data-state"));
    }

    [Fact]
    public void Tabs_ImportsTheModuleWithReorderAndOverflowOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindTabs");

        var cut = RenderManual(tabs => tabs
            .Add(tab => tab.Reorderable, true)
            .Add(tab => tab.OverflowMode, TabsOverflowMode.More));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindTabs"]));

        var bind = Assert.Single(module.Invocations["bindTabs"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<Tabs<string>>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.True((bool)type.GetProperty("reorderable")!.GetValue(options)!);
        Assert.Equal("more", type.GetProperty("overflowMode")!.GetValue(options));
        Assert.Null(type.GetProperty("maxVisibleTabs")!.GetValue(options));
    }

    [Fact]
    public async Task Tabs_UnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindTabs");
        module.SetupVoid("unbindTabs");

        var cut = RenderManual(tabs => tabs.Add(tab => tab.Reorderable, true));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindTabs"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindTabs"]);
    }

    private IRenderedComponent<Tabs<string>> RenderManual(
        Action<ComponentParameterCollectionBuilder<Tabs<string>>> configure,
        bool lazy = false,
        bool keepMounted = false,
        bool forceThird = false,
        bool four = false)
    {
        return Render<Tabs<string>>(parameters =>
        {
            parameters.Add(tab => tab.DefaultValue, "one");
            configure(parameters);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<TabsList>(0);
                builder.AddAttribute(1, "ChildContent", Triggers(four));
                builder.CloseComponent();

                AddPanel(builder, 10, "one", "One", lazy, keepMounted);
                AddPanel(builder, 20, "two", "Two", lazy, keepMounted);
                AddPanel(builder, 30, "three", "Three", lazy, keepMounted, forceThird);
                if (four)
                {
                    AddPanel(builder, 40, "four", "Four", lazy, keepMounted);
                }
            });
        });
    }

    private static RenderFragment Triggers(bool four) => builder =>
    {
        var labels = four
            ? new[] { ("one", "One"), ("two", "Two"), ("three", "Three"), ("four", "Four") }
            : [("one", "One"), ("two", "Two"), ("three", "Three")];

        for (var index = 0; index < labels.Length; index++)
        {
            var (value, label) = labels[index];

            builder.OpenComponent<TabsTrigger<string>>(index * 10);
            builder.AddAttribute((index * 10) + 1, "Value", value);
            builder.AddAttribute((index * 10) + 2, "ChildContent", (RenderFragment)(content => content.AddContent(0, label)));
            builder.CloseComponent();
        }
    };

    private static void AddPanel(
        RenderTreeBuilder builder,
        int sequence,
        string value,
        string label,
        bool lazy,
        bool keepMounted,
        bool forceMount = false)
    {
        builder.OpenComponent<TabsContent<string>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "Lazy", lazy);
        builder.AddAttribute(sequence + 3, "KeepMounted", keepMounted);
        builder.AddAttribute(sequence + 4, "ForceMount", forceMount);
        builder.AddAttribute(sequence + 5, "ChildContent", (RenderFragment)(content => content.AddContent(0, label)));
        builder.CloseComponent();
    }
}
