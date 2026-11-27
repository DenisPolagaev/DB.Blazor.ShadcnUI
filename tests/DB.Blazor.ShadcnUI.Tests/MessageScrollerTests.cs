using Bunit;
using DB.Blazor.ShadcnUI;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Message Scroller family: every <c>data-slot</c>, the exact class lists from
/// <c>message-scroller.tsx</c>, the anchor/direction/active data attributes, and the wiring that
/// turns a button click into a module call. The scroll module itself is browser behaviour; here
/// bUnit records the interop instead.
/// </summary>
public class MessageScrollerTests : BunitContext
{
    private const string MessageScrollerModule = "./_content/DB.Blazor.ShadcnUI/dp-message-scroller.js";

    public MessageScrollerTests()
    {
        // The frame imports dp-message-scroller.js in OnAfterRender; loose mode records the calls
        // instead of failing, and the tests that assert the invocations add a module setup.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void MessageScroller_RendersEverySlotAndTheExactClassLists()
    {
        var cut = RenderScroller();

        var root = cut.Find("[data-slot='message-scroller']");
        Assert.Equal(
            "cn-message-scroller group/message-scroller relative flex size-full min-h-0 flex-col overflow-hidden",
            root.ClassName);
        Assert.Equal("true", root.GetAttribute("data-autoscroll"));

        var viewport = cut.Find("[data-slot='message-scroller-viewport']");
        Assert.Equal(
            "cn-message-scroller-viewport size-full min-h-0 min-w-0 scroll-fade-b scrollbar-thin "
            + "scrollbar-gutter-stable overflow-y-auto overscroll-contain contain-content "
            + "data-autoscrolling:scrollbar-thumb-transparent data-autoscrolling:scrollbar-track-transparent "
            + "data-pending-scroll:invisible",
            viewport.ClassName);
        // Radix's labelled, keyboard-focusable scroll region.
        Assert.Equal("region", viewport.GetAttribute("role"));
        Assert.Equal("Messages", viewport.GetAttribute("aria-label"));
        Assert.Equal("0", viewport.GetAttribute("tabindex"));

        var content = cut.Find("[data-slot='message-scroller-content']");
        Assert.Equal("cn-message-scroller-content flex h-max min-h-full flex-col", content.ClassName);
        Assert.Equal("log", content.GetAttribute("role"));
        Assert.Equal("additions", content.GetAttribute("aria-relevant"));

        var items = cut.FindAll("[data-slot='message-scroller-item']");
        Assert.Equal(2, items.Count);
        Assert.Equal(
            "cn-message-scroller-item min-w-0 shrink-0 [contain-intrinsic-size:auto_10rem] [content-visibility:auto]",
            items[0].ClassName);

        var button = cut.Find("[data-slot='message-scroller-button']");
        Assert.Equal(
            Cn.Merge(
                ButtonVariants.Get(ButtonVariant.Secondary, ButtonSize.IconSm),
                MessageScrollerButton.BaseClasses),
            button.ClassName);
    }

    [Fact]
    public void MessageScrollerItem_RendersTheAnchorAndTheMessageId()
    {
        var cut = RenderScroller();

        var items = cut.FindAll("[data-slot='message-scroller-item']");
        Assert.Equal("true", items[0].GetAttribute("data-scroll-anchor"));
        Assert.Equal("false", items[1].GetAttribute("data-scroll-anchor"));
        Assert.Equal("m-0", items[0].GetAttribute("data-message-id"));
        Assert.Equal("m-1", items[1].GetAttribute("data-message-id"));

        var plain = Render<MessageScrollerItem>(parameters => parameters.AddChildContent("Row"));
        var item = plain.Find("[data-slot='message-scroller-item']");
        Assert.Equal("false", item.GetAttribute("data-scroll-anchor"));
        Assert.Null(item.GetAttribute("data-message-id"));
        Assert.Equal("Row", item.TextContent.Trim());
    }

    [Fact]
    public void MessageScrollerButton_RendersTheButtonDefaultsAndStaysInactiveBeforeJsReports()
    {
        var cut = RenderScroller();

        var button = cut.Find("[data-slot='message-scroller-button']");
        Assert.Equal("secondary", button.GetAttribute("data-variant"));
        Assert.Equal("icon-sm", button.GetAttribute("data-size"));
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("end", button.GetAttribute("data-direction"));
        // Nothing has been measured yet, so nothing is scrollable and the control is inactive.
        Assert.Equal("false", button.GetAttribute("data-active"));
        Assert.True(button.HasAttribute("inert"));
        Assert.Equal("-1", button.GetAttribute("tabindex"));
        Assert.Equal("Scroll to end", button.TextContent.Trim());

        var label = button.QuerySelector("span.sr-only");
        Assert.NotNull(label);
        Assert.Equal("Scroll to end", label!.TextContent.Trim());

        var icon = button.QuerySelector("svg");
        Assert.NotNull(icon);
        Assert.Equal("true", icon!.GetAttribute("aria-hidden"));
        Assert.Equal(2, icon.QuerySelectorAll("path").Length);
    }

    [Fact]
    public void MessageScrollerButton_StartDirectionRotatesTheIconThroughTheClassList()
    {
        var cut = Render<MessageScroller>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<MessageScrollerButton>(0);
                builder.AddAttribute(1, "Direction", MessageScrollerDirection.Start);
                builder.CloseComponent();
            }));

        var button = cut.Find("[data-slot='message-scroller-button']");
        Assert.Equal("start", button.GetAttribute("data-direction"));
        Assert.Equal("false", button.GetAttribute("data-active"));
        Assert.Contains("data-[direction=start]:top-4", button.ClassName);
        Assert.Contains("data-[direction=start]:data-[active=false]:-translate-y-full", button.ClassName);
        Assert.Contains("data-[direction=start]:[&_svg]:rotate-180", button.ClassName);
        Assert.Equal("Scroll to start", button.TextContent.Trim());
    }

    [Fact]
    public void MessageScroller_ImportsTheModuleAndBindsTheViewport()
    {
        var module = JSInterop.SetupModule(MessageScrollerModule);
        module.SetupVoid("bindMessageScroller");

        var cut = RenderScroller();
        Assert.NotEmpty(cut.FindAll("[data-slot='message-scroller-item']"));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMessageScroller"]));

        var imports = JSInterop.Invocations["import"];
        Assert.Single(imports);
        Assert.Equal(MessageScrollerModule, imports[0].Arguments[0]);

        var bind = Assert.Single(module.Invocations["bindMessageScroller"]);
        Assert.Equal(4, bind.Arguments.Count);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<ElementReference>(bind.Arguments[1]);
        Assert.IsType<DotNetObjectReference<MessageScroller>>(bind.Arguments[2]);

        // The provider defaults are handed to the module: follow the end, 8 px edge threshold.
        var options = bind.Arguments[3]!;
        var type = options.GetType();
        Assert.True((bool)type.GetProperty("autoScroll")!.GetValue(options)!);
        Assert.Equal("end", (string?)type.GetProperty("defaultScrollPosition")!.GetValue(options));
        Assert.Equal(8d, (double)type.GetProperty("scrollEdgeThreshold")!.GetValue(options)!);
        Assert.Equal(64d, (double)type.GetProperty("scrollPreviousItemPeek")!.GetValue(options)!);
        Assert.Equal(0d, (double)type.GetProperty("scrollMargin")!.GetValue(options)!);
    }

    [Fact]
    public async Task MessageScrollerButton_ClickScrollsThroughTheModuleOnceActive()
    {
        var module = JSInterop.SetupModule(MessageScrollerModule);
        module.SetupVoid("bindMessageScroller");
        module.SetupVoid("scrollMessageScroller");

        var cut = RenderScroller();

        // The frame binds the module when the viewport rendered; the click path needs that binding.
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMessageScroller"]));

        var button = cut.Find("[data-slot='message-scroller-button']");
        Assert.Equal("false", button.GetAttribute("data-active"));

        // Stand in for the browser: the module reports there is content below.
        await cut.InvokeAsync(() => cut.Instance.OnScrollState(true, true, false));
        cut.WaitForAssertion(
            () => Assert.Equal("true", cut.Find("[data-slot='message-scroller-button']").GetAttribute("data-active")));

        cut.Find("[data-slot='message-scroller-button']").Click();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["scrollMessageScroller"]));
        Assert.Equal("end", module.Invocations["scrollMessageScroller"][0].Arguments[2]);
    }

    [Fact]
    public async Task MessageScroller_OnScrollStateDrivesBothButtons()
    {
        var cut = RenderScroller();
        var root = cut.Instance;

        // Scrolled away from the end: only the end button is active.
        await cut.InvokeAsync(() => root.OnScrollState(true, false, false));
        cut.WaitForAssertion(() => Assert.Equal(
            "true",
            cut.Find("[data-slot='message-scroller-button']").GetAttribute("data-active")));
        Assert.True(root.IsScrollable);
        Assert.False(root.IsAtStart);
        Assert.False(root.IsAtEnd);

        // Back at the end: the control goes inert again.
        await cut.InvokeAsync(() => root.OnScrollState(true, false, true));
        cut.WaitForAssertion(() => Assert.Equal(
            "false",
            cut.Find("[data-slot='message-scroller-button']").GetAttribute("data-active")));
        Assert.True(root.IsAtEnd);

        await cut.InvokeAsync(() => root.OnScrollState(false, true, true));
        cut.WaitForAssertion(() => Assert.False(root.IsScrollable));
    }

    [Fact]
    public void MessageScroller_ConsumerClassOverridesTheDefaults()
    {
        var cut = Render<MessageScroller>(parameters => parameters
            .Add(p => p.Class, "flex-row")
            .AddChildContent("Body"));

        var className = cut.Find("[data-slot='message-scroller']").ClassName;
        Assert.Contains("flex-row", className);
        Assert.DoesNotContain("flex-col", className);
    }

    [Fact]
    public void MessageScrollerViewport_ConsumerClassOverridesTheDefaults()
    {
        var cut = Render<MessageScroller>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<MessageScrollerViewport>(0);
                builder.AddAttribute(1, "Class", "overflow-y-scroll");
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(viewport => viewport.AddContent(0, "Rows")));
                builder.CloseComponent();
            }));

        var className = cut.Find("[data-slot='message-scroller-viewport']").ClassName;
        Assert.Contains("overflow-y-scroll", className);
        Assert.DoesNotContain("overflow-y-auto", className);
    }

    [Fact]
    public void MessageScrollerContent_ConsumerClassOverridesTheDefaults()
    {
        var cut = Render<MessageScrollerContent>(parameters => parameters
            .Add(p => p.Class, "flex-row")
            .AddChildContent("Rows"));

        var className = cut.Find("[data-slot='message-scroller-content']").ClassName;
        Assert.Contains("flex-row", className);
        Assert.DoesNotContain("flex-col", className);
    }

    [Fact]
    public void MessageScrollerItem_ConsumerClassOverridesTheDefaults()
    {
        var cut = Render<MessageScrollerItem>(parameters => parameters
            .Add(p => p.Class, "min-w-8")
            .AddChildContent("Row"));

        var className = cut.Find("[data-slot='message-scroller-item']").ClassName;
        Assert.Contains("min-w-8", className);
        Assert.DoesNotContain("min-w-0", className);
    }

    [Fact]
    public void MessageScrollerButton_ConsumerClassOverridesTheDefaults()
    {
        var cut = Render<MessageScroller>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<MessageScrollerButton>(0);
                builder.AddAttribute(1, "Class", "inset-s-0");
                builder.CloseComponent();
            }));

        var className = cut.Find("[data-slot='message-scroller-button']").ClassName;
        Assert.Contains("inset-s-0", className);
        Assert.DoesNotContain("inset-s-1/2", className);
    }

    [Fact]
    public void MessageScrollerProvider_RendersItsChildrenAndCascadesTheSettings()
    {
        var cut = Render<MessageScrollerProvider>(parameters => parameters
            .Add(p => p.AutoScroll, false)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<MessageScroller>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(root => root.AddContent(0, "Provider child")));
                builder.CloseComponent();
            }));

        // Renderless: the provider only cascades, it wraps nothing.
        Assert.Empty(cut.FindAll("[data-slot='message-scroller-provider']"));
        Assert.Single(cut.FindAll("[data-slot='message-scroller']"));

        var root = cut.Find("[data-slot='message-scroller']");
        Assert.Equal("false", root.GetAttribute("data-autoscroll"));
        Assert.Equal("Provider child", root.TextContent.Trim());
    }

    [Fact]
    public void MessageScrollerProvider_DefaultsAutoScrollToTrue()
    {
        var cut = RenderScroller();

        Assert.Equal("true", cut.Find("[data-slot='message-scroller']").GetAttribute("data-autoscroll"));
    }

    [Fact]
    public async Task MessageScroller_PublicStateAndMethodsAreSafeWithoutJs()
    {
        // No viewport: nothing can bind, the state stays at its "nothing to scroll" defaults.
        var cut = Render<MessageScroller>(parameters => parameters.AddChildContent("Empty"));

        Assert.False(cut.Instance.IsScrollable);
        Assert.True(cut.Instance.IsAtStart);
        Assert.True(cut.Instance.IsAtEnd);

        await cut.Instance.ScrollToEndAsync();
        await cut.Instance.ScrollToStartAsync();

        Assert.False(cut.Instance.IsScrollable);
    }

    /// <summary>Renders the frame with a two-row transcript and the default end button.</summary>
    private IRenderedComponent<MessageScroller> RenderScroller() =>
        Render<MessageScroller>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<MessageScrollerViewport>(0);
            builder.AddAttribute(1, "ChildContent", ScrollerContent());
            builder.CloseComponent();

            builder.OpenComponent<MessageScrollerButton>(2);
            builder.CloseComponent();
        }));

    /// <summary>Two rows; the first one is a turn anchor.</summary>
    private static RenderFragment ScrollerContent() => builder =>
    {
        builder.OpenComponent<MessageScrollerContent>(0);
        builder.AddAttribute(1, "ChildContent", (RenderFragment)(content =>
        {
            for (var index = 0; index < 2; index++)
            {
                content.OpenComponent<MessageScrollerItem>(index * 10);
                content.AddAttribute(index * 10 + 1, "MessageId", $"m-{index}");
                content.AddAttribute(index * 10 + 2, "ScrollAnchor", index == 0);
                content.AddAttribute(
                    index * 10 + 3,
                    "ChildContent",
                    (RenderFragment)(item => item.AddContent(0, $"Message {index}")));
                content.CloseComponent();
            }
        }));
        builder.CloseComponent();
    };
}
