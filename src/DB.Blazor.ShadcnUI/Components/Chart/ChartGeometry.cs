using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The pure geometry of the chart engine: a "nice" linear Y scale, invariant SVG number formatting
/// and pie sector paths with real <c>A</c> commands.
/// </summary>
/// <remarks>
/// The TypeScript source delegates all of this to Recharts. The port owns it so that a chart is a
/// real chart: finite paths for empty data, nice tick values instead of flooring the maximum, and
/// pie arcs that add up to exactly 360°.
/// </remarks>
internal static class ChartGeometry
{
    /// <summary>Formats a coordinate for an SVG attribute, invariant and never <c>NaN</c>.</summary>
    public static string Number(double value) =>
        double.IsFinite(value) ? value.ToString("0.###", CultureInfo.InvariantCulture) : "0";

    /// <summary>An axis domain: the nice minimum and maximum, the step and the tick values.</summary>
    internal readonly record struct Axis(
        double NiceMin,
        double NiceMax,
        double Step,
        IReadOnlyList<double> Ticks);

    /// <summary>
    /// Builds a linear <c>0..max</c> axis with Recharts' nice tick selection.
    /// </summary>
    /// <param name="max">The largest value the data produces.</param>
    public static Axis BuildAxis(double max) => BuildAxis(0, max, null);

    /// <summary>
    /// Builds a linear <paramref name="min"/>..<paramref name="max"/> axis with the same adaptive
    /// nice-tick algorithm Recharts uses (<c>getNiceTickValues</c> / <c>getAdaptiveStep</c>). A
    /// negative minimum (a bar chart of negative values) extends the domain below zero and keeps
    /// zero on a tick.
    /// </summary>
    /// <param name="min">The smallest value the data produces; clamped to <c>0</c> when positive.</param>
    /// <param name="max">The largest value the data produces.</param>
    /// <param name="tickCount">Recharts' <c>tickCount</c>; <see langword="null"/> uses Recharts' default of five.</param>
    public static Axis BuildAxis(double min, double max, int? tickCount)
    {
        if (!double.IsFinite(min))
        {
            min = 0;
        }

        if (!double.IsFinite(max))
        {
            max = 0;
        }

        if (min > 0)
        {
            min = 0;
        }

        if (max < 0)
        {
            max = 0;
        }

        var count = tickCount is int requested && requested > 1 ? requested : 5;

        if (min == 0 && max == 0)
        {
            // getTickOfSingleValue(0, count): a unit step from zero.
            var zeros = new double[count];
            for (var i = 0; i < count; i++)
            {
                zeros[i] = i;
            }

            return new Axis(0, count - 1, 1, zeros);
        }

        var (step, tickMin, tickMax) = CalculateStep(min, max, count, allowDecimals: true, correctionFactor: 0);
        if (!double.IsFinite(step) || step <= 0 || !double.IsFinite(tickMin) || !double.IsFinite(tickMax) || tickMax <= tickMin)
        {
            // Overflow at the very top of the double range: keep the data domain, never divide by
            // a non-finite range.
            return new Axis(min, max, Math.Max(max - min, double.Epsilon), new double[] { min, max });
        }

        var intervals = (int)Math.Round((tickMax - tickMin) / step, MidpointRounding.AwayFromZero);
        if (intervals is < 1 or > 10_000)
        {
            intervals = Math.Max(1, count - 1);
            step = (tickMax - tickMin) / intervals;
        }

        var ticks = new double[intervals + 1];
        for (var i = 0; i <= intervals; i++)
        {
            ticks[i] = Math.Round(tickMin + (i * step), 10);
        }

        if (ticks[^1] != Math.Round(tickMax, 10))
        {
            ticks[^1] = Math.Round(tickMax, 10);
        }

        return new Axis(ticks[0], ticks[^1], Math.Round(step, 10), ticks);
    }

    /// <summary>Recharts' <c>getDigitCount</c>: the decimal order of a number.</summary>
    private static int GetDigitCount(double value) =>
        value == 0 ? 1 : (int)Math.Floor(Math.Log10(Math.Abs(value))) + 1;

