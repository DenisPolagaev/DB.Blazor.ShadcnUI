using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the text-graph contract: the glyph math, the frame markup, the a11y summary and the
/// document layouts. The graphs are pure markup, so no JS interop is involved.
/// </summary>
public class GraphTests : BunitContext
{
    public GraphTests()
    {
        JSInterop.SetupModule("./_content/DB.Blazor.ShadcnUI/dp-graph.js")
            .SetupVoid("scrollToEnd", _ => true);
    }

    [Fact]
    public void GlyphMathScalesToTheRamp()
    {
        Assert.Equal("▁", GraphGlyphs.At(0, 10, GraphGlyphs.Spark));
        Assert.Equal("█", GraphGlyphs.At(10, 10, GraphGlyphs.Spark));
        Assert.Equal("▅", GraphGlyphs.At(5, 10, GraphGlyphs.Spark));
        Assert.Equal("▁", GraphGlyphs.At(-4, 10, GraphGlyphs.Spark));
        Assert.Equal("▁", GraphGlyphs.At(4, 0, GraphGlyphs.Spark));
        Assert.Equal(0, GraphGlyphs.IntensityLevel(0, 10));
        Assert.Equal(4, GraphGlyphs.IntensityLevel(10, 10));
        Assert.Equal("█", GraphGlyphs.IntensityGlyph(4, GraphGlyphs.Shade));
    }

    [Fact]
    public void SparkRendersOneGlyphPerValueAndMarksTheLast()
    {
        var cut = Render<GraphSpark>(parameters => parameters
            .Add(component => component.Title, "Build minutes")
            .Add(component => component.Values, new double[] { 1, 2, 3, 4, 8 })
            .Add(component => component.Caption, "Last 5 runs"));

        Assert.Equal("Build minutes", cut.Find("figcaption").TextContent.Trim().Trim('[', ']', ' '));
        Assert.Equal("box", cut.Find("figure").GetAttribute("data-frame"));
        Assert.Equal(5, cut.FindAll("span.flex-none").Count);
        Assert.Contains("Last 5 runs", cut.Markup);
        Assert.Contains("text-graph-accent", cut.Markup);
        Assert.Contains("sr-only", cut.Markup);
        Assert.Contains("Sparkline with 5 points", cut.Markup);
    }

    [Fact]
    public void SparkAcceptsTheCompactTextForm()
    {
        var cut = Render<GraphSpark>(parameters => parameters.Add(component => component.ValuesText, "2 3 4"));
        Assert.Equal(3, cut.FindAll("span.flex-none").Count);
    }

    [Fact]
    public void HeatmapRendersACellPerColumnAndRow()
    {
        var cut = Render<GraphHeatmap>(parameters => parameters
            .Add(component => component.Title, "Requests")
            .Add(component => component.Columns, new[] { "Mon", "Tue", "Wed" })
            .Add(component => component.Rows, new[]
            {
                new GraphHeatmapRow("API", new double[] { 0, 4, 8 }),
                new GraphHeatmapRow("Web", new double[] { 2, 6, 10 }),
            }));

        Assert.Equal(2, cut.FindAll("li").Count);
        Assert.Equal(3, cut.Find("div[style*='grid-template-columns']").Children.Length - 1);
        Assert.Contains("Less", cut.Markup);
        Assert.Contains("More", cut.Markup);
        Assert.Contains("graph-reveal", cut.Markup);
    }

    [Fact]
    public void WaterfallAccumulatesTheRunningTotal()
    {
        var cut = Render<GraphWaterfall>(parameters => parameters
            .Add(component => component.Title, "MRR")
            .Add(component => component.Items, new[]
            {
                new GraphWaterfallItem("MRR", 48_000, Kind: GraphWaterfallKind.Start),
                new GraphWaterfallItem("New", 6_200),
                new GraphWaterfallItem("Refunds", -1_400),
                new GraphWaterfallItem("MRR", 52_800, Kind: GraphWaterfallKind.End),
            }));

        Assert.Equal(4, cut.FindAll("li").Count);
        Assert.Contains("+6,200", cut.Markup);
        Assert.Contains("−1,400", cut.Markup);
        Assert.Contains("graph-rule", cut.Markup);
    }

    [Fact]
    public void FunnelScalesToTheHeadAndPrintsPercentages()
    {
        var cut = Render<GraphFunnel>(parameters => parameters
            .Add(component => component.Steps, new[]
            {
                new GraphFunnelStep("Docs", 1000),
                new GraphFunnelStep("Signup", 250),
            })
            .Add(component => component.Ticks, 10));

        Assert.Contains("25%", cut.Markup);
        Assert.Equal(2, cut.FindAll("li").Count);
    }

