using Bunit;
using DB.Blazor.ShadcnUI.Components;
using System.Globalization;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="ProgressShape"/> contract: <c>Line</c> keeps the shadcn/ui bar markup, while
/// <c>Circle</c> and <c>Gauge</c> render the DiceUI SVG geometry (track + indicator,
/// <c>stroke-dasharray</c>/<c>stroke-dashoffset</c>) driven by a single 0..1 fraction. The
/// <c>role="progressbar"</c>/<c>aria-value*</c> contract stays on the root for every shape.
/// </summary>
public class ProgressShapesTests : BunitContext
{
    private const double DefaultSize = 64d;
    private const double DefaultThickness = 8d;

    [Fact]
    public void DefaultShape_KeepsTheShadcnLineMarkup()
    {
        var cut = Render<Progress>(parameters => parameters.Add(p => p.Value, 25));

        var root = cut.Find("[data-slot='progress']");
        Assert.Equal("progressbar", root.GetAttribute("role"));
        Assert.Null(root.GetAttribute("data-shape"));
        Assert.Empty(cut.FindAll("svg"));

        var indicator = cut.Find("[data-slot='progress-indicator']");
        Assert.Equal("div", indicator.TagName.ToLowerInvariant());
        Assert.Contains("translateX(-75%)", indicator.GetAttribute("style"));
        Assert.Contains("cn-progress", Tokens(root.ClassName));
    }