    /// <summary>
    /// Recharts' <c>getAdaptiveStep</c>: rounds the rough step up to a human-friendly interval
    /// (0.1, 0.15, 0.2, 0.25, … of the next power of ten).
    /// </summary>
    private static double AdaptiveStep(double roughStep, bool allowDecimals, int correctionFactor)
    {
        if (!double.IsFinite(roughStep) || roughStep <= 0)
        {
            return 0;
        }

        var digitCount = GetDigitCount(roughStep);
        var digitCountValue = Math.Pow(10, digitCount);
        var stepRatio = roughStep / digitCountValue;
        var stepRatioScale = digitCount != 1 ? 0.05 : 0.1;
        var amendStepRatio = (Math.Ceiling(stepRatio / stepRatioScale) + correctionFactor) * stepRatioScale;
        var formatStep = amendStepRatio * digitCountValue;
        return allowDecimals ? formatStep : Math.Ceiling(formatStep);
    }

    /// <summary>
    /// Recharts' <c>calculateStep</c>: the adaptive step and the nice bounds whose tick count is
    /// <paramref name="tickCount"/>.
    /// </summary>
    private static (double Step, double TickMin, double TickMax) CalculateStep(
        double min,
        double max,
        int tickCount,
        bool allowDecimals,
        int correctionFactor)
    {
        if (!double.IsFinite((max - min) / (tickCount - 1)))
        {
            return (0, 0, 0);
        }

        // An interval with 0 strictly inside it gets a tick at 0 plus one on either side, so fewer
        // than three ticks never fit and the correction below would recurse forever.
        var count = min < 0 && max > 0 ? Math.Max(tickCount, 3) : tickCount;
        var step = AdaptiveStep((max - min) / (count - 1), allowDecimals, correctionFactor);
        if (step <= 0)
        {
            return (0, 0, 0);
        }

        var middle = min <= 0 && max >= 0 ? 0 : (min + max) / 2;
        if (!(min <= 0 && max >= 0))
        {
            middle -= middle % step;
        }

        var belowCount = (int)Math.Ceiling((middle - min) / step);
        var upCount = (int)Math.Ceiling((max - middle) / step);
        var scaleCount = belowCount + upCount + 1;

        if (scaleCount > count)
        {
            return CalculateStep(min, max, count, allowDecimals, correctionFactor + 1);
        }

        if (scaleCount < count)
        {
            if (max > 0)
            {
                upCount += count - scaleCount;
            }
            else
            {
                belowCount += count - scaleCount;
            }
        }

        return (step, middle - (belowCount * step), middle + (upCount * step));
    }

    /// <summary>Formats an axis tick label; small steps keep their significant digits.</summary>
    public static string TickLabel(double value) =>
        double.IsFinite(value) ? value.ToString("0.######", ShadcnLocalizer.CurrentCulture) : "0";