    [Fact]
    public void WaffleFillsTheGridForAFractionAndAPercentString()
    {
        var fraction = Render<GraphWaffle>(parameters => parameters
            .Add(component => component.Value, 0.73)
            .Add(component => component.Cells, 10));
        Assert.Contains("73%", fraction.Markup);

        var percent = Render<GraphWaffle>(parameters => parameters
            .Add(component => component.ValueText, "86%")
            .Add(component => component.Cells, 10));
        Assert.Contains("86%", percent.Markup);
    }

    [Fact]
    public void UptimeParsesRunsAndComputesThePercentage()
    {
        var cut = Render<GraphUptime>(parameters => parameters
            .Add(component => component.DaysText, "ok*9 down*1")
            .Add(component => component.Columns, 5)
            .Add(component => component.From, "Jun 1")
            .Add(component => component.To, "Jun 10"));

        Assert.Contains("90%", cut.Markup);
        Assert.Contains("Jun 1", cut.Markup);
        Assert.Equal(10, cut.FindAll("span.flex-none").Count);
    }

    [Fact]
    public void DiffInfersTheSignAndPutsTheFooterUnderARule()
    {
        var cut = Render<GraphDiff>(parameters => parameters
            .Add(component => component.Rows, new[]
            {
                new GraphDiffRow("app", "+31 kb"),
                new GraphDiffRow("legacy", "−22 kb"),
            })
            .Add(component => component.Footer, new GraphDiffRow("total", "+9 kb")));

        Assert.Contains("+31 kb", cut.Markup);
        Assert.Contains("−22 kb", cut.Markup);
        Assert.Contains("graph-rule", cut.Markup);
        Assert.Equal(3, cut.FindAll("div.grid").Count);
    }

    [Fact]
    public void SlopeMarksUpAndDownRows()
    {
        var cut = Render<GraphSlope>(parameters => parameters
            .Add(component => component.FromLabel, "Before")
            .Add(component => component.ToLabel, "After")
            .Add(component => component.Items, new[]
            {
                new GraphSlopeItem("bundle.js", 142.4, 118.2),
                new GraphSlopeItem("vendor.js", 96.8, 121.5),
            }));

        Assert.Contains("Before", cut.Markup);
        Assert.Contains("After", cut.Markup);
        Assert.Contains("→", cut.Markup);
        Assert.Contains("text-graph-muted", cut.Markup);
    }

    [Fact]
    public void InvoiceRendersPartiesItemsAndTheAccentTotal()
    {
        var cut = Render<GraphInvoice>(parameters => parameters
            .Add(component => component.Title, "Invoice")
            .Add(component => component.From, new GraphInvoiceParty("Northwind", new[] { "Copenhagen" }))
            .Add(component => component.To, new GraphInvoiceParty("Acme"))
            .Add(component => component.Items, new[]
            {
                new GraphInvoiceItem("Design audit", "4,800", Qty: "1", Rate: "4,800"),
            })
            .Add(component => component.Totals, new[]
            {
                new GraphInvoiceTotal("Total due", "4,800", Accent: true),
            }));

        Assert.Contains("Northwind", cut.Markup);
        Assert.Contains("Bill to", cut.Markup);
        Assert.Contains("Qty", cut.Markup);
        Assert.Contains("text-graph-accent", cut.Markup);
        Assert.Contains("Total due", cut.Markup);
    }

    [Fact]
    public void BarsComparesTwoMiniCharts()
    {
        var cut = Render<GraphBars>(parameters => parameters
            .Add(component => component.From, new GraphSeries("before", new double[] { 1, 2, 3 }))
            .Add(component => component.To, new GraphSeries("after", new double[] { 2, 3, 4 }))
            .Add(component => component.Processor, "v2 → v3"));

        Assert.Contains("before", cut.Markup);
        Assert.Contains("after", cut.Markup);
        Assert.Contains("v2 → v3", cut.Markup);
        Assert.Contains("▶", cut.Markup);
    }

    [Fact]
    public void StackPaintsSegmentsAndLegend()
    {
        var cut = Render<GraphStack>(parameters => parameters
            .Add(component => component.Rows, new[]
            {
                new GraphStackRow("npm", new[] { new GraphStackSegment("js", 60), new GraphStackSegment("css", 40) }),
            })
            .Add(component => component.Accent, "js")
            .Add(component => component.Ticks, 10));

        Assert.Equal(10, cut.FindAll("span.min-w-0.flex-1").Count);
        Assert.Contains("js", cut.Markup);
        Assert.Contains("css", cut.Markup);
    }

    [Fact]
    public void CompareDrawsFlagsAndValues()
    {
        var cut = Render<GraphCompare>(parameters => parameters
            .Add(component => component.Columns, new[] { "Solo", "Studio" })
            .Add(component => component.Rows, new[]
            {
                new GraphCompareRow("Registry", new GraphCompareCell[] { true, false }),
                new GraphCompareRow("Seats", new GraphCompareCell[] { "1", "5" }),
            }));

        Assert.Contains("✓", cut.Markup);
        Assert.Contains("–", cut.Markup);
        Assert.Contains("Solo", cut.Markup);
    }