    [Fact]
    public void Circle_RendersTheTrackAndIndicatorRings()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Circle)
            .Add(p => p.Value, 25));

        var svg = cut.Find("svg[data-slot='progress-svg']");
        Assert.Equal("true", svg.GetAttribute("aria-hidden"));
        Assert.Contains("rotate(-90deg)", svg.GetAttribute("style"));

        Assert.Equal(2, cut.FindAll("svg circle").Count);

        var track = cut.Find("circle[data-slot='progress-track']");
        var indicator = cut.Find("circle[data-slot='progress-indicator']");
        Assert.Contains("stroke-muted", Tokens(track.ClassName));
        Assert.Contains("stroke-primary", Tokens(indicator.ClassName));
        Assert.Equal("round", indicator.GetAttribute("stroke-linecap"));

        var circumference = Circumference();
        Assert.Equal(Number(circumference), indicator.GetAttribute("stroke-dasharray"));
        Assert.Equal(Number(circumference * 0.75d), indicator.GetAttribute("stroke-dashoffset"));
    }

    [Fact]
    public void Gauge_RendersTheArcAndTheHalfDashOffset()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Gauge)
            .Add(p => p.Value, 50));

        var svg = cut.Find("svg[data-slot='progress-svg']");
        Assert.Equal("true", svg.GetAttribute("aria-hidden"));
        Assert.Empty(cut.FindAll("svg circle"));

        var paths = cut.FindAll("svg path");
        Assert.Equal(2, paths.Count);

        var indicator = cut.Find("path[data-slot='progress-indicator']");
        Assert.Equal("round", indicator.GetAttribute("stroke-linecap"));
        Assert.Contains("stroke-primary", Tokens(indicator.ClassName));

        var arcLength = Math.PI * Radius();
        Assert.Equal(Number(arcLength), indicator.GetAttribute("stroke-dasharray"));
        Assert.Equal(Number(arcLength / 2d), indicator.GetAttribute("stroke-dashoffset"));
    }

    [Theory]
    [InlineData(0d, 1d)]
    [InlineData(100d, 0d)]
    public void Circle_HandlesBothEdges(double value, double remainingFraction)
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Circle)
            .Add(p => p.Value, value));

        var indicator = cut.Find("circle[data-slot='progress-indicator']");
        Assert.Equal(Number(Circumference() * remainingFraction), indicator.GetAttribute("stroke-dashoffset"));
    }

    [Fact]
    public void Max_ScalesTheFraction()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Circle)
            .Add(p => p.Value, 50)
            .Add(p => p.Max, 200)
            .Add(p => p.ShowValue, true));

        var indicator = cut.Find("circle[data-slot='progress-indicator']");
        Assert.Equal(Number(Circumference() * 0.75d), indicator.GetAttribute("stroke-dashoffset"));
        Assert.Equal("25%", cut.Find("[data-slot='progress-value']").TextContent.Trim());
    }

    [Fact]
    public void NullValue_IsIndeterminateAndDrawsNoProgress()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Circle)
            .Add(p => p.ShowValue, true));

        var indicator = cut.Find("circle[data-slot='progress-indicator']");
        Assert.Equal(
            indicator.GetAttribute("stroke-dasharray"),
            indicator.GetAttribute("stroke-dashoffset"));
        Assert.Null(cut.Find("[data-slot='progress']").GetAttribute("aria-valuenow"));
        Assert.Empty(cut.FindAll("[data-slot='progress-value']"));
    }

    [Fact]
    public void ShowValue_RendersTheRoundedPercentageInTheMiddle()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Gauge)
            .Add(p => p.Value, 25)
            .Add(p => p.ShowValue, true));

        var value = cut.Find("[data-slot='progress-value']");
        Assert.Equal("25%", value.TextContent.Trim());
        Assert.Contains("absolute", Tokens(value.ClassName));
        Assert.Contains("text-muted-foreground", Tokens(value.ClassName));
    }

    [Theory]
    [InlineData(ProgressShape.Line)]
    [InlineData(ProgressShape.Circle)]
    [InlineData(ProgressShape.Gauge)]
    public void EveryShape_KeepsTheAriaContractOnTheRoot(ProgressShape shape)
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, shape)
            .Add(p => p.Value, 40)
            .Add(p => p.Max, 200));

        var root = cut.Find("[data-slot='progress']");
        Assert.Equal("progressbar", root.GetAttribute("role"));
        Assert.Equal("0", root.GetAttribute("aria-valuemin"));
        Assert.Equal("200", root.GetAttribute("aria-valuemax"));
        Assert.Equal("40", root.GetAttribute("aria-valuenow"));
        Assert.Equal("40", root.GetAttribute("data-value"));
        Assert.Equal("200", root.GetAttribute("data-max"));
    }

    [Fact]
    public void SizeAndThickness_FlowIntoTheSvgGeometry()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Circle)
            .Add(p => p.Value, 50)
            .Add(p => p.Size, 120d)
            .Add(p => p.Thickness, 12d));

        var svg = cut.Find("svg[data-slot='progress-svg']");
        Assert.Equal("120", svg.GetAttribute("width"));
        Assert.Equal("120", svg.GetAttribute("height"));
        Assert.Equal("0 0 120 120", svg.GetAttribute("viewBox") ?? svg.GetAttribute("viewbox"));

        var indicator = cut.Find("circle[data-slot='progress-indicator']");
        Assert.Equal("54", indicator.GetAttribute("r"));
        Assert.Equal("12", indicator.GetAttribute("stroke-width"));
        Assert.Contains("width: 120px", cut.Find("[data-slot='progress']").GetAttribute("style"));
    }

    [Fact]
    public void Gauge_PathIsAHalfCircleFromLeftToRight()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Gauge)
            .Add(p => p.Value, 10));

        var indicator = cut.Find("path[data-slot='progress-indicator']");
        Assert.Equal("M 4 32 A 28 28 0 0 1 60 32", indicator.GetAttribute("d"));
    }

    [Fact]
    public void NonPositiveMax_ClampsToAnEmptyRing()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Shape, ProgressShape.Circle)
            .Add(p => p.Value, 75)
            .Add(p => p.Max, 0));

        var indicator = cut.Find("circle[data-slot='progress-indicator']");
        Assert.Equal(Number(Circumference()), indicator.GetAttribute("stroke-dashoffset"));
        Assert.Equal("0", cut.Find("[data-slot='progress']").GetAttribute("aria-valuemax"));
    }

    private static double Radius(double size = DefaultSize, double thickness = DefaultThickness) =>
        Math.Max(0d, (size - thickness) / 2d);

    private static double Circumference(double size = DefaultSize, double thickness = DefaultThickness) =>
        2d * Math.PI * Radius(size, thickness);

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string[] Tokens(string? className) =>
        (className ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
