using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="BackgroundPattern"/> contract: the six pattern layers, their upstream default
/// sizes/colours, the CSS variables, the mask on the decorative layer only, animation and reduced
/// motion, the interactive grid (size, pointer module lifecycle), seeded meteor timings, the content
/// slot, clamping and class merging.
/// </summary>
public class BackgroundPatternTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-background-pattern.js";

    public BackgroundPatternTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindInteractiveGrid");
        module.SetupVoid("unbindInteractiveGrid");
        return module;
    }

    private IRenderedComponent<BackgroundPattern> RenderPattern(
        Action<ComponentParameterCollectionBuilder<BackgroundPattern>>? configure = null) =>
        Render<BackgroundPattern>(parameters => configure?.Invoke(parameters));

    private static RenderFragment Markup(string html) => builder => builder.AddMarkupContent(0, html);

    [Fact]
    public void BackgroundPattern_GridIsTheDefaultWithUpstreamSizeAndColour()
    {
        var cut = RenderPattern();

        var root = cut.Find("[data-slot='background-pattern']");
        Assert.Contains("cn-background-pattern", root.ClassName);
        Assert.Equal("grid", root.GetAttribute("data-pattern"));
        Assert.Equal("true", root.GetAttribute("data-animate"));
        var style = root.GetAttribute("style");
        Assert.Contains("--dp-bg-size: 40px", style);
        Assert.Contains("--dp-bg-color: rgb(156 163 175 / 0.3)", style);
        Assert.Contains("--dp-bg-speed: 15s", style);

        var grid = cut.Find("[data-slot='background-pattern-grid']");
        Assert.Contains("cn-bg-grid", grid.ClassName);
        Assert.Equal("true", cut.Find("[data-slot='background-pattern-layer']").GetAttribute("aria-hidden"));
    }

    [Fact]
    public void BackgroundPattern_DotsUseTheSixteenPixelGridAndRadialGradient()
    {
        var cut = RenderPattern(parameters => parameters.Add(pattern => pattern.PatternKind, BackgroundPatternKind.Dots));

        var root = cut.Find("[data-slot='background-pattern']");
        Assert.Equal("dots", root.GetAttribute("data-pattern"));
        Assert.Contains("--dp-bg-size: 16px", root.GetAttribute("style"));
        Assert.Contains("rgb(163 163 163 / 0.8)", root.GetAttribute("style"));
        Assert.Contains("cn-bg-dots", cut.Find("[data-slot='background-pattern-dots']").ClassName);
        Assert.Contains("radial-gradient(circle", cut.Markup);
    }

    [Fact]
    public void BackgroundPattern_SizeAndColorOverrideTheDefaults()
    {
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.Size, 24.5)
            .Add(pattern => pattern.Color, "#3b82f6"));

        var style = cut.Find("[data-slot='background-pattern']").GetAttribute("style");
        Assert.Contains("--dp-bg-size: 24.5px", style);
        Assert.Contains("--dp-bg-color: #3b82f6", style);
        Assert.Equal(24.5, cut.Instance.EffectiveSize);
    }

    [Fact]
    public void BackgroundPattern_MaskAppliesToTheDecorativeLayerOnly()
    {
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.Mask, "radial-gradient(ellipse at center, #000 40%, transparent 70%)")
            .Add(pattern => pattern.Children, Markup("<p>content</p>")));

        var layerStyle = cut.Find("[data-slot='background-pattern-layer']").GetAttribute("style");
        Assert.Contains("mask-image: radial-gradient", layerStyle);
        Assert.Contains("-webkit-mask-image", layerStyle);
        Assert.DoesNotContain("mask-image", cut.Find("[data-slot='background-pattern']").GetAttribute("style"));
    }

    [Fact]
    public void BackgroundPattern_AnimateFalseRendersAStaticLayer()
    {
        var cut = RenderPattern(parameters => parameters.Add(pattern => pattern.Animate, false));

        Assert.Equal("false", cut.Find("[data-slot='background-pattern']").GetAttribute("data-animate"));
        Assert.Contains(".cn-background-pattern[data-animate=\"true\"] .cn-bg-grid", cut.Markup);
    }

    [Fact]
    public void BackgroundPattern_SpeedSetsTheCycleAndFallsBackWhenNonPositive()
    {
        var cut = RenderPattern(parameters => parameters.Add(pattern => pattern.Speed, 4));
        Assert.Contains("--dp-bg-speed: 4s", cut.Find("[data-slot='background-pattern']").GetAttribute("style"));

        var fallback = RenderPattern(parameters => parameters.Add(pattern => pattern.Speed, 0));
        Assert.Contains("--dp-bg-speed: 15s", fallback.Find("[data-slot='background-pattern']").GetAttribute("style"));
    }

    [Fact]
    public void BackgroundPattern_RetroGridRendersTheCssFallbackAndClampsTheAngle()
    {
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.RetroGrid)
            .Add(pattern => pattern.Angle, 120));

        var root = cut.Find("[data-slot='background-pattern']");
        Assert.Equal("retro-grid", root.GetAttribute("data-pattern"));
        Assert.Contains("--dp-bg-size: 60px", root.GetAttribute("style"));
        Assert.Contains("--dp-bg-tilt: 89deg", root.GetAttribute("style"));
        Assert.Equal(89d, cut.Instance.EffectiveAngle);
        Assert.Contains("cn-bg-retro-tilt", cut.Markup);
        Assert.Contains("--dp-bg-tilt: 89deg", cut.Find("[data-slot='background-pattern-retro']").InnerHtml);
        Assert.Contains("cn-bg-retro-fade", cut.Markup);
        Assert.Contains("linear-gradient(to top, var(--background), transparent 90%)", cut.Markup);
    }

    [Fact]
    public void BackgroundPattern_MeteorsRenderSeededStreaks()
    {
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.Meteors)
            .Add(pattern => pattern.MeteorCount, 7));

        var meteors = cut.FindAll(".cn-bg-meteor");
        Assert.Equal(7, meteors.Count);
        Assert.All(meteors, meteor => Assert.Equal(1, meteor.QuerySelectorAll(".cn-bg-meteor-tail").Length));

        var style = meteors[0].GetAttribute("style");
        Assert.Contains("--angle: -215deg", style);
        Assert.Contains("left:", style);
        Assert.Contains("animation-delay:", style);
        Assert.Contains("animation-duration:", style);
        Assert.Equal("meteors", cut.Find("[data-slot='background-pattern']").GetAttribute("data-pattern"));
    }

    [Fact]
    public void BackgroundPattern_MeteorTimingsAreDeterministicAndInRange()
    {
        var first = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.Meteors)
            .Add(pattern => pattern.MeteorCount, 5));
        var second = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.Meteors)
            .Add(pattern => pattern.MeteorCount, 5));

        var firstStyles = first.FindAll(".cn-bg-meteor").Select(meteor => meteor.GetAttribute("style")).ToArray();
        var secondStyles = second.FindAll(".cn-bg-meteor").Select(meteor => meteor.GetAttribute("style")).ToArray();
        Assert.Equal(firstStyles, secondStyles);

        for (var index = 0; index < 5; index++)
        {
            var fraction = BackgroundPattern.Fraction(index, 1);
            Assert.InRange(fraction, 0d, 1d);
            Assert.Equal(fraction, BackgroundPattern.Fraction(index, 1));
        }

        Assert.NotEqual(BackgroundPattern.Fraction(2, 1), BackgroundPattern.Fraction(2, 2));
    }

    [Fact]
    public void BackgroundPattern_MeteorCountIsClamped()
    {
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.Meteors)
            .Add(pattern => pattern.MeteorCount, 500));
        Assert.Equal(200, cut.Instance.EffectiveMeteorCount);
        Assert.Equal(200, cut.FindAll(".cn-bg-meteor").Count);

        var none = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.Meteors)
            .Add(pattern => pattern.MeteorCount, -3));
        Assert.Empty(none.FindAll(".cn-bg-meteor"));
    }

    [Fact]
    public void BackgroundPattern_LinearGradientUsesTheGradientVariables()
    {
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.LinearGradient)
            .Add(pattern => pattern.Color, "#0ea5e9")
            .Add(pattern => pattern.GradientTo, "transparent")
            .Add(pattern => pattern.GradientAngle, 45));

        var root = cut.Find("[data-slot='background-pattern']");
        Assert.Equal("linear-gradient", root.GetAttribute("data-pattern"));
        Assert.Contains("--dp-bg-from: #0ea5e9", root.GetAttribute("style"));
        Assert.Contains("--dp-bg-to: transparent", root.GetAttribute("style"));
        Assert.Contains("--dp-bg-gradient-angle: 45deg", root.GetAttribute("style"));
        Assert.Contains("cn-bg-linear", cut.Find("[data-slot='background-pattern-gradient']").ClassName);
    }

    [Fact]
    public void BackgroundPattern_InteractiveGridRendersEverySquareAndBindsThePointerModule()
    {
        var module = SetupModule();
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.InteractiveGrid)
            .Add(pattern => pattern.Columns, 3)
            .Add(pattern => pattern.Rows, 2)
            .Add(pattern => pattern.Size, 10));

        var svg = cut.Find("svg[data-slot='background-pattern-interactive']");
        Assert.Equal("3", svg.GetAttribute("data-columns"));
        Assert.Equal("2", svg.GetAttribute("data-rows"));
        Assert.Equal("0 0 30 20", svg.GetAttribute("viewBox"));
        Assert.Equal(6, svg.QuerySelectorAll("[data-grid-index]").Length);
        Assert.Equal("0", svg.QuerySelectorAll("[data-grid-index]")[0].GetAttribute("data-grid-index"));
        Assert.Equal("1", svg.QuerySelectorAll("[data-grid-index]")[1].GetAttribute("data-grid-index"));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindInteractiveGrid"]));
    }

    [Fact]
    public async Task BackgroundPattern_InteractiveGridUnbindsWhenDisposed()
    {
        var module = SetupModule();
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.InteractiveGrid));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindInteractiveGrid"]));
        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindInteractiveGrid"]);
    }

    [Fact]
    public void BackgroundPattern_InteractiveGridClampsItsDimensions()
    {
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.PatternKind, BackgroundPatternKind.InteractiveGrid)
            .Add(pattern => pattern.Columns, 500)
            .Add(pattern => pattern.Rows, 0));

        Assert.Equal(64, cut.Instance.EffectiveColumns);
        Assert.Equal(1, cut.Instance.EffectiveRows);
        Assert.Equal(64, cut.FindAll("[data-grid-index]").Count);
    }

    [Fact]
    public void BackgroundPattern_RendersChildrenAboveThePattern()
    {
        var cut = RenderPattern(parameters => parameters.AddChildContent("<h2>Ship faster</h2>"));

        var content = cut.Find("[data-slot='background-pattern-content']");
        Assert.Contains("relative", content.ClassName);
        Assert.Contains("z-10", content.ClassName);
        Assert.NotNull(content.QuerySelector("h2"));
    }

    [Fact]
    public void BackgroundPattern_MergesClassAndForwardsAdditionalAttributes()
    {
        var cut = RenderPattern(parameters => parameters
            .Add(pattern => pattern.Class, "rounded-2xl border")
            .AddUnmatched("data-testid", "hero-pattern")
            .AddUnmatched("id", "hero"));

        var root = cut.Find("[data-slot='background-pattern']");
        Assert.Contains("cn-background-pattern", root.ClassName);
        Assert.Contains("rounded-2xl", root.ClassName);
        Assert.Equal("hero-pattern", root.GetAttribute("data-testid"));
        Assert.Equal("hero", root.Id);
    }

    [Fact]
    public void BackgroundPattern_EmitsKeyframesAndTheReducedMotionFallback()
    {
        var cut = RenderPattern();

        Assert.Contains("@keyframes cn-bg-pan", cut.Markup);
        Assert.Contains("@keyframes cn-bg-retro", cut.Markup);
        Assert.Contains("@keyframes cn-bg-meteor", cut.Markup);
        Assert.Contains("@media (prefers-reduced-motion: reduce)", cut.Markup);
    }
}
