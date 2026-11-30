using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Chart family contract: the container's <c>data-slot</c>/<c>data-chart</c>/class list,
/// the generated <c>--color-*</c> style block, the Recharts <c>ResponsiveContainer</c> bridge, plus
/// the SVG engine (bars, stacks, lines, areas, axes, hover tooltip) and the presentational
/// tooltip/legend content.
/// </summary>
public class ChartTests : BunitContext
{
    private const string ChartModulePath = "./_content/DB.Blazor.ShadcnUI/dp-chart.js";

    public ChartTests()
    {
        // The container imports dp-chart.js in OnAfterRender; loose mode records the calls instead
        // of failing, and the resize tests invoke OnChartResize directly.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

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

        Assert.Equal<string>(new[] { "0", "80", "160", "240", "320" }, yTicks);

        var xTicks = cut.FindAll("g[data-slot='chart-x-axis'] text")
            .Select(text => text.TextContent.Trim())
            .ToArray();
        Assert.Equal<string>(new[] { "January", "February", "March" }, xTicks);
    }

    [Fact]
    public void YAxisTickCount_IsAHintLikeRechartsNotAnIntervalCount()
    {
        var cut = RenderChart(Months, new ChartSeries[] { new() { DataKey = "desktop" } }, tickCount: 3);

        var yTicks = cut.FindAll("g[data-slot='chart-y-axis'] text")
            .Select(text => text.TextContent.Trim())
            .ToArray();

        Assert.Equal<string>(new[] { "0", "200", "400" }, yTicks);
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
        // The tooltip is positioned inside a layer that mirrors the SVG's letterboxed content box.
        var anchor = cut.Find("[data-slot='chart-tooltip-anchor']");
        Assert.Contains("aspect-ratio", anchor.ParentElement!.GetAttribute("style")!);

        cut.Find("rect[data-slot='chart-hover']").MouseOut();
        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip']"));
    }