    /// <summary>
    /// Builds an SVG sector path: an outer arc, an optional inner arc (a doughnut hole) and the two
    /// radial edges. Angles follow Recharts' polar convention — degrees counter-clockwise from three
    /// o'clock — which is also what <c>Pie</c> and <c>RadialBarChart</c> use; a full circle is emitted
    /// as two 180° arcs so a single 100 % slice still renders.
    /// </summary>
    /// <param name="cx">The center X.</param>
    /// <param name="cy">The center Y.</param>
    /// <param name="outerRadius">The outer radius.</param>
    /// <param name="innerRadius">The inner radius; <c>0</c> gives a pie, a positive value a doughnut.</param>
    /// <param name="startDegrees">The start angle, counter-clockwise from three o'clock.</param>
    /// <param name="sweepDegrees">The sweep, counter-clockwise; clamped to <c>0..360</c>.</param>
    public static string Sector(double cx, double cy, double outerRadius, double innerRadius, double startDegrees, double sweepDegrees)
    {
        var sweep = Math.Clamp(sweepDegrees, 0, 360);
        if (!double.IsFinite(sweep) || sweep <= 0.0001 || !double.IsFinite(outerRadius) || outerRadius <= 0)
        {
            return string.Empty;
        }

        var outer = Math.Round(outerRadius, 10);
        var inner = double.IsFinite(innerRadius)
            ? Math.Clamp(innerRadius, 0, outer * 0.99)
            : 0;

        if (sweep >= 359.9999)
        {
            var outerStart = PolarRecharts(cx, cy, outer, startDegrees);
            var outerHalf = PolarRecharts(cx, cy, outer, startDegrees + 180);
            var outerText = $"{Number(outerStart.X)},{Number(outerStart.Y)}";
            var outerHalfText = $"{Number(outerHalf.X)},{Number(outerHalf.Y)}";
            var outerRadiusText = Number(outer);

            if (inner <= 0)
            {
                // Sweep flag 0 draws counter-clockwise, like Recharts' full-circle sector.
                return $"M {outerText} A {outerRadiusText} {outerRadiusText} 0 1 0 {outerHalfText} " +
                       $"A {outerRadiusText} {outerRadiusText} 0 1 0 {outerText} Z";
            }

            var innerStart = PolarRecharts(cx, cy, inner, startDegrees);
            var innerHalf = PolarRecharts(cx, cy, inner, startDegrees + 180);
            var innerText = $"{Number(innerStart.X)},{Number(innerStart.Y)}";
            var innerHalfText = $"{Number(innerHalf.X)},{Number(innerHalf.Y)}";
            var innerRadiusText = Number(inner);

            // The hole is wound the other way (sweep flag 1) so nonzero fill cuts it out.
            return $"M {outerText} A {outerRadiusText} {outerRadiusText} 0 1 0 {outerHalfText} " +
                   $"A {outerRadiusText} {outerRadiusText} 0 1 0 {outerText} " +
                   $"L {innerText} A {innerRadiusText} {innerRadiusText} 0 1 1 {innerHalfText} " +
                   $"A {innerRadiusText} {innerRadiusText} 0 1 1 {innerText} Z";
        }

        var startOuter = PolarRecharts(cx, cy, outer, startDegrees);
        var endOuter = PolarRecharts(cx, cy, outer, startDegrees + sweep);
        var largeArc = sweep > 180 ? 1 : 0;
        var radiusText = Number(outer);
        var startOuterText = $"{Number(startOuter.X)},{Number(startOuter.Y)}";
        var endOuterText = $"{Number(endOuter.X)},{Number(endOuter.Y)}";

        if (inner <= 0)
        {
            return $"M {Number(cx)},{Number(cy)} L {startOuterText} " +
                   $"A {radiusText} {radiusText} 0 {largeArc} 0 {endOuterText} Z";
        }

        var startInner = PolarRecharts(cx, cy, inner, startDegrees);
        var endInner = PolarRecharts(cx, cy, inner, startDegrees + sweep);
        var innerRadiusText2 = Number(inner);

        return $"M {startOuterText} A {radiusText} {radiusText} 0 {largeArc} 0 {endOuterText} " +
               $"L {Number(endInner.X)},{Number(endInner.Y)} " +
               $"A {innerRadiusText2} {innerRadiusText2} 0 {largeArc} 1 " +
               $"{Number(startInner.X)},{Number(startInner.Y)} Z";
    }

    /// <summary>A point in SVG coordinates.</summary>
    internal readonly record struct Point(double X, double Y);

    /// <summary>A point on a circle; <paramref name="degrees"/> runs clockwise from twelve o'clock.</summary>
    public static Point Polar(double cx, double cy, double radius, double degrees)
    {
        var radians = (degrees - 90) * Math.PI / 180;
        return new Point(cx + radius * Math.Cos(radians), cy + radius * Math.Sin(radians));
    }

    /// <summary>
    /// A point on a circle in Recharts' polar convention: <paramref name="degrees"/> runs
    /// counter-clockwise from three o'clock, so <c>0</c> is the right edge, <c>90</c> the top.
    /// </summary>
    public static Point PolarRecharts(double cx, double cy, double radius, double degrees)
    {
        var radians = degrees * Math.PI / 180;
        return new Point(cx + radius * Math.Cos(radians), cy - radius * Math.Sin(radians));
    }
}
