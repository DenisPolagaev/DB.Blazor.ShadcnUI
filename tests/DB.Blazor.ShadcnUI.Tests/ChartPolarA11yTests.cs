using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the accessibility contract of the non-cartesian charts: every focusable sector, point and
/// arc carries the accessible name of its value, the polite live region mirrors the active segment,
/// the hidden tabular equivalent lists the same numbers and every renderer formats a value through
/// the one canonical formatter.
/// </summary>
public class ChartPolarA11yTests : BunitContext
{
    public ChartPolarA11yTests()
    {
        // English labels and the "1,260" number format regardless of the machine's UI culture, and a
        // loose JS runtime: the charts import dp-chart.js from OnAfterRender and a hand-written mock
        // answers with null.
        ShadcnLocalizer.Culture = CultureInfo.GetCultureInfo("en");
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static readonly ChartPieDatum[] Slices =
    [
        new("Desktop", 100, "desktop"),
        new("Mobile", 60, "mobile"),
        new("Firefox", 40, "extra"),
    ];

    private static readonly ChartDatum[] Angles =
    [
        new("January", ("desktop", 186), ("mobile", 80)),
        new("February", ("desktop", 305), ("mobile", 200)),
        new("March", ("desktop", 237), ("mobile", 120)),
    ];

    private static readonly ChartRadialDatum[] Browsers =
    [
        new("chrome", 275),
        new("safari", 200),
    ];

    // ---- Pie -----------------------------------------------------------------------------------

    [Fact]
    public void Pie_SectorsCarryTheirLabelAndValue()
    {
        var cut = Render<ChartPie>(parameters => parameters.Add(pie => pie.Data, Slices));

        var sectors = cut.FindAll("path[data-slot='chart-pie-sector']");
        Assert.Equal(Slices.Length, sectors.Count);
        Assert.All(sectors, sector =>
        {
            Assert.Equal("0", sector.GetAttribute("tabindex"));
            Assert.Equal("img", sector.GetAttribute("role"));
            Assert.False(string.IsNullOrWhiteSpace(sector.GetAttribute("aria-label")));
        });

        Assert.Equal("Desktop 100", sectors[0].GetAttribute("aria-label"));
        Assert.Contains("60", sectors[1].GetAttribute("aria-label"));
        Assert.Equal("Firefox 40", sectors[2].GetAttribute("aria-label"));
    }

    [Fact]
    public void Pie_LiveStatusMirrorsTheActiveSector()
    {
        var cut = Render<ChartPie>(parameters => parameters.Add(pie => pie.Data, Slices));

        var status = cut.Find("[data-slot='chart-pie-status']");
        Assert.Equal("status", status.GetAttribute("role"));
        Assert.Equal("polite", status.GetAttribute("aria-live"));
        Assert.Equal("true", status.GetAttribute("aria-atomic"));
        Assert.Contains("sr-only", Tokens(status.ClassName));
        Assert.Equal(string.Empty, status.TextContent);

        cut.FindAll("path[data-slot='chart-pie-sector']")[1].MouseOver();
        Assert.Equal("Mobile 60", cut.Find("[data-slot='chart-pie-status']").TextContent);

        // The next sector replaces the announcement instead of appending to it.
        cut.FindAll("path[data-slot='chart-pie-sector']")[2].Focus();
        Assert.Equal("Firefox 40", cut.Find("[data-slot='chart-pie-status']").TextContent);
    }

    [Fact]
    public void Pie_LiveStatusIsOnlyRenderedWithTheTooltip()
    {
        var cut = Render<ChartPie>(parameters => parameters
            .Add(pie => pie.Data, Slices)
            .Add(pie => pie.ShowTooltip, false));

        Assert.Empty(cut.FindAll("[data-slot='chart-pie-status']"));
    }

    [Fact]
    public void Pie_ShowDataTableListsEverySlice()
    {
        var cut = Render<ChartPie>(parameters => parameters
            .Add(pie => pie.Data, Slices)
            .Add(pie => pie.ShowDataTable, true));

        var table = cut.Find("[data-slot='chart-pie-data-table']");
        Assert.Contains("sr-only", Tokens(table.ClassName));

        var headers = cut.FindAll("[data-slot='chart-pie-data-table'] thead th")
            .Select(header => header.TextContent.Trim())
            .ToArray();
        Assert.Equal(new[] { "Category", "Value" }, headers);

        var rows = cut.FindAll("[data-slot='chart-pie-data-table'] tbody tr");
        Assert.Equal(Slices.Length, rows.Count);

        var cells = rows[0].QuerySelectorAll("th, td").ToArray();
        Assert.Equal(2, cells.Length);
        Assert.Equal("Desktop", cells[0].TextContent.Trim());
        Assert.Equal("100", cells[1].TextContent.Trim());
        Assert.Equal("Mobile", rows[1].QuerySelectorAll("th, td")[0].TextContent.Trim());
    }

    [Fact]
    public void Pie_DataTableIsOffByDefault()
    {
        var cut = Render<ChartPie>(parameters => parameters.Add(pie => pie.Data, Slices));

        Assert.Empty(cut.FindAll("[data-slot='chart-pie-data-table']"));
    }

    // ---- Radar ---------------------------------------------------------------------------------

    [Fact]
    public void Radar_FocusableAnglesCarryTheCategoryAndItsValues()
    {
        var cut = RenderRadar();

        var angles = cut.FindAll("path[data-slot='chart-radar-hover']");
        Assert.Equal(Angles.Length, angles.Count);
        Assert.All(angles, angle =>
        {
            Assert.Equal("0", angle.GetAttribute("tabindex"));
            Assert.Equal("img", angle.GetAttribute("role"));
            Assert.False(string.IsNullOrWhiteSpace(angle.GetAttribute("aria-label")));
        });

        Assert.Equal("January: Desktop 186, Mobile 80", angles[0].GetAttribute("aria-label"));
        Assert.Contains("237", angles[2].GetAttribute("aria-label"));
    }

    [Fact]
    public void Radar_LiveStatusMirrorsTheActiveAngle()
    {
        var cut = RenderRadar();

        Assert.Equal(string.Empty, cut.Find("[data-slot='chart-radar-status']").TextContent);

        cut.FindAll("path[data-slot='chart-radar-hover']")[1].MouseOver();
        Assert.Equal(
            "February: Desktop 305, Mobile 200",
            cut.Find("[data-slot='chart-radar-status']").TextContent);
    }

    [Fact]
    public void Radar_ShowDataTableRendersARowPerAngleAndAColumnPerSeries()
    {
        var cut = Render<ChartRadar>(parameters => parameters
            .Add(radar => radar.Data, Angles)
            .Add(radar => radar.Series, Series())
            .Add(radar => radar.ShowDataTable, true));

        var table = cut.Find("[data-slot='chart-data-table']");
        Assert.Contains("sr-only", Tokens(table.ClassName));

        var headers = cut.FindAll("[data-slot='chart-data-table'] thead th")
            .Select(header => header.TextContent.Trim())
            .ToArray();
        Assert.Equal(new[] { "Category", "Desktop", "Mobile" }, headers);

        var rows = cut.FindAll("[data-slot='chart-data-table'] tbody tr");
        Assert.Equal(Angles.Length, rows.Count);

        var cells = rows[0].QuerySelectorAll("th, td").ToArray();
        Assert.Equal(3, cells.Length);
        Assert.Equal("January", cells[0].TextContent.Trim());
        Assert.Equal("186", cells[1].TextContent.Trim());
        Assert.Equal("80", cells[2].TextContent.Trim());
    }

    // ---- Radial --------------------------------------------------------------------------------

    [Fact]
    public void Radial_ArcsCarryTheirLabelAndValue()
    {
        var cut = Render<ChartRadial>(parameters => parameters
            .Add(radial => radial.Data, Browsers)
            .Add(radial => radial.MaxValue, 300d));

        var bars = cut.FindAll("path[data-slot='chart-radial-bar']");
        Assert.Equal(Browsers.Length, bars.Count);
        Assert.All(bars, bar =>
        {
            Assert.Equal("0", bar.GetAttribute("tabindex"));
            Assert.Equal("img", bar.GetAttribute("role"));
            Assert.False(string.IsNullOrWhiteSpace(bar.GetAttribute("aria-label")));
        });

        Assert.Equal("chrome 275", bars[0].GetAttribute("aria-label"));
        Assert.Equal("safari 200", bars[1].GetAttribute("aria-label"));
    }

    [Fact]
    public void Radial_LiveStatusMirrorsTheActiveArc()
    {
        var cut = Render<ChartRadial>(parameters => parameters
            .Add(radial => radial.Value, 1260d)
            .Add(radial => radial.MaxValue, 1260d));

        Assert.Equal(string.Empty, cut.Find("[data-slot='chart-radial-status']").TextContent);

        cut.FindAll("path[data-slot='chart-radial-bar']")[0].Focus();

        Assert.Equal("Visitors 1,260", cut.Find("[data-slot='chart-radial-status']").TextContent);
    }

    [Fact]
    public void Radial_ShowDataTableListsTheRingValues()
    {
        var cut = Render<ChartRadial>(parameters => parameters
            .Add(radial => radial.Data, Browsers)
            .Add(radial => radial.MaxValue, 300d)
            .Add(radial => radial.ShowDataTable, true));

        var table = cut.Find("[data-slot='chart-radial-data-table']");
        Assert.Contains("sr-only", Tokens(table.ClassName));

        var headers = cut.FindAll("[data-slot='chart-radial-data-table'] thead th")
            .Select(header => header.TextContent.Trim())
            .ToArray();
        Assert.Equal(new[] { "Category", "Value" }, headers);

        var rows = cut.FindAll("[data-slot='chart-radial-data-table'] tbody tr");
        Assert.Equal(Browsers.Length, rows.Count);

        var cells = rows[1].QuerySelectorAll("th, td").ToArray();
        Assert.Equal(2, cells.Length);
        Assert.Equal("safari", cells[0].TextContent.Trim());
        Assert.Equal("200", cells[1].TextContent.Trim());
    }

    [Fact]
    public void Radial_DataTableIsOffByDefault()
    {
        var cut = Render<ChartRadial>(parameters => parameters.Add(radial => radial.Value, 10d));

        Assert.Empty(cut.FindAll("[data-slot='chart-radial-data-table']"));
    }

    // ---- One canonical formatter ---------------------------------------------------------------

    [Fact]
    public void TooltipAndDataTableShareTheCanonicalFormat()
    {
        const double Value = 12345.678;
        ChartDatum[] data = [new("Big", ("value", Value))];
        ChartSeries[] series = [new() { DataKey = "value", Label = "Value" }];

        var table = Render<ChartDataTable>(parameters => parameters
            .Add(component => component.Data, data)
            .Add(component => component.Series, series));
        var cell = table.FindAll("tbody tr")[0].QuerySelectorAll("td")[0].TextContent.Trim();

        var tooltip = RenderTooltip(parameters => parameters.Add(host => host.Value, Value));
        var row = tooltip.FindAll("[data-slot='chart-tooltip-item'] span").Last().TextContent.Trim();

        Assert.Equal("12,345.678", cell);
        Assert.Equal(cell, row);
    }

    [Fact]
    public void TooltipValueFormatterStillWinsOverTheCanonicalFormat()
    {
        var cut = RenderTooltip(parameters => parameters
            .Add(host => host.Value, 12.5)
            .Add(host => host.Formatter, (Func<double, string>)(value =>
                value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " u")));

        Assert.Equal("12.5 u", cut.FindAll("[data-slot='chart-tooltip-item'] span").Last().TextContent.Trim());
    }

    private IRenderedComponent<TooltipProbe> RenderTooltip(
        Action<ComponentParameterCollectionBuilder<TooltipProbe>>? configure = null) =>
        Render<TooltipProbe>(parameters => configure?.Invoke(parameters));

    private IRenderedComponent<ChartRadar> RenderRadar(
        Action<ComponentParameterCollectionBuilder<ChartRadar>>? configure = null) =>
        Render<ChartRadar>(parameters =>
        {
            parameters.Add(radar => radar.Data, Angles);
            parameters.Add(radar => radar.Series, Series());
            configure?.Invoke(parameters);
        });

    private static ChartSeries[] Series() =>
    [
        new() { DataKey = "desktop", Label = "Desktop" },
        new() { DataKey = "mobile", Label = "Mobile" },
    ];

    private static string[] Tokens(string? classes) =>
        classes?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();

    /// <summary>
    /// A one-row <see cref="ChartTooltipContent"/> host: the tooltip content needs an active payload,
    /// so the test renders it through a component that supplies one.
    /// </summary>
    internal sealed class TooltipProbe : ComponentBase
    {
        /// <summary>The value of the single tooltip row.</summary>
        [Parameter]
        public double Value { get; set; }

        /// <summary>The optional row formatter, forwarded to the tooltip content.</summary>
        [Parameter]
        public Func<double, string>? Formatter { get; set; }

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<ChartTooltipContent>(0);
            builder.AddAttribute(1, nameof(ChartTooltipContent.Active), true);
            builder.AddAttribute(2, nameof(ChartTooltipContent.Payload), new ChartTooltipPayload(
                "Big",
                new[] { new ChartTooltipItem("value", "Value", Value, "var(--chart-1)") }));
            builder.AddAttribute(3, nameof(ChartTooltipContent.ValueFormatter), Formatter);
            builder.CloseComponent();
        }
    }
}
