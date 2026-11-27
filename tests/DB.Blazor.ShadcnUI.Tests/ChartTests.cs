using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Chart family contract: the container's <c>data-slot</c>/<c>data-chart</c>/class list and
/// the generated <c>--color-*</c> style block, plus the SVG engine (bars, stacks, lines, areas,
/// axes, hover tooltip) and the presentational tooltip/legend content.
/// </summary>
public class ChartTests : BunitContext
{
    private static readonly ChartConfig Config = new()
    {
        ["desktop"] = new ChartConfigItem { Label = "Desktop", Color = "#2563eb" },
        ["mobile"] = new ChartConfigItem
        {
            Label = "Mobile",
            Theme = new ChartTheme { Light = "#60a5fa", Dark = "#3b82f6" },
        },
    };

    private static readonly ChartDatum[] Months =
    [
        new("January", ("desktop", 186), ("mobile", 80)),
        new("February", ("desktop", 305), ("mobile", 200)),
        new("March", ("desktop", 237), ("mobile", 120)),
    ];

    [Fact]
    public void Container_RendersTheChartSlotIdAndStyleBlock()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .Add(p => p.Id, "sales")
            .AddChildContent("<span />"));

        var chart = cut.Find("div[data-slot='chart']");
        Assert.Equal("chart-sales", chart.GetAttribute("data-chart"));
        Assert.Equal("sales", chart.GetAttribute("id"));

        var tokens = Tokens(chart.ClassName);
        Assert.Contains("cn-chart", tokens);
        Assert.Contains("flex", tokens);
        Assert.Contains("aspect-video", tokens);
        Assert.Contains("justify-center", tokens);
        Assert.Contains("text-xs", tokens);

        var style = cut.Find("style").TextContent;
        Assert.Contains("--color-desktop: #2563eb", style);
        Assert.Contains("--color-mobile: #60a5fa", style);
        Assert.Contains(".dark [data-chart=chart-sales]", style);
        Assert.Contains("--color-mobile: #3b82f6", style);
    }

    [Fact]
    public void Container_MergesTheConsumerClass()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .Add(p => p.Class, "aspect-auto h-[250px]")
            .AddChildContent("<span />"));

        var className = cut.Find("div[data-slot='chart']").ClassName!;
        Assert.Contains("h-[250px]", className);
        Assert.DoesNotContain("aspect-video", className);
        Assert.Contains("cn-chart", className);
    }

    [Fact]
    public void BarChart_RendersOneBarPerDatumAndSeries()
    {
        var cut = RenderChart(Months, Bars());

        var bars = cut.FindAll("rect[data-slot='chart-bar']");
        Assert.Equal(Months.Length * 2, bars.Count);

        var heights = bars
            .Select(bar => double.Parse(bar.GetAttribute("height")!, CultureInfo.InvariantCulture))
            .ToArray();
        Assert.All(heights, height => Assert.True(double.IsFinite(height)));
        Assert.True(heights.Max() > 0);
    }

    [Fact]
    public void StackedBars_ShareABandAndStackOnTopOfEachOther()
    {
        var data = new ChartDatum[] { new("January", ("first", 60), ("second", 40)) };
        var series = new ChartSeries[]
        {
            new() { DataKey = "first", StackId = "total" },
            new() { DataKey = "second", StackId = "total" },
        };

        var cut = RenderChart(data, series);
        var bars = cut.FindAll("rect[data-slot='chart-bar']");
        Assert.Equal(2, bars.Count);

        var bottom = Rect(bars[0]);
        var top = Rect(bars[1]);

        Assert.Equal(bottom.X, top.X, 6);
        Assert.Equal(bottom.Width, top.Width, 6);
        Assert.Equal(bottom.Y, top.Y + top.Height, 6);
        Assert.Equal(176, bottom.Y + bottom.Height, 6);
        Assert.Equal(8, top.Y, 6);
        Assert.Equal(168, bottom.Height + top.Height, 6);
    }

    [Fact]
    public void LineChart_RendersPolylineWithOnePointPerDatum()
    {
        var cut = RenderChart(Months, new ChartSeries[] { new() { DataKey = "desktop", Type = ChartSeriesType.Line } });

        var line = cut.Find("polyline[data-slot='chart-line']");
        var points = line.GetAttribute("points")!
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(Months.Length, points.Length);
        Assert.Equal(Months.Length, cut.FindAll("circle[data-slot='chart-line-dot']").Count);
    }

    [Fact]
    public void AreaChart_RendersAPathThatStartsAtTheBaseline()
    {
        var cut = RenderChart(Months, new ChartSeries[] { new() { DataKey = "desktop", Type = ChartSeriesType.Area } });

        var area = cut.Find("path[data-slot='chart-area']");
        var path = area.GetAttribute("d")!;

        Assert.StartsWith("M ", path);
        Assert.EndsWith(" Z", path);
        Assert.Contains(" L ", path);
    }

    [Fact]
    public void EmptyAndZeroData_RenderNoNanPaths()
    {
        var empty = RenderChart(Array.Empty<ChartDatum>(), Bars());
        AssertFinite(empty);

        var zeros = RenderChart(
            new ChartDatum[] { new("January", ("desktop", 0), ("mobile", 0)) },
            Bars());
        AssertFinite(zeros);
    }

    [Fact]
    public void Axes_RenderTheNiceTickValues()
    {
        var cut = RenderChart(Months, new ChartSeries[] { new() { DataKey = "desktop" } });

        var yTicks = cut.FindAll("g[data-slot='chart-y-axis'] text")
            .Select(text => text.TextContent.Trim())
            .ToArray();

        Assert.Equal<string>(new[] { "0", "100", "200", "300", "400" }, yTicks);

        var xTicks = cut.FindAll("g[data-slot='chart-x-axis'] text")
            .Select(text => text.TextContent.Trim())
            .ToArray();
        Assert.Equal<string>(new[] { "January", "February", "March" }, xTicks);
    }

    [Fact]
    public void HoveringABand_ShowsTheTooltipWithTheConfigLabelsAndValue()
    {
        var cut = RenderChart(Months, Bars());

        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip']"));
        var bands = cut.FindAll("rect[data-slot='chart-hover']");
        Assert.Equal(Months.Length, bands.Count);

        bands[0].MouseOver();

        var tooltip = cut.Find("[data-slot='chart-tooltip']");
        Assert.Contains("January", tooltip.TextContent);
        Assert.Contains("Desktop", tooltip.TextContent);
        Assert.Contains("186", tooltip.TextContent);
        Assert.Contains("Mobile", tooltip.TextContent);
        Assert.Contains("--chart-tooltip-left", tooltip.GetAttribute("style")!);

        cut.Find("rect[data-slot='chart-hover']").MouseOut();
        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip']"));
    }

    [Fact]
    public void ChartTooltipSlot_ReplacesTheDefaultContent()
    {
        var slot = (RenderFragment)(builder =>
        {
            builder.OpenComponent<ChartTooltip>(0);
            builder.AddAttribute(1, "Content", (RenderFragment<ChartTooltipPayload>)(payload => content => content.AddContent(
                0,
                $"Custom {payload.Label}")));
            builder.CloseComponent();
        });

        var cut = RenderChart(Months, Bars(), slot);
        cut.FindAll("rect[data-slot='chart-hover']")[1].MouseOver();

        var tooltip = cut.Find("[data-slot='chart-tooltip']");
        Assert.Contains("Custom February", tooltip.TextContent);
        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip-content']"));
    }

    [Fact]
    public void TooltipContent_HideLabelAndLineIndicatorRenderTheSourceClasses()
    {
        var payload = new ChartTooltipPayload(
            "January",
            new[] { new ChartTooltipItem("desktop", "Desktop", 12486, "#2563eb") });

        var cut = Render<ChartTooltipContent>(parameters => parameters
            .Add(p => p.Active, true)
            .Add(p => p.Payload, payload)
            .Add(p => p.HideLabel, true)
            .Add(p => p.Indicator, ChartTooltipIndicator.Line));

        var root = cut.Find("[data-slot='chart-tooltip-content']");
        Assert.Contains("cn-chart-tooltip", Tokens(root.ClassName));
        Assert.Contains("min-w-32", Tokens(root.ClassName));
        Assert.Empty(cut.FindAll("div.font-medium"));

        var indicator = cut.FindAll("div")
            .Single(div => div.ClassName?.Contains("border-(--color-border)", StringComparison.Ordinal) == true);
        Assert.Contains("w-1", Tokens(indicator.ClassName));
        Assert.Contains("--color-bg: #2563eb", indicator.GetAttribute("style")!);

        var expected = 12486.ToString("N0", CultureInfo.CurrentCulture);
        Assert.Contains(expected, root.TextContent);
    }

    [Fact]
    public void TooltipContent_DefaultRendersTheLabelAndADotPerRow()
    {
        var payload = new ChartTooltipPayload(
            "January",
            new[] { new ChartTooltipItem("desktop", "Desktop", 186, "#2563eb") });

        var cut = Render<ChartTooltipContent>(parameters => parameters
            .Add(p => p.Active, true)
            .Add(p => p.Payload, payload));

        Assert.Contains("January", cut.Find("div.font-medium").TextContent);

        var row = cut.Find("[data-slot='chart-tooltip-item']");
        Assert.Contains("items-center", Tokens(row.ClassName));

        var indicator = row.QuerySelectorAll("div")
            .Single(div => div.ClassName?.Contains("bg-(--color-bg)", StringComparison.Ordinal) == true);
        Assert.Contains("h-2.5", Tokens(indicator.ClassName));

        var value = row.QuerySelector("span.font-mono");
        Assert.NotNull(value);
        Assert.Contains("186", value!.TextContent);
    }

    [Fact]
    public void LegendContent_RendersOneSwatchPerSeriesWithTheConfigColorAndLabel()
    {
        var cut = Render<ChartLegendContent>(parameters => parameters
            .Add(p => p.Payload, new[]
            {
                new ChartLegendItem("desktop", "Desktop", "#2563eb"),
                new ChartLegendItem("mobile", "Mobile", "#3b82f6"),
            }));

        var root = cut.Find("[data-slot='chart-legend-content']");
        Assert.Contains("gap-4", Tokens(root.ClassName));
        Assert.Contains("pt-3", Tokens(root.ClassName));

        var items = cut.FindAll("[data-slot='chart-legend-item']");
        Assert.Equal(2, items.Count);
        Assert.Contains("Desktop", items[0].TextContent);
        Assert.Contains("Mobile", items[1].TextContent);

        var swatches = cut.FindAll("div.h-2.w-2");
        Assert.Equal(2, swatches.Count);
        Assert.Contains("background-color: #2563eb", swatches[0].GetAttribute("style")!);
        Assert.Contains("background-color: #3b82f6", swatches[1].GetAttribute("style")!);
    }

    [Fact]
    public void LegendContent_TopAlignmentAddsBottomPadding()
    {
        var cut = Render<ChartLegendContent>(parameters => parameters
            .Add(p => p.Payload, new[] { new ChartLegendItem("desktop", "Desktop", "#2563eb") })
            .Add(p => p.VerticalAlign, ChartLegendVerticalAlign.Top));

        var tokens = Tokens(cut.Find("[data-slot='chart-legend-content']").ClassName);
        Assert.Contains("pb-3", tokens);
        Assert.DoesNotContain("pt-3", tokens);
    }

    [Fact]
    public void Chart_ShowLegendRendersTheConfiguredSeries()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Chart>(0);
                builder.AddAttribute(1, "Data", Months);
                builder.AddAttribute(2, "Series", Bars());
                builder.AddAttribute(3, "ShowLegend", true);
                builder.CloseComponent();
            }));

        var legend = cut.Find("[data-slot='chart-legend-content']");
        Assert.Contains("Desktop", legend.TextContent);
        Assert.Contains("Mobile", legend.TextContent);
        Assert.Equal(2, cut.FindAll("[data-slot='chart-legend-item']").Count);
    }

    [Fact]
    public void PieChart_RendersOneSectorPerSliceAndHoversASingleSlice()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ChartPie>(0);
                builder.AddAttribute(1, "Data", new[]
                {
                    new ChartPieDatum("Desktop", 100, "desktop"),
                    new ChartPieDatum("Mobile", 60, "mobile"),
                    new ChartPieDatum("Firefox", 40, "extra"),
                });
                builder.CloseComponent();
            }));

        var sectors = cut.FindAll("path[data-slot='chart-pie-sector']");
        Assert.Equal(3, sectors.Count);
        Assert.All(sectors, sector =>
        {
            var path = sector.GetAttribute("d")!;
            Assert.Contains("A ", path);
            Assert.DoesNotContain("NaN", path);
            Assert.DoesNotContain("Infinity", path);
        });

        sectors[0].MouseOver();

        var tooltip = cut.Find("[data-slot='chart-tooltip']");
        Assert.Contains("Desktop", tooltip.TextContent);
        Assert.DoesNotContain("Mobile", tooltip.TextContent);
    }

    [Fact]
    public void PieChart_RendersTheCenteredLabelOfADoughnut()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ChartPie>(0);
                builder.AddAttribute(1, "Data", new[]
                {
                    new ChartPieDatum("Desktop", 100, "desktop"),
                    new ChartPieDatum("Mobile", 60, "mobile"),
                });
                builder.AddAttribute(2, "InnerRadius", 60d);
                builder.AddAttribute(3, "CenterLabel", "160");
                builder.AddAttribute(4, "CenterDescription", "Visitors");
                builder.CloseComponent();
            }));

        var label = cut.Find("text[data-slot='chart-pie-label']");
        Assert.Contains("160", label.TextContent);
        Assert.Contains("Visitors", label.TextContent);
        Assert.Contains("text-3xl", label.QuerySelector("tspan")!.ClassName);
    }

    [Fact]
    public void RadarChart_RendersAGridAPolygonPerSeriesAndTheAngleTooltip()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ChartRadar>(0);
                builder.AddAttribute(1, "Data", Months);
                builder.AddAttribute(2, "Series", Bars());
                builder.CloseComponent();
            }));

        Assert.Equal(4, cut.FindAll("polygon[data-slot='chart-radar-grid']").Count);
        Assert.Equal(2, cut.FindAll("polygon[data-slot='chart-radar-polygon']").Count);
        Assert.Equal(Months.Length, cut.FindAll("text[data-slot='chart-radar-label']").Count);
        Assert.Equal(Months.Length, cut.FindAll("circle[data-slot='chart-radar-hover']").Count);

        cut.FindAll("circle[data-slot='chart-radar-hover']")[0].MouseOver();

        var tooltip = cut.Find("[data-slot='chart-tooltip']");
        Assert.Contains("January", tooltip.TextContent);
        Assert.Contains("Desktop", tooltip.TextContent);
        Assert.Contains("186", tooltip.TextContent);
        Assert.Contains("Mobile", tooltip.TextContent);

        cut.FindAll("circle[data-slot='chart-radar-hover']")[0].MouseOut();
        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip']"));
    }

    [Fact]
    public void RadialChart_RendersTheBackgroundTheValueArcAndTheCenteredLabel()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ChartRadial>(0);
                builder.AddAttribute(1, "Value", 1260d);
                builder.AddAttribute(2, "MaxValue", 1260d);
                builder.AddAttribute(3, "Color", "var(--chart-2)");
                builder.AddAttribute(4, "InnerRadius", 64d);
                builder.AddAttribute(5, "OuterRadius", 94d);
                builder.AddAttribute(6, "EndAngle", 100d);
                builder.AddAttribute(7, "CenterLabel", "1,260");
                builder.AddAttribute(8, "CenterDescription", "Visitors");
                builder.CloseComponent();
            }));

        var background = cut.Find("path[data-slot='chart-radial-background']");
        Assert.Contains("A ", background.GetAttribute("d"));

        var bar = cut.Find("path[data-slot='chart-radial-bar']");
        Assert.Contains("A ", bar.GetAttribute("d"));
        Assert.Equal("var(--chart-2)", bar.GetAttribute("fill"));

        var label = cut.Find("text[data-slot='chart-radial-label']");
        Assert.Contains("1,260", label.TextContent);
        Assert.Contains("Visitors", label.TextContent);
    }

    private IRenderedComponent<ChartContainer> RenderChart(
        IReadOnlyList<ChartDatum> data,
        IReadOnlyList<ChartSeries> series,
        RenderFragment? slots = null) =>
        Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(ChartFragment(data, series, slots)));

    private static RenderFragment ChartFragment(
        IReadOnlyList<ChartDatum> data,
        IReadOnlyList<ChartSeries> series,
        RenderFragment? slots = null) =>
        builder =>
        {
            builder.OpenComponent<Chart>(0);
            builder.AddAttribute(1, "Data", data);
            builder.AddAttribute(2, "Series", series);
            builder.AddAttribute(3, "ChildContent", slots);
            builder.CloseComponent();
        };

    private static ChartSeries[] Bars() =>
    [
        new() { DataKey = "desktop" },
        new() { DataKey = "mobile" },
    ];

    private static RectGeometry Rect(AngleSharp.Dom.IElement element) => new(
        double.Parse(element.GetAttribute("x")!, CultureInfo.InvariantCulture),
        double.Parse(element.GetAttribute("y")!, CultureInfo.InvariantCulture),
        double.Parse(element.GetAttribute("width")!, CultureInfo.InvariantCulture),
        double.Parse(element.GetAttribute("height")!, CultureInfo.InvariantCulture));

    private static void AssertFinite(IRenderedComponent<ChartContainer> cut)
    {
        string[] attributes = ["d", "points", "x", "y", "x1", "x2", "y1", "y2", "cx", "cy", "height", "width", "rx"];
        foreach (var element in cut.FindAll("*"))
        {
            foreach (var attribute in attributes)
            {
                var value = element.GetAttribute(attribute);
                if (value is null)
                {
                    continue;
                }

                Assert.DoesNotContain("NaN", value);
                Assert.DoesNotContain("Infinity", value);
            }
        }
    }

    private static string[] Tokens(string? classes) =>
        classes?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();

    private readonly record struct RectGeometry(double X, double Y, double Width, double Height);
}
