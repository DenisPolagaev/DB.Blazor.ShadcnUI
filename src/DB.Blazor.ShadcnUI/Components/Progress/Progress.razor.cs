using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Progress : ShadcnComponent
{
    /// <summary>Current value. <c>null</c> renders an indeterminate track with no progress, like Radix.</summary>
    [Parameter] public double? Value { get; set; }

    /// <summary>Upper bound, 100 by default (Radix <c>max</c>).</summary>
    [Parameter] public double Max { get; set; } = 100;

    /// <summary>Indicator geometry: the shadcn bar (<c>Line</c>, default), a ring or a half-circle gauge.</summary>
    [Parameter] public ProgressShape Shape { get; set; } = ProgressShape.Line;

    /// <summary>Renders the rounded percentage in the middle of <c>Circle</c> and <c>Gauge</c>.</summary>
    [Parameter] public bool ShowValue { get; set; }

    /// <summary>SVG stroke width of the ring/arc, 8 by default. Ignored by <c>Line</c>.</summary>
    [Parameter] public double Thickness { get; set; } = 8;

    /// <summary>Width and height of the square SVG in pixels, 64 by default. Ignored by <c>Line</c>.</summary>
    [Parameter] public double Size { get; set; } = 64;

    /// <summary>
    /// Accessible name of the progress bar. When <c>null</c> (the default) the localized
    /// "Progress" string is used; the <c>aria-valuenow/min/max</c> contract is unchanged.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>The single 0..1 progress fraction shared by every geometry; <c>null</c> is indeterminate.</summary>
    private double? Fraction => Value is double value
        ? Max <= 0d ? 0d : Math.Clamp(value / Max, 0d, 1d)
        : null;

    private string MaxValueText => Max.ToString(CultureInfo.InvariantCulture);

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Progress");

    private string? ValueText => Value?.ToString(CultureInfo.InvariantCulture);

    private string? ShapeAttribute => Shape == ProgressShape.Line ? null : Shape.ToDataValue();

    private string? Classes => Shape == ProgressShape.Line
        ? MergeClass("cn-progress relative flex w-full items-center overflow-x-hidden")
        : MergeClass("relative inline-flex shrink-0 items-center justify-center");

    private string? RootStyle => Shape == ProgressShape.Line
        ? Style
        : StyleWith($"width: {SizeText}px", $"height: {SizeText}px");

    private string? IndicatorStyle
    {
        get
        {
            var percentage = (Fraction ?? 0d) * 100d;
            var offset = (100d - percentage).ToString("0.###", CultureInfo.InvariantCulture);
            // StyleWith would prepend the root Style, so a consumer width/background would also
            // size/paint the fill: the indicator style is the transform only.
            return $"transform: translateX(-{offset}%)";
        }
    }

    /// <summary>The rounded percentage shown by <see cref="ShowValue"/>; <c>null</c> when indeterminate.</summary>
    private string? ValueLabel => Fraction is double fraction
        ? string.Concat(
            Math.Round(fraction * 100d, MidpointRounding.AwayFromZero).ToString("0", ShadcnLocalizer.CurrentCulture),
            "%")
        : null;

    private double EffectiveSize => Math.Max(0d, Size);

    private double EffectiveThickness => Math.Max(0d, Thickness);

    private double Radius => Math.Max(0d, (EffectiveSize - EffectiveThickness) / 2d);

    private double Center => EffectiveSize / 2d;

    private double Circumference => 2d * Math.PI * Radius;

    /// <summary>Length of the 180° gauge arc drawn by <see cref="GaugePath"/>.</summary>
    private double ArcLength => Math.PI * Radius;

    private string SizeText => Number(EffectiveSize);

    private string ThicknessText => Number(EffectiveThickness);

    private string CenterText => Number(Center);

    private string RadiusText => Number(Radius);

    private string CircleDashArrayText => Number(Circumference);

    private string CircleDashOffsetText => Number(Fraction is double fraction
        ? Circumference * (1d - fraction)
        : Circumference);

    private string GaugeDashArrayText => Number(ArcLength);

    private string GaugeDashOffsetText => Number(Fraction is double fraction
        ? ArcLength * (1d - fraction)
        : ArcLength);

    /// <summary>A clockwise (screen coordinates) semicircle from the left point over the top to the right.</summary>
    private string GaugePath => string.Concat(
        "M ", Number(Center - Radius), " ", CenterText,
        " A ", RadiusText, " ", RadiusText, " 0 0 1 ", Number(Center + Radius), " ", CenterText);

    /// <summary>DiceUI's gauge value text: the middle of the arc, not the middle of the square SVG.</summary>
    private string GaugeValueStyle => string.Concat(
        "position: absolute; left: 50%; top: ", Number(Center - (Radius / 2d)), "px; transform: translate(-50%, -50%)");

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
