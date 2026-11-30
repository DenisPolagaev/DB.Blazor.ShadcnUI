using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the status extension of <see cref="Badge"/> (the DiceUI <c>Status</c> idea expressed as a
/// dot, <c>data-status</c> and an accessible name) and the <see cref="BadgeOverflow"/> row: the
/// server-side truncation to <see cref="BadgeOverflow.Max"/>, the +N counter, the full item list in
/// <c>title</c>/<c>aria-label</c> and the JS bind the module needs for width-aware trimming.
/// </summary>
public class BadgeStatusTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-badge-overflow.js";

    private static readonly string[] Five = ["Alpha", "Beta", "Gamma", "Delta", "Epsilon"];

    public BadgeStatusTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindBadgeOverflow");
        module.SetupVoid("unbindBadgeOverflow");
    }

    [Fact]
    public void Badge_Status_RendersDataStatusDotAndAccessibleName()
    {
        var cut = Render<Badge>(parameters => parameters
            .Add(p => p.Status, BadgeStatus.Online)
            .AddChildContent("Online"));

        var badge = cut.Find("span[data-slot='badge']");
        Assert.Equal("online", badge.GetAttribute("data-status"));
        Assert.Equal("Online", badge.GetAttribute("aria-label"));

        var dot = cut.Find("span[data-slot='badge-status-dot']");
        Assert.Equal("true", dot.GetAttribute("aria-hidden"));
        Assert.Contains("bg-emerald-500", dot.ClassName);
        Assert.Contains("Online", badge.TextContent);
    }

    [Fact]
    public void Badge_StatusWithoutDot_OmitsTheDotElement()
    {
        var cut = Render<Badge>(parameters => parameters
            .Add(p => p.Status, BadgeStatus.Busy)
            .Add(p => p.Dot, false)
            .AddChildContent("Busy"));

        Assert.Empty(cut.FindAll("[data-slot='badge-status-dot']"));
        Assert.Equal("busy", cut.Find("span[data-slot='badge']").GetAttribute("data-status"));
    }

    [Fact]
    public void Badge_Pulse_AnimatesTheDot()
    {
        var cut = Render<Badge>(parameters => parameters
            .Add(p => p.Status, BadgeStatus.Online)
            .Add(p => p.Pulse, true));

        var dot = cut.Find("[data-slot='badge-status-dot']");
        Assert.Contains("animate-pulse", dot.ClassName);
        Assert.Contains("size-1.5", dot.ClassName);
    }

    [Theory]
    [InlineData(BadgeStatus.Online, "online", "bg-emerald-500", "Online")]
    [InlineData(BadgeStatus.Offline, "offline", "bg-muted-foreground", "Offline")]
    [InlineData(BadgeStatus.Busy, "busy", "bg-destructive", "Busy")]
    [InlineData(BadgeStatus.Away, "away", "bg-amber-500", "Away")]
    public void Badge_Status_RendersEveryState(BadgeStatus status, string value, string dotClass, string label)
    {
        var cut = Render<Badge>(parameters => parameters.Add(p => p.Status, status));

        var badge = cut.Find("span[data-slot='badge']");
        Assert.Equal(value, badge.GetAttribute("data-status"));
        Assert.Equal(label, badge.GetAttribute("aria-label"));
        Assert.Contains(dotClass, cut.Find("[data-slot='badge-status-dot']").ClassName);
        // With no ChildContent the status label becomes the text, so the badge is never empty.
        Assert.Equal(label, badge.TextContent.Trim());
    }

    [Fact]
    public void Badge_WithoutStatus_KeepsThePreviousMarkup()
    {
        var cut = Render<Badge>(parameters => parameters
            .Add(p => p.Variant, BadgeVariant.Outline)
            .AddChildContent("Plain"));

        var badge = cut.Find("span[data-slot='badge']");
        Assert.False(badge.HasAttribute("data-status"));
        Assert.False(badge.HasAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-slot='badge-status-dot']"));
        Assert.Equal("outline", badge.GetAttribute("data-variant"));
        Assert.Contains("cn-badge-variant-outline", badge.ClassName);
        Assert.Equal("Plain", badge.TextContent.Trim());
    }

    [Fact]
    public void BadgeOverflow_TruncatesToMaxAndShowsTheCount()
    {
        var cut = Render<BadgeOverflow>(parameters => parameters
            .Add(p => p.Items, Five)
            .Add(p => p.Max, 3));

        var badges = cut.FindAll("[data-slot='badge']");
        Assert.Equal(3, badges.Count);
        Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, badges.Select(b => b.TextContent.Trim()));

        var count = cut.Find("[data-slot='badge-overflow-count']");
        Assert.Equal("+2", count.TextContent.Trim());
    }

    [Fact]
    public void BadgeOverflow_TitleAndAriaLabelListEveryItem()
    {
        var cut = Render<BadgeOverflow>(parameters => parameters
            .Add(p => p.Items, Five)
            .Add(p => p.Max, 3));

        var root = cut.Find("[data-slot='badge-overflow']");
        var title = root.GetAttribute("title");
        var label = root.GetAttribute("aria-label");
        Assert.NotNull(title);
        Assert.Equal(title, label);

        foreach (var item in Five)
        {
            Assert.Contains(item, title);
        }
    }

    [Fact]
    public void BadgeOverflow_SkipsTheCountWhenEverythingFits()
    {
        var cut = Render<BadgeOverflow>(parameters => parameters
            .Add(p => p.Items, new[] { "Alpha", "Beta" })
            .Add(p => p.Max, 3));

        Assert.Equal(2, cut.FindAll("[data-slot='badge']").Count);
        Assert.Empty(cut.FindAll("[data-slot='badge-overflow-count']"));
    }

    [Fact]
    public void BadgeOverflow_UsesRenderItemWhenProvided()
    {
        var cut = Render<BadgeOverflow>(parameters => parameters
            .Add(p => p.Items, Five)
            .Add(p => p.Max, 3)
            .Add(p => p.RenderItem, (string item) => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "data-testid", "custom-item");
                builder.AddContent(2, item);
                builder.CloseElement();
            }));

        var custom = cut.FindAll("[data-testid='custom-item']");
        Assert.Equal(3, custom.Count);
        Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, custom.Select(item => item.TextContent.Trim()));
        // The custom renderer replaces the default badge markup.
        Assert.Empty(cut.FindAll("[data-slot='badge']"));
        Assert.Equal("+2", cut.Find("[data-slot='badge-overflow-count']").TextContent.Trim());
    }

    [Fact]
    public void BadgeOverflow_ForwardsClassStyleAndAdditionalAttributes()
    {
        var cut = Render<BadgeOverflow>(parameters => parameters
            .Add(p => p.Items, new[] { "Alpha" })
            .Add(p => p.Class, "my-overflow")
            .Add(p => p.Style, "max-width: 12rem")
            .AddUnmatched("data-testid", "overflow"));

        var root = cut.Find("[data-slot='badge-overflow']");
        Assert.Contains("my-overflow", root.ClassName);
        Assert.Contains("cn-badge-overflow", root.ClassName);
        Assert.Equal("max-width: 12rem", root.GetAttribute("style"));
        Assert.Equal("overflow", root.GetAttribute("data-testid"));
    }

    [Fact]
    public void BadgeOverflow_ImportsTheModuleAndBindsTheRoot()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindBadgeOverflow");

        var cut = Render<BadgeOverflow>(parameters => parameters
            .Add(p => p.Items, Five)
            .Add(p => p.Max, 3));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindBadgeOverflow"]));

        var imports = JSInterop.Invocations["import"];
        Assert.Single(imports);
        Assert.Equal(ModulePath, imports[0].Arguments[0]);

        var bind = Assert.Single(module.Invocations["bindBadgeOverflow"]);
        Assert.Equal(2, bind.Arguments.Count);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<BadgeOverflow>>(bind.Arguments[1]);
    }
}
