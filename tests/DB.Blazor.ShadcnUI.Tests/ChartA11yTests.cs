using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the accessibility contract of the SVG charts: the accessible name of the image (an explicit
/// <c>AriaLabel</c>, the <c>title</c>/<c>desc</c> wiring or a name derived from the series), the
/// visually hidden <see cref="ChartDataTable"/> and the keyboard/live-region path of the focusable
/// hover bands.
/// </summary>
public class ChartA11yTests : BunitContext
{
    public ChartA11yTests()
    {
        // Chart imports dp-chart.js in OnAfterRender; loose mode records the call instead of failing.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static readonly ChartDatum[] Months =
    [
        new("January", ("sales", 186), ("revenue", 80)),
        new("February", ("sales", 305), ("revenue", 200)),
        new("March", ("sales", 237), ("revenue", 120)),
    ];

    [Fact]
    public void Chart_DerivesTheNameFromTheSeriesWhenNeitherTitleNorAriaLabelIsSet()
    {
        var cut = RenderChart();

        var svg = cut.Find("svg[data-slot='chart-svg']");
        Assert.Equal("img", svg.GetAttribute("role"));
        Assert.Equal("Sales, Revenue chart", svg.GetAttribute("aria-label"));
        Assert.Null(svg.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Chart_ExplicitAriaLabelWinsOverTheTitle()
    {
        var cut = RenderChart(parameters =>
        {
            parameters.Add(chart => chart.AriaLabel, "Monthly revenue");
            parameters.Add(chart => chart.Title, "Revenue per month");
        });

        var svg = cut.Find("svg[data-slot='chart-svg']");
        Assert.Equal("Monthly revenue", svg.GetAttribute("aria-label"));
        Assert.Null(svg.GetAttribute("aria-labelledby"));

        // The title is still rendered for pointer users and as the SVG's own name fallback.
        Assert.Equal("Revenue per month", cut.Find("title").TextContent);
    }

    [Fact]
    public void Chart_TitleAndDescriptionAreLinkedWhenThereIsNoAriaLabel()
    {
        var cut = RenderChart(parameters =>
        {
            parameters.Add(chart => chart.Title, "Revenue per month");
            parameters.Add(chart => chart.Description, "Sales and revenue for the first quarter.");
        });

        var svg = cut.Find("svg[data-slot='chart-svg']");
        var titleId = svg.GetAttribute("aria-labelledby");
        var descriptionId = svg.GetAttribute("aria-describedby");

        Assert.Null(svg.GetAttribute("aria-label"));
        Assert.False(string.IsNullOrWhiteSpace(titleId));
        Assert.False(string.IsNullOrWhiteSpace(descriptionId));
        Assert.Equal("Revenue per month", cut.Find($"[id='{titleId}']").TextContent);
        Assert.Equal("Sales and revenue for the first quarter.", cut.Find($"[id='{descriptionId}']").TextContent);

        var table = RenderChart(parameters =>
        {
            parameters.Add(chart => chart.Title, "Revenue per month");
            parameters.Add(chart => chart.ShowDataTable, true);
        });

        // The title doubles as the caption of the textual equivalent.
        Assert.Equal("Revenue per month", table.Find("[data-slot='chart-data-table'] caption").TextContent);
    }

    [Fact]
    public void Chart_FocusableBandsCarryTheCategoryAndItsValues()
    {
        var cut = RenderChart();

        var bands = cut.FindAll("rect[data-slot='chart-hover']");
        Assert.Equal(Months.Length, bands.Count);
        Assert.All(bands, band =>
        {
            Assert.Equal("0", band.GetAttribute("tabindex"));
            Assert.Equal("img", band.GetAttribute("role"));
            Assert.False(string.IsNullOrWhiteSpace(band.GetAttribute("aria-label")));
        });

        Assert.Equal("January: Sales 186, Revenue 80", bands[0].GetAttribute("aria-label"));
        Assert.Equal("March: Sales 237, Revenue 120", bands[2].GetAttribute("aria-label"));
    }

    [Fact]
    public void Chart_ShowDataTableRendersARowPerDatumAndAColumnPerSeries()
    {
        var cut = RenderChart(parameters => parameters.Add(chart => chart.ShowDataTable, true));

        var table = cut.Find("[data-slot='chart-data-table']");
        Assert.Contains("sr-only", Tokens(table.ClassName));

        var headers = cut.FindAll("[data-slot='chart-data-table'] thead th")
            .Select(header => header.TextContent.Trim())
            .ToArray();
        Assert.Equal(new[] { "Category", "Sales", "Revenue" }, headers);

        var rows = cut.FindAll("[data-slot='chart-data-table'] tbody tr");
        Assert.Equal(Months.Length, rows.Count);

        var cells = rows[0].QuerySelectorAll("th, td").ToArray();
        Assert.Equal(3, cells.Length);
        Assert.Equal("January", cells[0].TextContent.Trim());
        Assert.Equal("186", cells[1].TextContent.Trim());
        Assert.Equal("80", cells[2].TextContent.Trim());
    }

    [Fact]
    public void Chart_DataTableIsOffByDefault()
    {
        var cut = RenderChart();

        Assert.Empty(cut.FindAll("[data-slot='chart-data-table']"));
    }

    [Fact]
    public void ChartDataTable_UsesTheTooltipFormatAndACustomFormatter()
    {
        var cut = Render<ChartDataTable>(parameters =>
        {
            parameters.Add(table => table.Data, Months);
            parameters.Add(table => table.Series, Series());
        });

        var first = cut.FindAll("tbody tr")[0].QuerySelectorAll("td").ToArray();
        Assert.Equal("186", first[0].TextContent.Trim());
        Assert.Equal("80", first[1].TextContent.Trim());

        var formatted = Render<ChartDataTable>(parameters =>
        {
            parameters.Add(table => table.Data, Months);
            parameters.Add(table => table.Series, Series());
            parameters.Add(table => table.ValueFormatter, (Func<double, string>)(value => $"{value} u"));
        });

        Assert.Equal("186 u", formatted.FindAll("tbody tr")[0].QuerySelectorAll("td")[0].TextContent.Trim());
    }

    [Fact]
    public void Chart_LiveStatusMirrorsTheActiveBand()
    {
        var cut = RenderChart();

        var status = cut.Find("[data-slot='chart-status']");
        Assert.Equal("polite", status.GetAttribute("aria-live"));
        Assert.Equal("status", status.GetAttribute("role"));
        Assert.Equal(string.Empty, status.TextContent);

        cut.FindAll("rect[data-slot='chart-hover']")[1].MouseOver();

        Assert.Equal(
            "February: Sales 305, Revenue 200",
            cut.Find("[data-slot='chart-status']").TextContent);
    }

    [Fact]
    public void Chart_LiveStatusIsOnlyRenderedWithTheTooltip()
    {
        var cut = RenderChart(parameters => parameters.Add(chart => chart.ShowTooltip, false));

        Assert.Empty(cut.FindAll("[data-slot='chart-status']"));
    }

    private IRenderedComponent<Chart> RenderChart(
        Action<ComponentParameterCollectionBuilder<Chart>>? configure = null) =>
        Render<Chart>(parameters =>
        {
            parameters.Add(chart => chart.Data, Months);
            parameters.Add(chart => chart.Series, Series());
            configure?.Invoke(parameters);
        });

    private static ChartSeries[] Series() =>
    [
        new() { DataKey = "sales", Label = "Sales" },
        new() { DataKey = "revenue", Label = "Revenue" },
    ];

    private static string[] Tokens(string? classes) =>
        classes?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
}
