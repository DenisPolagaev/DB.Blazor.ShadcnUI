using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins Kibo's <c>ContributionGraph</c> contract: the 53-week grid, the shade derivation, the
/// labels, the total, the hover/focus readout and the color ramps. The component is pure markup,
/// so no JS interop is involved.
/// </summary>
public class ContributionGraphTests : BunitContext
{
    private static readonly DateOnly Start = new(2026, 1, 1);
    private static readonly DateOnly End = new(2026, 1, 7);

    private static IReadOnlyList<ContributionDay> SampleDays() =>
    [
        new(new DateOnly(2026, 1, 1), 0),
        new(new DateOnly(2026, 1, 2), 1),
        new(new DateOnly(2026, 1, 3), 2),
        new(new DateOnly(2026, 1, 4), 4),
        new(new DateOnly(2026, 1, 5), 8),
    ];

    private IRenderedComponent<ContributionGraph> RenderGraph(
        Action<ComponentParameterCollectionBuilder<ContributionGraph>>? configure = null,
        IReadOnlyList<ContributionDay>? days = null,
        bool explicitRange = true)
    {
        return Render<ContributionGraph>(parameters =>
        {
            parameters.Add(graph => graph.Days, days ?? SampleDays());
            if (explicitRange)
            {
                parameters.Add(graph => graph.StartDate, Start);
                parameters.Add(graph => graph.EndDate, End);
            }

            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void ContributionGraph_DefaultsToFiftyThreeWeeks()
    {
        var cut = RenderGraph(explicitRange: false, days: [new ContributionDay(new DateOnly(2026, 3, 15), 3)]);

        var blocks = cut.FindAll("[data-slot='contribution-graph-block']");
        Assert.Equal(53 * 7, blocks.Count);
        Assert.Equal(DayOfWeek.Sunday, cut.Instance.RangeStart.DayOfWeek);
        Assert.Equal(DayOfWeek.Saturday, cut.Instance.RangeEnd.DayOfWeek);
        Assert.Equal(53, (cut.Instance.RangeEnd.DayNumber - cut.Instance.RangeStart.DayNumber) / 7 + 1);
    }

    [Fact]
    public void ContributionGraph_SnapsAnExplicitRangeToWholeWeeks()
    {
        var cut = RenderGraph(explicitRange: false, configure: parameters =>
        {
            parameters.Add(graph => graph.StartDate, new DateOnly(2026, 1, 1));
            parameters.Add(graph => graph.EndDate, new DateOnly(2026, 1, 31));
        }, days: []);

        var blocks = cut.FindAll("[data-slot='contribution-graph-block']");
        Assert.Equal(5 * 7, blocks.Count);
        Assert.Equal("2025-12-28", blocks[0].GetAttribute("data-date"));
        Assert.Equal("2026-01-31", blocks[^1].GetAttribute("data-date"));
    }

    [Fact]
    public void ContributionGraph_DerivesTheShadeFromTheBusiestDay()
    {
        var cut = RenderGraph();

        Assert.Equal("0", Block(cut, "2026-01-01").GetAttribute("data-level"));
        Assert.Equal("1", Block(cut, "2026-01-02").GetAttribute("data-level"));
        Assert.Equal("2", Block(cut, "2026-01-04").GetAttribute("data-level"));
        Assert.Equal("4", Block(cut, "2026-01-05").GetAttribute("data-level"));
    }

    [Fact]
    public void ContributionGraph_RefreshesWhenTheSameDaysListIsMutated()
    {
        var days = SampleDays().ToList();
        var cut = RenderGraph(days: days);

        days[^1] = days[^1] with { Count = 16 };
        cut.Render(parameters => parameters.Add(graph => graph.Days, days));

        Assert.Equal("16", Block(cut, "2026-01-05").GetAttribute("data-count"));
        Assert.Equal(23, cut.Instance.TotalCount);
    }

    [Fact]
    public void ContributionGraph_PrefersAnExplicitLevelAndClampsIt()
    {
        var cut = RenderGraph(days:
        [
            new ContributionDay(new DateOnly(2026, 1, 1), 1, Level: 3),
            new ContributionDay(new DateOnly(2026, 1, 2), 1, Level: 99),
        ]);

        Assert.Equal("3", Block(cut, "2026-01-01").GetAttribute("data-level"));
        Assert.Equal("4", Block(cut, "2026-01-02").GetAttribute("data-level"));
    }

    [Fact]
    public void ContributionGraph_LevelsOverrideMaxLevel()
    {
        var cut = RenderGraph(configure: parameters => parameters.Add(graph => graph.Levels, 3));

        Assert.Equal(3, cut.Instance.EffectiveLevels);
        Assert.Equal(3, cut.FindAll("[data-slot='contribution-graph-legend-block']").Count);
        Assert.Equal("2", Block(cut, "2026-01-05").GetAttribute("data-level"));
    }

    [Fact]
    public void ContributionGraph_ShowsMonthAndWeekdayLabels()
    {
        var cut = RenderGraph(explicitRange: false, configure: parameters =>
        {
            parameters.Add(graph => graph.StartDate, new DateOnly(2026, 1, 1));
            parameters.Add(graph => graph.EndDate, new DateOnly(2026, 3, 31));
        });

        Assert.NotNull(cut.Find("[data-slot='contribution-graph-months']"));
        Assert.Contains("Jan", cut.Markup);
        Assert.Contains("Feb", cut.Markup);
        Assert.Contains("Mar", cut.Markup);
        Assert.Contains(">Mon<", cut.Markup);
        Assert.Contains(">Wed<", cut.Markup);
        Assert.Contains(">Fri<", cut.Markup);

        var plain = RenderGraph(configure: parameters =>
        {
            parameters.Add(graph => graph.ShowMonthLabels, false);
            parameters.Add(graph => graph.ShowWeekdayLabels, false);
        });
        Assert.Empty(plain.FindAll("[data-slot='contribution-graph-months']"));
        Assert.DoesNotContain(">Mon<", plain.Markup);
    }

    [Fact]
    public void ContributionGraph_RendersTheTotalForTheRange()
    {
        var cut = RenderGraph();
        var total = cut.Find("[data-slot='contribution-graph-total']");

        Assert.Equal(15, cut.Instance.TotalCount);
        Assert.Contains("15 activities in 2026", total.TextContent);
    }

    [Fact]
    public void ContributionGraph_HidesTheTotalAndTheLegend()
    {
        var cut = RenderGraph(configure: parameters =>
        {
            parameters.Add(graph => graph.ShowTotal, false);
            parameters.Add(graph => graph.ShowLegend, false);
        });

        Assert.Empty(cut.FindAll("[data-slot='contribution-graph-total']"));
        Assert.Empty(cut.FindAll("[data-slot='contribution-graph-legend']"));
    }

    [Fact]
    public void ContributionGraph_HoverShowsTheDayReadout()
    {
        var cut = RenderGraph();
        var block = Block(cut, "2026-01-05");

        Assert.Contains("Hover or focus a day for details", cut.Find("[data-slot='contribution-graph-tooltip']").TextContent);

        block.TriggerEvent("onmouseenter", new MouseEventArgs());

        var readout = cut.Find("[data-slot='contribution-graph-tooltip']");
        Assert.Contains("Jan 5, 2026", readout.TextContent);
        Assert.Contains("8 contributions", readout.TextContent);
        Assert.Equal(readout.TextContent.Trim(), block.GetAttribute("title"));

        block.TriggerEvent("onmouseleave", new MouseEventArgs());
        Assert.Contains("Hover or focus a day", cut.Markup);
    }

    [Fact]
    public void ContributionGraph_FocusShowsTheSameReadout()
    {
        var cut = RenderGraph();
        var block = Block(cut, "2026-01-02");

        block.TriggerEvent("onfocus", new FocusEventArgs());
        Assert.Contains("1 contribution", cut.Find("[data-slot='contribution-graph-tooltip']").TextContent);

        block.TriggerEvent("onblur", new FocusEventArgs());
        Assert.Contains("Hover or focus a day", cut.Markup);
    }

    [Fact]
    public void ContributionGraph_UsesTheRequestedColorRamp()
    {
        var green = RenderGraph(configure: parameters => parameters.Add(graph => graph.ColorScheme, ContributionColorScheme.Green));
        Assert.Contains("#216e39", Block(green, "2026-01-05").GetAttribute("style"));

        var muted = RenderGraph();
        Assert.Contains("var(--muted-foreground)", Block(muted, "2026-01-05").GetAttribute("style"));
        Assert.Contains("opacity:0.8", Block(muted, "2026-01-05").GetAttribute("style"));
    }

    [Fact]
    public void ContributionGraph_WeekStartShiftsTheFirstColumn()
    {
        var sunday = RenderGraph();
        var monday = RenderGraph(configure: parameters => parameters.Add(graph => graph.WeekStart, DayOfWeek.Monday));

        Assert.Equal("2025-12-28", sunday.FindAll("[data-slot='contribution-graph-block']")[0].GetAttribute("data-date"));
        Assert.Equal("2025-12-29", monday.FindAll("[data-slot='contribution-graph-block']")[0].GetAttribute("data-date"));
        Assert.Equal("monday", monday.Find("[data-slot='contribution-graph']").GetAttribute("data-week-start"));
    }

    [Fact]
    public void ContributionGraph_BlockSizeAndMarginReachTheGridStyle()
    {
        var cut = RenderGraph(configure: parameters =>
        {
            parameters.Add(graph => graph.BlockSize, 10);
            parameters.Add(graph => graph.BlockMargin, 2);
        });

        var style = cut.Find("[data-slot='contribution-graph-grid']").GetAttribute("style");
        Assert.Contains("grid-template-rows:repeat(7,10px)", style);
        Assert.Contains("grid-auto-columns:10px", style);
        Assert.Contains("gap:2px", style);
    }

    [Fact]
    public void ContributionGraph_ExposesTheAriaLabelAndBlockLabels()
    {
        var cut = RenderGraph(configure: parameters => parameters.Add(graph => graph.AriaLabel, "Commits in 2026"));
        var root = cut.Find("[data-slot='contribution-graph']");
        var block = Block(cut, "2026-01-05");

        Assert.Equal("Commits in 2026", root.GetAttribute("aria-label"));
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("0", block.GetAttribute("tabindex"));
        Assert.Equal("listitem", block.GetAttribute("role"));
        Assert.Equal("Jan 5, 2026: 8 contributions", block.GetAttribute("aria-label"));
    }

    [Fact]
    public void ContributionGraph_MarksDaysOutsideAnExplicitRange()
    {
        var cut = RenderGraph();
        var leading = cut.FindAll("[data-slot='contribution-graph-block']")[0];

        Assert.Equal("2025-12-28", leading.GetAttribute("data-date"));
        Assert.Equal("false", leading.GetAttribute("data-in-range"));
        Assert.Equal("true", Block(cut, "2026-01-01").GetAttribute("data-in-range"));
    }

    [Fact]
    public void ContributionGraph_TooltipFalseRemovesTheReadoutAndTitles()
    {
        var cut = RenderGraph(configure: parameters => parameters.Add(graph => graph.Tooltip, false));

        Assert.Empty(cut.FindAll("[data-slot='contribution-graph-tooltip']"));
        Assert.Null(Block(cut, "2026-01-05").GetAttribute("title"));
        Assert.Equal("Jan 5, 2026: 8 contributions", Block(cut, "2026-01-05").GetAttribute("aria-label"));
    }

    [Fact]
    public void ContributionGraph_EmptyDaysStillRendersTheGrid()
    {
        var cut = RenderGraph(explicitRange: false, days: []);

        Assert.Equal(53 * 7, cut.FindAll("[data-slot='contribution-graph-block']").Count);
        Assert.Contains("0 activities in", cut.Find("[data-slot='contribution-graph-total']").TextContent);
    }

    [Fact]
    public void ContributionGraph_LegendMatchesTheLevels()
    {
        var cut = RenderGraph();
        var legend = cut.FindAll("[data-slot='contribution-graph-legend-block']");

        Assert.Equal(5, legend.Count);
        Assert.Equal("0", legend[0].GetAttribute("data-level"));
        Assert.Equal("4", legend[^1].GetAttribute("data-level"));
        Assert.Contains("Less", cut.Markup);
        Assert.Contains("More", cut.Markup);
        Assert.Contains("graph-reveal", cut.Markup);
    }

    private static AngleSharp.Dom.IElement Block(IRenderedComponent<ContributionGraph> cut, string date) =>
        cut.Find($"[data-slot='contribution-graph-block'][data-date='{date}']");
}
