using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>RelativeTime</c> contract: the semantic <c>&lt;time&gt;</c> element, the ISO
/// <c>datetime</c> and absolute tooltip, the just-now/second/minute/hour/day/week/month/year
/// thresholds, past and future phrasing, the long/short/narrow styles, culture-aware formatting,
/// the fixed-<c>Now</c> test hook and the single auto-update timer.
/// </summary>
public class RelativeTimeTests : BunitContext
{
    private static readonly DateTimeOffset Noon =
        new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    public RelativeTimeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<RelativeTime> RenderRelative(
        Action<ComponentParameterCollectionBuilder<RelativeTime>>? configure = null) =>
        Render<RelativeTime>(parameters => configure?.Invoke(parameters));

    private static string Text(IRenderedComponent<RelativeTime> cut) =>
        cut.Find("[data-slot='relative-time']").TextContent.Trim();

    [Fact]
    public void RelativeTime_RendersSemanticTimeWithIsoValueAndAbsoluteTooltip()
    {
        var value = Noon.AddMinutes(-3);
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Now, Noon)
            .Add(p => p.Culture, CultureInfo.InvariantCulture)
            .Add(p => p.TooltipFormat, "O"));

        var time = cut.Find("time[data-slot='relative-time']");
        Assert.Contains("cn-relative-time", time.ClassName);
        Assert.Equal("3 minutes ago", time.TextContent.Trim());
        Assert.Equal(value.ToString("O", CultureInfo.InvariantCulture), time.GetAttribute("datetime"));
        Assert.Equal(value.ToString("O", CultureInfo.InvariantCulture), time.GetAttribute("title"));
    }

    [Fact]
    public void RelativeTime_JustNowCoversFiveSecondsInBothDirections()
    {
        var past = RenderRelative(parameters => parameters
            .Add(p => p.Value, Noon.AddSeconds(-4))
            .Add(p => p.Now, Noon));

        Assert.Equal("just now", Text(past));

        var future = RenderRelative(parameters => parameters
            .Add(p => p.Value, Noon.AddSeconds(4))
            .Add(p => p.Now, Noon));

        Assert.Equal("just now", Text(future));
    }

    [Theory]
    [InlineData(30, 0, 0, 0, "30 seconds ago")]
    [InlineData(60, 0, 0, 0, "1 minute ago")]
    [InlineData(90, 0, 0, 0, "1 minute ago")]
    [InlineData(0, 2, 0, 0, "2 hours ago")]
    [InlineData(0, 0, 2, 0, "2 days ago")]
    [InlineData(0, 0, 14, 0, "2 weeks ago")]
    [InlineData(0, 0, 60, 0, "2 months ago")]
    [InlineData(0, 0, 730, 0, "2 years ago")]
    public void RelativeTime_SelectsTheLargestWholeUnit(
        int seconds, int hours, int days, int years, string expected)
    {
        var value = Noon
            .AddSeconds(-seconds)
            .AddHours(-hours)
            .AddDays(-days)
            .AddYears(-years);

        Assert.Equal(expected, RelativeTime.Format(value, Noon, RelativeTimeStyle.Long, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void RelativeTime_UsesSingularUnitsForOne()
    {
        Assert.Equal("1 minute ago", RelativeTime.Format(Noon.AddMinutes(-1), Noon, culture: CultureInfo.InvariantCulture));
        Assert.Equal("1 hour ago", RelativeTime.Format(Noon.AddHours(-1), Noon, culture: CultureInfo.InvariantCulture));
        Assert.Equal("1 day ago", RelativeTime.Format(Noon.AddDays(-1), Noon, culture: CultureInfo.InvariantCulture));
        Assert.Equal("1 week ago", RelativeTime.Format(Noon.AddDays(-7), Noon, culture: CultureInfo.InvariantCulture));
        Assert.Equal("1 month ago", RelativeTime.Format(Noon.AddDays(-30), Noon, culture: CultureInfo.InvariantCulture));
        Assert.Equal("1 year ago", RelativeTime.Format(Noon.AddDays(-365), Noon, culture: CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(RelativeTimeStyle.Long, "3 minutes ago", "in 3 minutes")]
    [InlineData(RelativeTimeStyle.Short, "3 min. ago", "in 3 min.")]
    [InlineData(RelativeTimeStyle.Narrow, "3m ago", "in 3m")]
    public void RelativeTime_AppliesTheRequestedStyleToPastAndFuture(
        RelativeTimeStyle style, string past, string future)
    {
        Assert.Equal(past, RelativeTime.Format(Noon.AddMinutes(-3), Noon, style, CultureInfo.InvariantCulture));
        Assert.Equal(future, RelativeTime.Format(Noon.AddMinutes(3), Noon, style, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(30, 0, "30s ago")]
    [InlineData(0, 2, "2h ago")]
    [InlineData(0, 48, "2d ago")]
    [InlineData(0, 336, "2w ago")]
    [InlineData(0, 1440, "2mo ago")]
    [InlineData(0, 17520, "2y ago")]
    public void RelativeTime_NarrowStyleUsesCompactSuffixes(int seconds, int hours, string expected)
    {
        var value = Noon.AddSeconds(-seconds).AddHours(-hours);

        Assert.Equal(expected, RelativeTime.Format(value, Noon, RelativeTimeStyle.Narrow, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void RelativeTime_RendersFuturePhrasesThroughTheComponent()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, Noon.AddHours(2))
            .Add(p => p.Now, Noon)
            .Add(p => p.TimeStyle, RelativeTimeStyle.Short)
            .Add(p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("in 2 hr.", Text(cut));
    }

    [Fact]
    public void RelativeTime_FormatsTheTooltipWithTheRequestedCulture()
    {
        var value = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Now, value)
            .Add(p => p.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .Add(p => p.TooltipFormat, "d"));

        Assert.Equal("30.11.2026", cut.Find("[data-slot='relative-time']").GetAttribute("title"));
        Assert.Equal("just now", Text(cut));
    }

    [Fact]
    public void RelativeTime_HidesTheTooltipWhenDisabled()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, Noon.AddMinutes(-1))
            .Add(p => p.Now, Noon)
            .Add(p => p.ShowTooltip, false));

        Assert.Null(cut.Find("[data-slot='relative-time']").GetAttribute("title"));
    }

    [Fact]
    public void RelativeTime_AcceptsACustomTooltipFormat()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, Noon)
            .Add(p => p.Now, Noon)
            .Add(p => p.Culture, CultureInfo.InvariantCulture)
            .Add(p => p.TooltipFormat, "yyyy-MM-dd HH:mm"));

        Assert.Equal("2026-11-30 12:00", cut.Find("[data-slot='relative-time']").GetAttribute("title"));
    }

    [Fact]
    public void RelativeTime_RendersTheAriaLabel()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, Noon.AddMinutes(-2))
            .Add(p => p.Now, Noon)
            .Add(p => p.AriaLabel, "Posted 2 minutes ago"));

        Assert.Equal("Posted 2 minutes ago", cut.Find("[data-slot='relative-time']").GetAttribute("aria-label"));
    }

    [Fact]
    public void RelativeTime_RendersAnEmptyTimeWithoutAValue()
    {
        var cut = RenderRelative(parameters => parameters.Add(p => p.AriaLabel, "No timestamp"));

        var time = cut.Find("[data-slot='relative-time']");
        Assert.Equal(string.Empty, time.TextContent);
        Assert.Null(time.GetAttribute("datetime"));
        Assert.Null(time.GetAttribute("title"));
        Assert.Equal("No timestamp", time.GetAttribute("aria-label"));
    }

    [Fact]
    public void RelativeTime_UsesTheFixedNowInsteadOfTheWallClock()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, Noon.AddMinutes(-10))
            .Add(p => p.Now, Noon)
            .Add(p => p.UpdateInterval, TimeSpan.FromMilliseconds(10)));

        Assert.Equal("10 minutes ago", Text(cut));
    }

    [Fact]
    public void RelativeTime_TicksWhenUpdateAutomaticallyIsOn()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, DateTimeOffset.UtcNow.AddSeconds(-6))
            .Add(p => p.UpdateInterval, TimeSpan.FromMilliseconds(100)));

        var initial = Text(cut);
        Assert.Contains("seconds ago", initial);

        cut.WaitForAssertion(
            () => Assert.NotEqual(initial, Text(cut)),
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task RelativeTime_DoesNotTickWhenUpdateAutomaticallyIsOff()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, DateTimeOffset.UtcNow.AddSeconds(-6.9))
            .Add(p => p.UpdateAutomatically, false)
            .Add(p => p.UpdateInterval, TimeSpan.FromMilliseconds(10)));

        var initial = Text(cut);
        await Task.Delay(500, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(initial, Text(cut));
    }

    [Fact]
    public async Task RelativeTime_StopsItsTimerWhenDisposed()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, DateTimeOffset.UtcNow.AddSeconds(-6.9))
            .Add(p => p.UpdateInterval, TimeSpan.FromMilliseconds(10)));

        var initial = Text(cut);
        await cut.Instance.DisposeAsync();
        await Task.Delay(500, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(initial, Text(cut));
    }

    [Fact]
    public void RelativeTime_ForwardsAdditionalAttributesAndMergesClass()
    {
        var cut = RenderRelative(parameters => parameters
            .Add(p => p.Value, Noon.AddMinutes(-1))
            .Add(p => p.Now, Noon)
            .Add(p => p.Class, "text-sm")
            .AddUnmatched("data-testid", "stamp"));

        var time = cut.Find("[data-slot='relative-time']");
        Assert.Contains("cn-relative-time", time.ClassName);
        Assert.Contains("text-sm", time.ClassName);
        Assert.Equal("stamp", time.GetAttribute("data-testid"));
    }
}
