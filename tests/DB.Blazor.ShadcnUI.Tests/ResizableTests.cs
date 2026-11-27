using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the markup contract of the <c>Resizable</c> family: the <c>data-slot</c>/<c>data-panel-id</c>
/// attributes, the inverted <c>aria-orientation</c> of the handle, the effective sizes rendered as
/// <c>flex-grow</c> and the keyboard/collapse behaviour that lives in .NET.
/// </summary>
public class ResizableTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-resizable.js";

    public ResizableTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindResizableGroup");
        module.SetupVoid("unbindResizableGroup");
    }

    [Fact]
    public void PanelGroup_RendersShadcnSlotsAndHorizontalDefault()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters.AddChildContent("body"));

        var group = cut.Find("div[data-slot='resizable-panel-group']");
        Assert.Equal("horizontal", group.GetAttribute("aria-orientation"));
        Assert.NotNull(group.GetAttribute("data-panel-group"));
        Assert.Contains("cn-resizable-panel-group", Tokens(group.ClassName));
        Assert.Contains("flex", Tokens(group.ClassName));
        Assert.Contains("h-full", Tokens(group.ClassName));
        Assert.Contains("w-full", Tokens(group.ClassName));
        Assert.Contains("aria-[orientation=vertical]:flex-col", Tokens(group.ClassName));
        // The vertical variant class is always present, so the axis switch has to be a token check.
        Assert.DoesNotContain("flex-col", Tokens(group.ClassName));
    }

    [Fact]
    public void PanelGroup_VerticalSwitchesTheOrientationAndTheAxisClass()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .Add(p => p.Orientation, ShadcnOrientation.Vertical));

        var group = cut.Find("div[data-slot='resizable-panel-group']");
        Assert.Equal("vertical", group.GetAttribute("aria-orientation"));
        Assert.Contains("aria-[orientation=vertical]:flex-col", Tokens(group.ClassName));
    }

    [Fact]
    public void Panel_RendersEverySlotAndTheDefaultSizeAsFlexGrow()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .AddChildContent(TwoPanels(firstDefault: 25d, secondDefault: 75d)));

        var panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Equal(2, panels.Count);
        Assert.Contains("flex-grow: 25", panels[0].GetAttribute("style"));
        Assert.Contains("flex-basis: 0", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 75", panels[1].GetAttribute("style"));
        Assert.False(string.IsNullOrWhiteSpace(panels[0].GetAttribute("data-panel-id")));
        Assert.False(string.IsNullOrWhiteSpace(panels[1].GetAttribute("data-panel-id")));
        Assert.NotEqual(panels[0].GetAttribute("data-panel-id"), panels[1].GetAttribute("data-panel-id"));
        Assert.Equal("One", panels[0].TextContent.Trim());
        Assert.Equal("Two", panels[1].TextContent.Trim());
    }

    [Fact]
    public void Panel_WithoutDefaultSizeSharesTheGroupEqually()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters.AddChildContent(TwoPanels()));

        var panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 50", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 50", panels[1].GetAttribute("style"));
    }

    [Fact]
    public void Panel_WithoutDefaultSizeSplitsTheRemainder()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters.AddChildContent(builder =>
        {
            Panel(builder, 0, "One", defaultSize: 25d);
            Handle(builder, 10);
            Panel(builder, 20, "Two");
            Handle(builder, 30);
            Panel(builder, 40, "Three");
        }));

        var panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 25", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 37.5", panels[1].GetAttribute("style"));
        Assert.Contains("flex-grow: 37.5", panels[2].GetAttribute("style"));
    }

    [Fact]
    public void Panel_ThreeUnsetPanelsRenderThirds()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters.AddChildContent(builder =>
        {
            Panel(builder, 0, "One");
            Handle(builder, 10);
            Panel(builder, 20, "Two");
            Handle(builder, 30);
            Panel(builder, 40, "Three");
        }));

        var panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.All(panels, panel => Assert.Contains("flex-grow: 33.333", panel.GetAttribute("style")));
    }

    [Fact]
    public void Handle_RendersSeparatorAriaAndTheGrip()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .AddChildContent(TwoPanels(firstDefault: 25d, secondDefault: 75d, withHandle: true)));

        var handle = cut.Find("div[data-slot='resizable-handle']");
        Assert.Equal("separator", handle.GetAttribute("role"));
        // A horizontal group renders a vertical separator — the inverted axis the class list keys on.
        Assert.Equal("vertical", handle.GetAttribute("aria-orientation"));
        Assert.Equal("0", handle.GetAttribute("tabindex"));
        Assert.Equal("25", handle.GetAttribute("aria-valuenow"));
        Assert.Equal("10", handle.GetAttribute("aria-valuemin"));
        Assert.Equal("100", handle.GetAttribute("aria-valuemax"));
        Assert.Null(handle.GetAttribute("aria-disabled"));

        var tokens = Tokens(handle.ClassName);
        Assert.Contains("cn-resizable-handle", tokens);
        Assert.Contains("w-px", tokens);
        Assert.Contains("bg-border", tokens);
        Assert.Contains("after:left-1/2", tokens);
        Assert.Contains("after:-translate-x-1/2", tokens);
        Assert.Contains("focus-visible:ring-ring", tokens);
        Assert.Contains("aria-[orientation=horizontal]:h-px", tokens);
        Assert.Contains("aria-[orientation=horizontal]:w-full", tokens);
        Assert.Contains("aria-[orientation=horizontal]:after:h-1", tokens);
        Assert.Contains("[&[aria-orientation=horizontal]>div]:rotate-90", tokens);

        var icon = handle.QuerySelector("div.cn-resizable-handle-icon");
        Assert.NotNull(icon);
        Assert.Contains("cn-resizable-handle-icon", icon!.ClassName);
        Assert.Contains("z-10", icon.ClassName);
        Assert.Contains("shrink-0", icon.ClassName);
    }

    [Fact]
    public void Handle_OmitsTheGripWithoutWithHandle()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters.AddChildContent(TwoPanels()));

        var handle = cut.Find("div[data-slot='resizable-handle']");
        Assert.Empty(handle.QuerySelectorAll("div.cn-resizable-handle-icon"));
    }

    [Fact]
    public void Handle_InVerticalGroupIsHorizontal()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .Add(p => p.Orientation, ShadcnOrientation.Vertical)
            .AddChildContent(TwoPanels(firstDefault: 25d, secondDefault: 75d)));

        Assert.Equal("horizontal", cut.Find("div[data-slot='resizable-handle']").GetAttribute("aria-orientation"));
    }

    [Fact]
    public void Handle_DisabledIsNotFocusableAndIgnoresTheKeyboard()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .AddChildContent(TwoPanels(disabled: true)));

        var handle = cut.Find("div[data-slot='resizable-handle']");
        Assert.Equal("-1", handle.GetAttribute("tabindex"));
        Assert.Equal("true", handle.GetAttribute("aria-disabled"));

        handle.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        var panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 50", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 50", panels[1].GetAttribute("style"));
    }

    [Fact]
    public void Handle_ArrowRightMovesOnePercent()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters.AddChildContent(TwoPanels()));

        cut.Find("div[data-slot='resizable-handle']").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        var panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 51", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 49", panels[1].GetAttribute("style"));
        Assert.Equal("51", cut.Find("div[data-slot='resizable-handle']").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Handle_ShiftArrowMovesTenPercentAndHomeGoesToTheMinimum()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters.AddChildContent(TwoPanels()));
        var handle = cut.Find("div[data-slot='resizable-handle']");

        handle.KeyDown(new KeyboardEventArgs { Key = "ArrowRight", ShiftKey = true });
        var panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 60", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 40", panels[1].GetAttribute("style"));

        cut.Find("div[data-slot='resizable-handle']").KeyDown(new KeyboardEventArgs { Key = "Home" });
        panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 10", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 90", panels[1].GetAttribute("style"));

        cut.Find("div[data-slot='resizable-handle']").KeyDown(new KeyboardEventArgs { Key = "End" });
        panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 90", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 10", panels[1].GetAttribute("style"));
    }

    [Fact]
    public async Task Panel_ControlledSizeWinsAndTheDragIsReported()
    {
        var reported = 0d;
        var cut = Render<ResizablePanelGroup>(parameters => parameters.AddChildContent(TwoPanels(
            firstDefault: 60d,
            secondDefault: 40d,
            firstSize: 70d,
            firstSizeChanged: EventCallback.Factory.Create<double>(this, value => reported = value))));

        var panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 70", panels[0].GetAttribute("style"));

        // The JS module reports the dragged percentages; a controlled panel keeps its own value.
        await cut.InvokeAsync(() => cut.Instance.OnResize("group", new[] { 30d, 70d }));

        panels = cut.FindAll("div[data-slot='resizable-panel']");
        Assert.Contains("flex-grow: 70", panels[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 70", panels[1].GetAttribute("style"));
        Assert.Equal(30d, reported, 3);
    }

    [Fact]
    public async Task PanelGroup_LayoutChangedReportsThePercentagesByPanelId()
    {
        IReadOnlyDictionary<string, double>? layout = null;
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .Add(p => p.LayoutChanged, (IReadOnlyDictionary<string, double> value) => layout = value)
            .AddChildContent(builder =>
            {
                Panel(builder, 0, "30%", defaultSize: 30d, minSize: 20d, id: "left");
                Handle(builder, 10);
                Panel(builder, 20, "70%", defaultSize: 70d, minSize: 30d, id: "right");
            }));

        await cut.InvokeAsync(() => cut.Instance.OnResize("group", new[] { 40d, 60d }));

        Assert.NotNull(layout);
        Assert.Equal(40d, layout!["left"], 3);
        Assert.Equal(60d, layout["right"], 3);

        cut.Find("div[data-slot='resizable-handle']").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.Equal(41d, layout!["left"], 3);
        Assert.Equal(59d, layout["right"], 3);
    }

    [Fact]
    public void Panel_ConsumerClassMergesWithTheDefaults()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .AddChildContent(TwoPanels(firstClass: "overflow-visible p-6")));

        var panel = cut.Find("div[data-slot='resizable-panel']");
        Assert.Contains("overflow-visible", Tokens(panel.ClassName));
        Assert.DoesNotContain("overflow-hidden", Tokens(panel.ClassName));
        Assert.Contains("p-6", Tokens(panel.ClassName));
        Assert.Contains("min-w-0", Tokens(panel.ClassName));
    }

    [Fact]
    public void PanelGroup_ConsumerClassMergesWithTheDefaults()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .Add(p => p.Class, "h-40 max-w-sm rounded-lg border")
            .AddChildContent("body"));

        var group = cut.Find("div[data-slot='resizable-panel-group']");
        var tokens = Tokens(group.ClassName);
        Assert.Contains("h-40", tokens);
        Assert.DoesNotContain("h-full", tokens);
        Assert.Contains("max-w-sm", tokens);
        Assert.Contains("rounded-lg", tokens);
        Assert.Contains("border", tokens);
        Assert.Contains("cn-resizable-panel-group", tokens);
    }

    [Fact]
    public void Handle_ConsumerClassMergesWithTheDefaults()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .AddChildContent(TwoPanels(handleClass: "bg-primary")));

        var tokens = Tokens(cut.Find("div[data-slot='resizable-handle']").ClassName);
        Assert.Contains("bg-primary", tokens);
        Assert.DoesNotContain("bg-border", tokens);
        Assert.Contains("cn-resizable-handle", tokens);
    }

    [Fact]
    public void PanelGroup_ExtraAttributesLandOnTheRoot()
    {
        var cut = Render<ResizablePanelGroup>(parameters => parameters
            .AddUnmatched("id", "split")
            .AddUnmatched("data-testid", "split"));

        var group = cut.Find("div[data-slot='resizable-panel-group']");
        Assert.Equal("split", group.GetAttribute("id"));
        Assert.Equal("split", group.GetAttribute("data-testid"));
    }

    private static string[] Tokens(string? className) =>
        (className ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static RenderFragment TwoPanels(
        double? firstDefault = null,
        double? secondDefault = null,
        double? firstSize = null,
        EventCallback<double> firstSizeChanged = default,
        double firstMin = 10d,
        string? firstClass = null,
        bool withHandle = false,
        bool disabled = false,
        string? handleClass = null) =>
        builder =>
        {
            Panel(builder, 0, "One", firstDefault, firstSize, firstMin, firstSizeChanged, firstClass);
            Handle(builder, 10, withHandle, disabled, handleClass);
            Panel(builder, 20, "Two", secondDefault);
        };

    private static void Panel(
        RenderTreeBuilder builder,
        int sequence,
        string text,
        double? defaultSize = null,
        double? size = null,
        double minSize = 10d,
        EventCallback<double> sizeChanged = default,
        string? className = null,
        string? id = null)
    {
        builder.OpenComponent<ResizablePanel>(sequence);
        builder.AddAttribute(sequence + 1, "DefaultSize", defaultSize);
        builder.AddAttribute(sequence + 2, "MinSize", minSize);
        builder.AddAttribute(sequence + 3, "Size", size);
        if (sizeChanged.HasDelegate)
        {
            builder.AddAttribute(sequence + 4, "SizeChanged", sizeChanged);
        }

        if (className is not null)
        {
            builder.AddAttribute(sequence + 5, "Class", className);
        }

        if (id is not null)
        {
            builder.AddAttribute(sequence + 7, "Id", id);
        }

        builder.AddAttribute(sequence + 6, "ChildContent", (RenderFragment)(content => content.AddContent(0, text)));
        builder.CloseComponent();
    }

    private static void Handle(
        RenderTreeBuilder builder,
        int sequence,
        bool withHandle = false,
        bool disabled = false,
        string? className = null)
    {
        builder.OpenComponent<ResizableHandle>(sequence);
        builder.AddAttribute(sequence + 1, "WithHandle", withHandle);
        builder.AddAttribute(sequence + 2, "Disabled", disabled);
        if (className is not null)
        {
            builder.AddAttribute(sequence + 3, "Class", className);
        }

        builder.CloseComponent();
    }
}
