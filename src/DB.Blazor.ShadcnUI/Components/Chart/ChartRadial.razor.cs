using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The port's replacement for a Recharts <c>RadialBarChart</c> with one <c>RadialBar</c> and a
/// background: a ring sector that grows with <see cref="Value"/>, with a centered value label.
/// </summary>
/// <remarks>
/// The drawing uses a fixed <c>200 × 200</c> coordinate system that scales to the container. The
/// domain is <c>0..<see cref="MaxValue"/></c>; when the maximum is omitted the same "nice" axis as
/// <see cref="Chart"/> is used.
/// </remarks>
public partial class ChartRadial : ShadcnComponent
{
    private const double CenterX = 100;
    private const double CenterY = 100;

    /// <summary>The value the arc represents.</summary>
    [Parameter, EditorRequired]
    public double Value { get; set; }

    /// <summary>The value at the end of the arc; a nice maximum derived from <see cref="Value"/> by default.</summary>
    [Parameter]
    public double? MaxValue { get; set; }

    /// <summary>The fill of the value arc.</summary>
    [Parameter]
    public string Color { get; set; } = "var(--chart-2)";

    /// <summary>The inner radius of the ring in the <c>200 × 200</c> coordinate system.</summary>
    [Parameter]
    public double InnerRadius { get; set; } = 64;

    /// <summary>The outer radius of the ring in the <c>200 × 200</c> coordinate system.</summary>
    [Parameter]
    public double OuterRadius { get; set; } = 94;

    /// <summary>The sweep of a full value, in degrees clockwise from twelve o'clock (Recharts' <c>endAngle</c>).</summary>
    [Parameter]
    public double EndAngle { get; set; } = 100;

    /// <summary>The angle the arc starts at, in degrees clockwise from twelve o'clock.</summary>
    [Parameter]
    public double StartAngle { get; set; }

    /// <summary>The bold value drawn in the middle.</summary>
    [Parameter]
    public string? CenterLabel { get; set; }

    /// <summary>The muted caption under <see cref="CenterLabel"/>.</summary>
    [Parameter]
    public string? CenterDescription { get; set; }

    /// <summary>The <c>aria-label</c> of the ring's <c>svg</c> (it always has <c>role="img"</c>).</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    private string? RootClasses => MergeClass("relative flex h-full w-full flex-col");

    private double Maximum => MaxValue is { } max && double.IsFinite(max) && max > 0
        ? max
        : ChartGeometry.BuildAxis(Value).NiceMax;

    private string BackgroundPath =>
        ChartGeometry.Sector(CenterX, CenterY, OuterRadius, InnerRadius, 0, 360);

    private string? ValuePath
    {
        get
        {
            if (!double.IsFinite(Value) || Value <= 0 || Maximum <= 0)
            {
                return null;
            }

            var sweep = Math.Clamp(Value / Maximum, 0, 1) * Math.Clamp(EndAngle, 0, 360);
            return ChartGeometry.Sector(CenterX, CenterY, OuterRadius, InnerRadius, StartAngle, sweep);
        }
    }

    /// <summary>The centered SVG <c>text</c>, built as markup because Razor reserves the <c>text</c> tag.</summary>
    internal MarkupString? CenterLabelMarkup
    {
        get
        {
            if (string.IsNullOrEmpty(CenterLabel) && string.IsNullOrEmpty(CenterDescription))
            {
                return null;
            }

            var value = System.Net.WebUtility.HtmlEncode(CenterLabel ?? string.Empty);
            var description = System.Net.WebUtility.HtmlEncode(CenterDescription ?? string.Empty);
            var text = new System.Text.StringBuilder();
            text.Append("<text data-slot=\"chart-radial-label\" x=\"")
                .Append(ChartGeometry.Number(CenterX))
                .Append("\" y=\"")
                .Append(ChartGeometry.Number(CenterY))
                .Append("\" text-anchor=\"middle\" dominant-baseline=\"middle\">");
            if (value.Length > 0)
            {
                text.Append("<tspan x=\"")
                    .Append(ChartGeometry.Number(CenterX))
                    .Append("\" y=\"")
                    .Append(ChartGeometry.Number(CenterY))
                    .Append("\" class=\"fill-foreground text-4xl font-bold\">")
                    .Append(value)
                    .Append("</tspan>");
            }

            if (description.Length > 0)
            {
                text.Append("<tspan x=\"")
                    .Append(ChartGeometry.Number(CenterX))
                    .Append("\" y=\"")
                    .Append(ChartGeometry.Number(CenterY + 24))
                    .Append("\" class=\"fill-muted-foreground\">")
                    .Append(description)
                    .Append("</tspan>");
            }

            text.Append("</text>");
            return new MarkupString(text.ToString());
        }
    }
}
