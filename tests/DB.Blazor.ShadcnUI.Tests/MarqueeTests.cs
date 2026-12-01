using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Marquee"/> contract: the four upstream tracks, the vertical/reverse/
/// pause-on-hover toggles, the duration and gap CSS variables, the fade mask, item versus child
/// content, RTL handling, duplicate-track accessibility, reduced motion and class merging.
/// </summary>
public class MarqueeTests : BunitContext
{
    private IRenderedComponent<Marquee> RenderMarquee(
        Action<ComponentParameterCollectionBuilder<Marquee>>? configure = null) =>
        Render<Marquee>(parameters =>
        {
            parameters.AddChildContent("<span>card</span>");
            configure?.Invoke(parameters);
        });

    private static IReadOnlyList<RenderFragment> Fragments(params string[] values) =>
        values.Select(value => (RenderFragment)(builder => builder.AddMarkupContent(0, value))).ToArray();

    [Fact]
    public void Marquee_RendersTheUpstreamRootAndFourTracksByDefault()
    {
        var cut = RenderMarquee();

        var root = cut.Find("[data-slot='marquee']");
        Assert.Contains("cn-marquee", root.ClassName);
        Assert.Contains("flex", root.ClassName);
        Assert.Contains("overflow-hidden", root.ClassName);
        Assert.Contains("p-2", root.ClassName);
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("false", root.GetAttribute("data-reverse"));
        Assert.Equal("false", root.GetAttribute("data-pause-on-hover"));

        var tracks = cut.FindAll("[data-slot='marquee-track']");
        Assert.Equal(4, tracks.Count);
        Assert.All(tracks, track => Assert.Contains("cn-marquee-track", track.ClassName));
        Assert.All(tracks, track => Assert.Contains("shrink-0", track.ClassName));
        Assert.All(tracks, track => Assert.Contains("justify-around", track.ClassName));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(99, 50)]
    public void Marquee_ClampsTheRepeatCount(int repeat, int expected)
    {
        var cut = RenderMarquee(parameters => parameters.Add(marquee => marquee.Repeat, repeat));

        Assert.Equal(expected, cut.FindAll("[data-slot='marquee-track']").Count);
        Assert.Equal(expected, cut.Instance.EffectiveRepeat);
    }

    [Fact]
    public void Marquee_VerticalSwitchesTheOrientationAndTrackClasses()
    {
        var cut = RenderMarquee(parameters => parameters.Add(marquee => marquee.Vertical, true));

        var root = cut.Find("[data-slot='marquee']");
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.Contains("flex-col", root.ClassName);

        var track = cut.Find("[data-slot='marquee-track']");
        Assert.Contains("flex-col", track.ClassName);
        Assert.Contains("cn-marquee[data-orientation=\"vertical\"]", cut.Markup);
        Assert.Contains("@keyframes cn-marquee-vertical", cut.Markup);
    }

    [Fact]
    public void Marquee_ReverseAndPauseOnHoverExposeDataAttributesAndRules()
    {
        var cut = RenderMarquee(parameters => parameters
            .Add(marquee => marquee.Reverse, true)
            .Add(marquee => marquee.PauseOnHover, true));

        var root = cut.Find("[data-slot='marquee']");
        Assert.Equal("true", root.GetAttribute("data-reverse"));
        Assert.Equal("true", root.GetAttribute("data-pause-on-hover"));
        Assert.Contains("animation-direction: reverse", cut.Markup);
        Assert.Contains("animation-play-state: paused", cut.Markup);
    }

    [Fact]
    public void Marquee_SetsTheDurationVariableAndFallsBackWhenNonPositive()
    {
        var cut = RenderMarquee(parameters => parameters.Add(marquee => marquee.Duration, TimeSpan.FromSeconds(12.5)));
        Assert.Contains("--dp-marquee-duration: 12.5s", cut.Find("[data-slot='marquee']").GetAttribute("style"));

        var fallback = RenderMarquee(parameters => parameters.Add(marquee => marquee.Duration, TimeSpan.Zero));
        Assert.Contains("--dp-marquee-duration: 40s", fallback.Find("[data-slot='marquee']").GetAttribute("style"));
        Assert.Equal(TimeSpan.FromSeconds(40), fallback.Instance.EffectiveDuration);
    }

    [Fact]
    public void Marquee_SetsTheGapVariableAndTheKeyframesUseIt()
    {
        var cut = RenderMarquee(parameters => parameters.Add(marquee => marquee.Gap, "2rem"));

        var root = cut.Find("[data-slot='marquee']");
        Assert.Contains("--dp-marquee-gap: 2rem", root.GetAttribute("style"));
        Assert.Contains("translateX(calc(-100% - var(--dp-marquee-gap, 1rem)))", cut.Markup);
        Assert.Contains("translateY(calc(-100% - var(--dp-marquee-gap, 1rem)))", cut.Markup);
    }

    [Fact]
    public void Marquee_FadeAddsAHorizontalMaskWithTheConfiguredSize()
    {
        var cut = RenderMarquee(parameters => parameters
            .Add(marquee => marquee.Fade, true)
            .Add(marquee => marquee.FadeSize, "20%"));

        var style = cut.Find("[data-slot='marquee']").GetAttribute("style");
        Assert.Contains("mask-image: linear-gradient(to right", style);
        Assert.Contains("#000 20%", style);
        Assert.Contains("calc(100% - 20%)", style);
        Assert.Contains("-webkit-mask-image", style);
    }