    [Fact]
    public void MatrixFormatsNumbersAndAddsRules()
    {
        var cut = Render<GraphMatrix>(parameters => parameters
            .Add(component => component.Columns, new[] { "Mon", "Tue" })
            .Add(component => component.Rows, new[]
            {
                new GraphMatrixRow("Docs", new GraphMatrixCell[] { 4100, 5.5 }),
            }));

        Assert.Contains("4,100", cut.Markup);
        Assert.Contains("5.5", cut.Markup);
        Assert.Contains("graph-rule-y", cut.Markup);
    }

    [Fact]
    public void PlotRendersACharacterGrid()
    {
        var cut = Render<GraphPlot>(parameters => parameters
            .Add(component => component.Values, new double[] { 1, 3, 2 })
            .Add(component => component.Height, 4));

        Assert.Contains("area plot", cut.Markup);
        Assert.Contains("3 points", cut.Markup);
    }

    [Fact]
    public void CheckCountsNestedTasks()
    {
        var cut = Render<GraphCheck>(parameters => parameters
            .Add(component => component.Items, new[]
            {
                new GraphCheckItem("a", Done: true),
                new GraphCheckItem("b", Items: [new GraphCheckItem("c")]),
            }));

        Assert.Contains("[x]", cut.Markup);
        Assert.Contains("[ ]", cut.Markup);
        Assert.Contains("1 of 3 done", cut.Markup);
    }

    [Fact]
    public void ActivityBuildsWeeksFromDates()
    {
        var start = new DateOnly(2026, 2, 23);
        var days = Enumerable.Range(0, 21)
            .Select(index => new GraphActivityDay(start.AddDays(index), index % 5))
            .ToArray();

        var cut = Render<GraphActivity>(parameters => parameters
            .Add(component => component.Days, days)
            .Add(component => component.WeekStartsOn, 1));

        Assert.Contains("contributions", cut.Markup);
        Assert.Contains("Less", cut.Markup);
        Assert.Contains("Mar", cut.Markup);
    }

    [Fact]
    public void CalendarRendersMonthGridAndMarks()
    {
        var cut = Render<GraphCalendar>(parameters => parameters
            .Add(component => component.Year, 2026)
            .Add(component => component.Month, 3)
            .Add(component => component.Today, 18)
            .Add(component => component.Marks, new[] { new GraphCalendarMark(12, "Launch") }));

        Assert.Contains("March 2026", cut.Markup);
        Assert.Contains("[18]", cut.Markup);
        Assert.Contains("Launch", cut.Markup);
        Assert.Contains("graph-rule", cut.Markup);
    }

    [Fact]
    public void TimelineDrawsConnectorsBetweenEvents()
    {
        var cut = Render<GraphTimeline>(parameters => parameters
            .Add(component => component.Events, new[]
            {
                new GraphTimelineEvent("14:02", "start", GraphTimelineState.Done),
                new GraphTimelineEvent("14:08", "now", GraphTimelineState.Now),
            }));

        Assert.Contains("●", cut.Markup);
        Assert.Contains("│", cut.Markup);
        Assert.Contains("14:02", cut.Markup);
    }

    [Fact]
    public void TreeFlattensNodesWithBranches()
    {
        var cut = Render<GraphTree>(parameters => parameters
            .Add(component => component.Nodes, new[]
            {
                new GraphTreeNode("root", Children:
                [
                    new GraphTreeNode("a"),
                    new GraphTreeNode("b"),
                ]),
            }));

        Assert.Contains("├─", cut.Markup);
        Assert.Contains("└─", cut.Markup);
        Assert.Contains("Tree with 3 nodes", cut.Markup);
    }

    [Fact]
    public void GanttPaintsBarsAndAPlayhead()
    {
        var cut = Render<GraphGantt>(parameters => parameters
            .Add(component => component.Items, new[] { new GraphGanttItem("build", 0.2, 0.8, 0.5) })
            .Add(component => component.Columns, 10)
            .Add(component => component.Progress, 0.5));

        Assert.Contains("▾", cut.Markup);
        Assert.Contains("build", cut.Markup);
    }

    [Fact]
    public void SheetRendersSectionsAndFooter()
    {
        var cut = Render<GraphSheet>(parameters => parameters
            .Add(component => component.Headers, new[] { "Item", "Owner", "Status" })
            .Add(component => component.Sections, new[]
            {
                new GraphSheetSection("Scope", new[] { new GraphTableRow(new[] { "a", "b", "done" }) }),
            })
            .Add(component => component.Footer, new[] { "1 item", "", "" }));

        Assert.Contains("Scope", cut.Markup);
        Assert.Contains("graph-rule-y", cut.Markup);
        Assert.Contains("1 item", cut.Markup);
    }
}
