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

    /// <summary>
    /// The classic "nice numbers" helper (Graphics Gems / d3-style): rounds a rough range up to
    /// 1, 2, 5 or 10 times a power of ten.
    /// </summary>
    /// <param name="range">A rough value, typically <c>max / tickCount</c>.</param>
    /// <param name="round"><see langword="true"/> to round to the nearest nice number; otherwise round up.</param>
    public static double NiceNum(double range, bool round)
    {
        if (!double.IsFinite(range) || range <= 0)
        {
            return 1;
        }

        var exponent = Math.Floor(Math.Log10(range));
        var fraction = range / Math.Pow(10, exponent);
        var niceFraction = round
            ? fraction < 1.5 ? 1 : fraction < 3 ? 2 : fraction < 7 ? 5 : 10
            : fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 5 ? 5 : 10;

        return niceFraction * Math.Pow(10, exponent);
    }

    /// <summary>An axis domain: the nice minimum and maximum, the step and the tick values.</summary>
    internal readonly record struct Axis(
        double NiceMin,
        double NiceMax,
        double Step,
        IReadOnlyList<double> Ticks);

    /// <summary>
    /// Builds a linear <c>0..max</c> axis with four or five intervals of a nice step.
    /// </summary>
    /// <param name="max">The largest value the data produces; non-positive values give the <c>0..1</c> axis.</param>
    public static Axis BuildAxis(double max) => BuildAxis(0, max, null);

    /// <summary>
    /// Builds a linear <paramref name="min"/>..<paramref name="max"/> axis with a nice step and a
    /// tick per interval. A negative minimum (a bar chart of negative values) extends the domain
    /// below zero and keeps zero on a tick.
    /// </summary>
    /// <param name="min">The smallest value the data produces; clamped to <c>0</c> when positive.</param>
    /// <param name="max">The largest value the data produces.</param>
    /// <param name="tickCount">Recharts' <c>tickCount</c>; <see langword="null"/> asks for four intervals.</param>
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

        if (min == 0 && max == 0)
        {
            return new Axis(0, 1, 1, new double[] { 0, 1 });
        }

        var intervalsRequest = tickCount is int count && count > 1 ? count - 1 : 4;
        var range = max - min;
        var step = NiceNum(range / intervalsRequest, round: true);
        if (!double.IsFinite(step) || step <= 0)
        {
            step = 1;
        }

        var niceMin = Math.Round(Math.Floor(min / step) * step, 10);
        var niceMax = Math.Round(Math.Ceiling(max / step) * step, 10);
        if (!double.IsFinite(niceMin))
        {
            niceMin = min;
        }

        if (!double.IsFinite(niceMax) || niceMax <= niceMin)
        {
            // Overflow at the very top of the double range: keep the data domain, never divide by
            // a non-finite range.
            return new Axis(min, max, Math.Max(max - min, double.Epsilon), new double[] { min, max });
        }

        var intervals = (int)Math.Round((niceMax - niceMin) / step);
        if (intervals is < 1 or > 12)
        {
            intervals = intervalsRequest;
            step = (niceMax - niceMin) / intervals;
        }

        var ticks = new double[intervals + 1];
        for (var i = 0; i <= intervals; i++)
        {
            ticks[i] = Math.Round(niceMin + (i * step), 10);
        }

        return new Axis(niceMin, niceMax, step, ticks);
    }

    /// <summary>Formats an axis tick label; small steps keep their significant digits.</summary>
    public static string TickLabel(double value) =>
        double.IsFinite(value) ? value.ToString("0.######", CultureInfo.InvariantCulture) : "0";

    /// <summary>
    /// Builds an SVG sector path: an outer arc, an optional inner arc (a doughnut hole) and the two
    /// radial edges. Angles are degrees clockwise from twelve o'clock; a full circle is emitted as
    /// two 180° arcs so a single 100 % slice still renders.
    /// </summary>
    /// <param name="cx">The center X.</param>
    /// <param name="cy">The center Y.</param>
    /// <param name="outerRadius">The outer radius.</param>
    /// <param name="innerRadius">The inner radius; <c>0</c> gives a pie, a positive value a doughnut.</param>
    /// <param name="startDegrees">The start angle, clockwise from twelve o'clock.</param>
    /// <param name="sweepDegrees">The sweep; clamped to <c>0..360</c>.</param>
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
            var outerStart = Polar(cx, cy, outer, startDegrees);
            var outerHalf = Polar(cx, cy, outer, startDegrees + 180);
            var outerText = $"{Number(outerStart.X)},{Number(outerStart.Y)}";
            var outerHalfText = $"{Number(outerHalf.X)},{Number(outerHalf.Y)}";
            var outerRadiusText = Number(outer);

            if (inner <= 0)
            {
                return $"M {outerText} A {outerRadiusText} {outerRadiusText} 0 1 1 {outerHalfText} " +
                       $"A {outerRadiusText} {outerRadiusText} 0 1 1 {outerText} Z";
            }

            var innerStart = Polar(cx, cy, inner, startDegrees);
            var innerHalf = Polar(cx, cy, inner, startDegrees + 180);
            var innerText = $"{Number(innerStart.X)},{Number(innerStart.Y)}";
            var innerHalfText = $"{Number(innerHalf.X)},{Number(innerHalf.Y)}";
            var innerRadiusText = Number(inner);

            return $"M {outerText} A {outerRadiusText} {outerRadiusText} 0 1 1 {outerHalfText} " +
                   $"A {outerRadiusText} {outerRadiusText} 0 1 1 {outerText} " +
                   $"L {innerText} A {innerRadiusText} {innerRadiusText} 0 1 0 {innerHalfText} " +
                   $"A {innerRadiusText} {innerRadiusText} 0 1 0 {innerText} Z";
        }

        var startOuter = Polar(cx, cy, outer, startDegrees);
        var endOuter = Polar(cx, cy, outer, startDegrees + sweep);
        var largeArc = sweep > 180 ? 1 : 0;
        var radiusText = Number(outer);
        var startOuterText = $"{Number(startOuter.X)},{Number(startOuter.Y)}";
        var endOuterText = $"{Number(endOuter.X)},{Number(endOuter.Y)}";

        if (inner <= 0)
        {
            return $"M {Number(cx)},{Number(cy)} L {startOuterText} " +
                   $"A {radiusText} {radiusText} 0 {largeArc} 1 {endOuterText} Z";
        }

        var startInner = Polar(cx, cy, inner, startDegrees);
        var endInner = Polar(cx, cy, inner, startDegrees + sweep);
        var innerRadiusText2 = Number(inner);

        return $"M {startOuterText} A {radiusText} {radiusText} 0 {largeArc} 1 {endOuterText} " +
               $"L {Number(endInner.X)},{Number(endInner.Y)} " +
               $"A {innerRadiusText2} {innerRadiusText2} 0 {largeArc} 0 " +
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
}