    [Fact]
    public void Marquee_VerticalFadeMasksTheBlockAxis()
    {
        var cut = RenderMarquee(parameters => parameters
            .Add(marquee => marquee.Fade, true)
            .Add(marquee => marquee.Vertical, true));

        Assert.Contains("linear-gradient(to bottom", cut.Find("[data-slot='marquee']").GetAttribute("style"));
    }

    [Fact]
    public void Marquee_OmitsTheMaskWhenFadeIsOff()
    {
        var cut = RenderMarquee();

        Assert.DoesNotContain("mask-image", cut.Find("[data-slot='marquee']").GetAttribute("style"));
        Assert.Null(cut.Instance.FadeMask);
    }

    [Fact]
    public void Marquee_ALabelledMarqueeBecomesARegion()
    {
        var cut = RenderMarquee(parameters => parameters.Add(marquee => marquee.AriaLabel, "Featured customers"));

        var root = cut.Find("[data-slot='marquee']");
        Assert.Equal("region", root.GetAttribute("role"));
        Assert.Equal("Featured customers", root.GetAttribute("aria-label"));

        var unlabelled = RenderMarquee();
        Assert.Null(unlabelled.Find("[data-slot='marquee']").GetAttribute("role"));
        Assert.Null(unlabelled.Find("[data-slot='marquee']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Marquee_ItemsTakePrecedenceOverChildContentAndRepeatPerTrack()
    {
        var cut = RenderMarquee(parameters => parameters
            .Add(marquee => marquee.Repeat, 2)
            .Add(marquee => marquee.Items, Fragments("<i>one</i>", "<i>two</i>")));

        var tracks = cut.FindAll("[data-slot='marquee-track']");
        Assert.Equal(2, tracks.Count);
        Assert.All(tracks, track =>
        {
            Assert.Equal(2, track.QuerySelectorAll("i").Length);
            Assert.DoesNotContain("card", track.TextContent);
        });
        Assert.Equal("one", tracks[0].QuerySelectorAll("i")[0].TextContent);
    }

    [Fact]
    public void Marquee_ChildContentIsCopiedIntoEveryTrack()
    {
        var cut = RenderMarquee(parameters => parameters.Add(marquee => marquee.Repeat, 3));

        var tracks = cut.FindAll("[data-slot='marquee-track']");
        Assert.Equal(3, tracks.Count);
        Assert.All(tracks, track => Assert.Equal("card", track.TextContent));
    }

    [Fact]
    public void Marquee_DuplicateTracksAreHiddenAndInert()
    {
        var cut = RenderMarquee();

        var tracks = cut.FindAll("[data-slot='marquee-track']");
        Assert.Null(tracks[0].GetAttribute("aria-hidden"));
        Assert.False(tracks[0].HasAttribute("inert"));
        for (var index = 1; index < tracks.Count; index++)
        {
            Assert.Equal("true", tracks[index].GetAttribute("aria-hidden"));
            Assert.True(tracks[index].HasAttribute("inert"));
        }
    }

    [Fact]
    public void Marquee_RightToLeftUsesDirAndTheRtlKeyframes()
    {
        var cut = RenderMarquee(parameters => parameters.Add(marquee => marquee.RightToLeft, true));

        Assert.Equal("rtl", cut.Find("[data-slot='marquee']").GetAttribute("dir"));
        Assert.Contains("@keyframes cn-marquee-rtl", cut.Markup);
        Assert.Contains("translateX(calc(100% + var(--dp-marquee-gap, 1rem)))", cut.Markup);
    }

    [Fact]
    public void Marquee_InheritsTheDirectionFromADirectionProvider()
    {
        var cut = Render<DirectionProvider>(parameters => parameters
            .Add(provider => provider.Direction, ShadcnDirection.Rtl)
            .AddChildContent<Marquee>(marquee => marquee.AddChildContent("<span>card</span>")));

        var marquee = cut.FindComponent<Marquee>();
        Assert.True(marquee.Instance.IsRightToLeft);
        Assert.Equal("rtl", marquee.Find("[data-slot='marquee']").GetAttribute("dir"));
    }

    [Fact]
    public void Marquee_MergesClassAndForwardsAdditionalAttributes()
    {
        var cut = RenderMarquee(parameters => parameters
            .Add(marquee => marquee.Class, "max-w-md rounded-xl")
            .AddUnmatched("data-testid", "logos")
            .AddUnmatched("id", "logo-marquee"));

        var root = cut.Find("[data-slot='marquee']");
        Assert.Contains("cn-marquee", root.ClassName);
        Assert.Contains("max-w-md", root.ClassName);
        Assert.Contains("rounded-xl", root.ClassName);
        Assert.Equal("logos", root.GetAttribute("data-testid"));
        Assert.Equal("logo-marquee", root.Id);
    }

    [Fact]
    public void Marquee_EmitsReducedMotionFallback()
    {
        var cut = RenderMarquee();

        Assert.Contains("@media (prefers-reduced-motion: reduce)", cut.Markup);
        Assert.Contains("animation: none !important", cut.Markup);
    }

    [Fact]
    public void Marquee_WithoutContentStillRendersTracks()
    {
        var cut = Render<Marquee>(parameters => parameters.Add(marquee => marquee.Repeat, 2));

        var tracks = cut.FindAll("[data-slot='marquee-track']");
        Assert.Equal(2, tracks.Count);
        Assert.All(tracks, track => Assert.Equal(string.Empty, track.TextContent));
    }
}