    [Fact]
    public void HorizontalBarTooltip_FollowsTheHoveredRow()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Chart>(0);
                builder.AddAttribute(1, "Data", Months);
                builder.AddAttribute(2, "Series", Bars());
                builder.AddAttribute(3, "Layout", ChartLayout.Vertical);
                builder.CloseComponent();
            }));

        cut.FindAll("rect[data-slot='chart-hover']")[1].MouseOver();

        var tooltip = cut.Find("[data-slot='chart-tooltip']");
        Assert.Equal("vertical", tooltip.GetAttribute("data-layout"));
        Assert.Contains("--chart-tooltip-top", tooltip.GetAttribute("style")!);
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

        var expected = 12486.ToString("N0", ShadcnLocalizer.CurrentCulture);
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
    public async Task Container_ReportsItsBoxAndTheChartRedrawsInIt()
    {
        var cut = RenderChart(Months, Bars());

        Assert.Equal("0 0 320 200", ViewBox(cut));

        await cut.InvokeAsync(() => cut.Instance.OnChartResize(800, 400));

        cut.WaitForAssertion(() => Assert.Equal("0 0 800 400", ViewBox(cut)));

        // The measured width also drives the band scale used by the axes and the tooltip.
        var bars = cut.FindAll("rect[data-slot='chart-bar']");
        Assert.All(bars, bar =>
        {
            var width = double.Parse(bar.GetAttribute("width")!, CultureInfo.InvariantCulture);
            Assert.True(width > 0);
            Assert.True(width < 800);
        });
    }

    [Fact]
    public async Task Container_AspectRatioDerivesTheHeightFromTheWidth()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .Add(p => p.AspectRatio, 2d)
            .AddChildContent(ChartFragment(Months, Bars())));

        // The initial dimension is 320 x 200, but the aspect ratio wins: 320 / 2 = 160.
        Assert.Equal("0 0 320 160", ViewBox(cut));

        // The reported height is ignored while an aspect ratio is set.
        await cut.InvokeAsync(() => cut.Instance.OnChartResize(900, 111));

        cut.WaitForAssertion(() => Assert.Equal("0 0 900 450", ViewBox(cut)));
    }

    [Fact]
    public async Task Container_NonResponsiveKeepsTheChartCoordinateSystem()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .Add(p => p.Responsive, false)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Chart>(0);
                builder.AddAttribute(1, "Data", Months);
                builder.AddAttribute(2, "Series", Bars());
                builder.AddAttribute(3, "Width", 900d);
                builder.AddAttribute(4, "Height", 300d);
                builder.CloseComponent();
            }));

        Assert.Equal("0 0 900 300", ViewBox(cut));
        Assert.Null(cut.Instance.Context.Size);

        await cut.InvokeAsync(() => cut.Instance.OnChartResize(800, 400));

        Assert.Equal("0 0 900 300", ViewBox(cut));
    }

    [Fact]
    public void Container_ImportsTheResizeModuleAndObservesTheRoot()
    {
        var module = JSInterop.SetupModule(ChartModulePath);
        module.SetupVoid("observeChartResize");

        var cut = RenderChart(Months, Bars());

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["observeChartResize"]));

        var imports = JSInterop.Invocations["import"];
        Assert.Equal(ChartModulePath, imports[0].Arguments[0]);
        var observe = Assert.Single(module.Invocations["observeChartResize"]);
        Assert.Equal(2, observe.Arguments.Count);
    }

    [Fact]
    public void Tooltip_DefaultIndexWaitsForThePointerToEnterTheChart()
    {
        var slots = (RenderFragment)(builder =>
        {
            builder.OpenComponent<ChartTooltip>(0);
            builder.AddAttribute(1, "DefaultIndex", 1);
            builder.CloseComponent();
        });

        var cut = RenderChart(Months, Bars(), slots);

        // At rest nothing is drawn: no tooltip box and no cursor line.
        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip']"));

        // Entering the chart engages it and shows the default category before a band is picked.
        cut.Find("[data-slot='chart-root']").TriggerEvent("onmouseenter", new MouseEventArgs());
        var tooltip = cut.Find("[data-slot='chart-tooltip']");
        Assert.Contains("February", tooltip.TextContent);
        Assert.Contains("Desktop", tooltip.TextContent);
        Assert.Contains("Mobile", tooltip.TextContent);

        // A hovered band takes over from the default; leaving it falls back to the default.
        var bands = cut.FindAll("rect[data-slot='chart-hover']");
        bands[2].MouseOver();
        Assert.Contains("March", cut.Find("[data-slot='chart-tooltip']").TextContent);
        bands[2].MouseOut();
        Assert.Contains("February", cut.Find("[data-slot='chart-tooltip']").TextContent);

        // Leaving the chart hides it again.
        cut.Find("[data-slot='chart-root']").TriggerEvent("onmouseleave", new MouseEventArgs());
        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip']"));
    }

    [Fact]
    public void Tooltip_CursorFalseHidesTheCategoryCursorLine()
    {
        var withCursor = RenderChart(Months, Bars());
        withCursor.FindAll("rect[data-slot='chart-hover']")[1].MouseOver();
        Assert.Single(withCursor.FindAll("[data-slot='chart-cursor']"));

        var slots = (RenderFragment)(builder =>
        {
            builder.OpenComponent<ChartTooltip>(0);
            builder.AddAttribute(1, "Cursor", false);
            builder.CloseComponent();
        });

        var withoutCursor = RenderChart(Months, Bars(), slots);
        withoutCursor.FindAll("rect[data-slot='chart-hover']")[1].MouseOver();

        Assert.NotEmpty(withoutCursor.FindAll("[data-slot='chart-tooltip']"));
        Assert.Empty(withoutCursor.FindAll("[data-slot='chart-cursor']"));
    }

    [Fact]
    public void TooltipContent_LabelKeyUsesTheConfigLabelForTheHeader()
    {
        var config = new ChartConfig(Config)
        {
            ["visitors"] = new ChartConfigItem { Label = "Visitors" },
        };
        var payload = new ChartTooltipPayload(
            "January",
            new[] { new ChartTooltipItem("desktop", "Desktop", 186, "#2563eb") });

        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ChartTooltipContent>(0);
                builder.AddAttribute(1, "Active", true);
                builder.AddAttribute(2, "Payload", payload);
                builder.AddAttribute(3, "LabelKey", "visitors");
                builder.CloseComponent();
            }));

        Assert.Equal("Visitors", cut.Find("div.font-medium").TextContent.Trim());
        Assert.DoesNotContain("January", cut.Find("[data-slot='chart-tooltip-content']").TextContent);
    }

    [Fact]
    public void TooltipContent_ColorAndLabelClassNameOverrideTheDefaults()
    {
        var payload = new ChartTooltipPayload(
            "January",
            new[] { new ChartTooltipItem("desktop", "Desktop", 186, "#2563eb") });

        var cut = Render<ChartTooltipContent>(parameters => parameters
            .Add(p => p.Active, true)
            .Add(p => p.Payload, payload)
            .Add(p => p.Color, "#111111")
            .Add(p => p.LabelClassName, "uppercase tracking-wide"));

        var header = cut.Find("div.font-medium");
        Assert.Contains("uppercase", Tokens(header.ClassName));
        Assert.Contains("tracking-wide", Tokens(header.ClassName));

        var indicator = cut.FindAll("div")
            .Single(div => div.ClassName?.Contains("bg-(--color-bg)", StringComparison.Ordinal) == true);
        Assert.Contains("--color-bg: #111111", indicator.GetAttribute("style")!);
        Assert.Contains("--color-border: #111111", indicator.GetAttribute("style")!);
    }

    [Fact]
    public void TooltipContent_FormatterReplacesTheRowBody()
    {
        var payload = new ChartTooltipPayload(
            "January",
            new[] { new ChartTooltipItem("desktop", "Desktop", 186, "#2563eb") });

        var cut = Render<ChartTooltipContent>(parameters => parameters
            .Add(p => p.Active, true)
            .Add(p => p.Payload, payload)
            .Add(p => p.Formatter, (RenderFragment<ChartTooltipItem>)(item => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-formatter");
                builder.AddContent(2, $"custom {item.Label}: {item.Value}");
                builder.CloseElement();
            })));

        var row = cut.Find("[data-slot='chart-tooltip-item']");
        Assert.Contains("custom Desktop: 186", row.TextContent);
        Assert.Empty(cut.FindAll("span.font-mono"));
        Assert.Empty(cut.FindAll("div[style*='--color-bg']"));
    }

    [Fact]
    public void Legend_ChildSlotUsesTheChartPayloadAndIsNotDuplicated()
    {
        var legend = (RenderFragment)(builder =>
        {
            builder.OpenComponent<ChartLegend>(0);
            builder.CloseComponent();
        });

        var cut = RenderChart(Months, Bars(), legend);

        Assert.Equal(2, cut.FindAll("[data-slot='chart-legend-item']").Count);
        Assert.Contains("Desktop", cut.Find("[data-slot='chart-legend-content']").TextContent);

        // ShowLegend adds the built-in legend only while no explicit slot is present.
        var duplicate = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Chart>(0);
                builder.AddAttribute(1, "Data", Months);
                builder.AddAttribute(2, "Series", Bars());
                builder.AddAttribute(3, "ShowLegend", true);
                builder.AddAttribute(4, "ChildContent", legend);
                builder.CloseComponent();
            }));

        Assert.Single(duplicate.FindAll("[data-slot='chart-legend-content']"));
    }

    [Fact]
    public void Legend_ContentFragmentReplacesTheDefaultRows()
    {
        var legendSlot = (RenderFragment)(builder =>
        {
            builder.OpenComponent<ChartLegend>(0);
            builder.AddAttribute(1, "Content", (RenderFragment<IReadOnlyList<ChartLegendItem>>)(items => content =>
            {
                content.OpenElement(0, "div");
                content.AddAttribute(1, "data-slot", "custom-legend");
                content.AddContent(2, string.Join("|", items.Select(item => item.Label)));
                content.CloseElement();
            }));
            builder.CloseComponent();
        });

        var cut = RenderChart(Months, Bars(), legendSlot);

        var legend = cut.Find("[data-slot='custom-legend']");
        Assert.Equal("Desktop|Mobile", legend.TextContent);
    }

    [Fact]
    public async Task Resize_KeepsTheActiveTooltipAnchoredToTheBand()
    {
        var cut = RenderChart(Months, Bars());

        cut.FindAll("rect[data-slot='chart-hover']")[0].MouseOver();
        var before = cut.Find("[data-slot='chart-tooltip']").GetAttribute("style");

        await cut.InvokeAsync(() => cut.Instance.OnChartResize(900, 300));

        cut.WaitForAssertion(() =>
        {
            var after = cut.Find("[data-slot='chart-tooltip']").GetAttribute("style");
            Assert.NotEqual(before, after);
            Assert.Contains("--chart-tooltip-left", after);
        });
    }

    [Fact]
    public void Pie_SectorStrokePaddingAndActiveStateFollowRecharts()
    {
        var cut = RenderPie(builder =>
        {
            builder.AddAttribute(10, "Stroke", "#f00");
            builder.AddAttribute(11, "StrokeWidth", 5d);
            builder.AddAttribute(12, "PaddingAngle", 10d);
            builder.AddAttribute(13, "DefaultIndex", 0);
        });

        var sectors = cut.FindAll("path[data-slot='chart-pie-sector']");
        Assert.Equal(3, sectors.Count);
        Assert.All(sectors, sector =>
        {
            Assert.Equal("#f00", sector.GetAttribute("stroke"));
            Assert.Equal("5", sector.GetAttribute("stroke-width"));
            Assert.Equal("round", sector.GetAttribute("stroke-linejoin"));
        });

        // At rest nothing is active; entering the pie applies the default slice.
        Assert.All(sectors, sector => Assert.Null(sector.GetAttribute("data-active")));
        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip']"));

        cut.Find("[data-slot='chart-pie']").TriggerEvent("onmouseenter", new MouseEventArgs());

        sectors = cut.FindAll("path[data-slot='chart-pie-sector']");
        Assert.Equal("true", sectors[0].GetAttribute("data-active"));
        Assert.Null(sectors[1].GetAttribute("data-active"));
        Assert.NotEmpty(cut.FindAll("[data-slot='chart-tooltip']"));
    }

    [Fact]
    public void Pie_PaddingAngleOpensAGapBetweenSectors()
    {
        var withoutGap = RenderPie();
        var withGap = RenderPie(builder => builder.AddAttribute(10, "PaddingAngle", 20d));

        var firstWithout = withoutGap.Find("path[data-slot='chart-pie-sector']").GetAttribute("d");
        var firstWith = withGap.Find("path[data-slot='chart-pie-sector']").GetAttribute("d");
        Assert.NotEqual(firstWithout, firstWith);

        // The padding shortens the first slice but still leaves a finite, drawable path.
        Assert.Contains("A ", firstWith);
        Assert.DoesNotContain("NaN", firstWith);
    }

    [Fact]
    public void Pie_SectorsStartAtThreeOClockAndSweepCounterClockwiseLikeRecharts()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ChartPie>(0);
                builder.AddAttribute(1, "Data", new[]
                {
                    new ChartPieDatum("Desktop", 100, "desktop"),
                    new ChartPieDatum("Mobile", 100, "mobile"),
                });
                builder.CloseComponent();
            }));

        var sectors = cut.FindAll("path[data-slot='chart-pie-sector']");

        // Two equal slices: the first runs from 3 o'clock to 9 o'clock over the top, the second
        // closes the circle. Recharts' Pie defaults (startAngle 0, endAngle 360) do the same.
        Assert.StartsWith("M 100,100 L 180,100 A 80 80 0 0 0 20,100 Z", sectors[0].GetAttribute("d"));
        Assert.StartsWith("M 100,100 L 20,100 A 80 80 0 0 0 180,100 Z", sectors[1].GetAttribute("d"));
    }

    [Fact]
    public void Radial_ArcStartsAtThreeOClockAndSweepsCounterClockwiseLikeRecharts()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ChartRadial>(0);
                builder.AddAttribute(1, "Value", 100d);
                builder.AddAttribute(2, "MaxValue", 100d);
                builder.AddAttribute(3, "InnerRadius", 40d);
                builder.AddAttribute(4, "OuterRadius", 80d);
                builder.AddAttribute(5, "EndAngle", 180d);
                builder.CloseComponent();
            }));

        var bar = cut.Find("path[data-slot='chart-radial-bar']");

        // A half ring starts at 3 o'clock and runs counter-clockwise over the top to 9 o'clock.
        var path = bar.GetAttribute("d")!;
        Assert.StartsWith("M 180,100 A 80 80 0 0 0 20,100", path);
        Assert.Contains("A 40 40 0 0 1 ", path);
    }

    [Fact]
    public void Radial_FirstDataRowIsTheInnermostRing()
    {
        var cut = Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ChartRadial>(0);
                builder.AddAttribute(1, "Data", new[]
                {
                    new ChartRadialDatum("chrome", 275),
                    new ChartRadialDatum("safari", 200),
                });
                builder.AddAttribute(2, "InnerRadius", 20d);
                builder.AddAttribute(3, "OuterRadius", 80d);
                builder.AddAttribute(4, "EndAngle", 360d);
                builder.CloseComponent();
            }));

        var bars = cut.FindAll("path[data-slot='chart-radial-bar']");
        Assert.Equal(2, bars.Count);

        // Recharts draws the first data row as the innermost ring.
        static double Radius(string path) =>
            double.Parse(path.Split("A ")[1].Split(' ')[0], CultureInfo.InvariantCulture);

        Assert.True(Radius(bars[0].GetAttribute("d")!) < Radius(bars[1].GetAttribute("d")!));
    }

    [Fact]
    public void Pie_CenterContentRendersOverTheDoughnut()
    {
        var cut = RenderPie(builder =>
        {
            builder.AddAttribute(10, "InnerRadius", 70d);
            builder.AddAttribute(11, "CenterContent", (RenderFragment)(center =>
            {
                center.OpenElement(0, "span");
                center.AddAttribute(1, "class", "text-3xl font-bold");
                center.AddContent(2, "1,152");
                center.CloseElement();
            }));
        });

        var center = cut.Find("[data-slot='chart-pie-center']");
        Assert.Contains("1,152", center.TextContent);
        Assert.Contains("text-3xl", center.QuerySelector("span")!.ClassName);
    }

    [Fact]
    public void Pie_TooltipChildSlotReplacesTheDefaultContent()
    {
        var tooltip = (RenderFragment)(builder =>
        {
            builder.OpenComponent<ChartTooltip>(0);
            builder.AddAttribute(1, "Content", (RenderFragment<ChartTooltipPayload>)(payload => content =>
            {
                content.OpenElement(0, "div");
                content.AddAttribute(1, "data-slot", "custom-pie-tooltip");
                content.AddContent(2, $"slice {payload?.Label}");
                content.CloseElement();
            }));
            builder.CloseComponent();
        });

        var cut = RenderPie(configure: null, childContent: tooltip);
        cut.FindAll("path[data-slot='chart-pie-sector']")[1].MouseOver();

        var overlay = cut.Find("[data-slot='custom-pie-tooltip']");
        Assert.Contains("slice Mobile", overlay.TextContent);
        Assert.Empty(cut.FindAll("[data-slot='chart-tooltip-content']"));
    }

    [Fact]
    public void Pie_LegendChildSlotUsesTheSlicePayload()
    {
        var legend = (RenderFragment)(builder =>
        {
            builder.OpenComponent<ChartLegend>(0);
            builder.CloseComponent();
        });

        var cut = RenderPie(configure: null, childContent: legend);

        Assert.Equal(3, cut.FindAll("[data-slot='chart-legend-item']").Count);
        Assert.Contains("Desktop", cut.Find("[data-slot='chart-legend-content']").TextContent);
    }

    private IRenderedComponent<ChartContainer> RenderPie(
        Action<Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder>? configure = null,
        RenderFragment? childContent = null) =>
        Render<ChartContainer>(parameters => parameters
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
                builder.AddAttribute(2, "ChildContent", childContent);
                configure?.Invoke(builder);
                builder.CloseComponent();
            }));

    private static string? ViewBox(IRenderedComponent<ChartContainer> cut) =>
        cut.Find("svg[data-slot='chart-svg']").GetAttribute("viewBox");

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
        Assert.Equal(Months.Length, cut.FindAll("path[data-slot='chart-radar-hover']").Count);

        cut.FindAll("path[data-slot='chart-radar-hover']")[0].MouseOver();

        var tooltip = cut.Find("[data-slot='chart-tooltip']");
        Assert.Contains("January", tooltip.TextContent);
        Assert.Contains("Desktop", tooltip.TextContent);
        Assert.Contains("186", tooltip.TextContent);
        Assert.Contains("Mobile", tooltip.TextContent);

        cut.FindAll("path[data-slot='chart-radar-hover']")[0].MouseOut();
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
        RenderFragment? slots = null,
        int? tickCount = null) =>
        Render<ChartContainer>(parameters => parameters
            .Add(p => p.Config, Config)
            .AddChildContent(ChartFragment(data, series, slots, tickCount)));

    private static RenderFragment ChartFragment(
        IReadOnlyList<ChartDatum> data,
        IReadOnlyList<ChartSeries> series,
        RenderFragment? slots = null,
        int? tickCount = null) =>
        builder =>
        {
            builder.OpenComponent<Chart>(0);
            builder.AddAttribute(1, "Data", data);
            builder.AddAttribute(2, "Series", series);
            builder.AddAttribute(3, "ChildContent", slots);
            if (tickCount is int count)
            {
                builder.AddAttribute(4, "YAxisTickCount", count);
            }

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
