namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Geometry of the <see cref="Progress"/> indicator.</summary>
/// <remarks>
/// <c>Line</c> is shadcn/ui's progress: a horizontal bar whose indicator is translated by the
/// remaining percentage. <c>Circle</c> and <c>Gauge</c> port DiceUI's
/// <c>CircularProgress</c>/<c>Gauge</c>: an SVG track plus an indicator ring/arc driven by
/// <c>stroke-dasharray</c>/<c>stroke-dashoffset</c>.
/// </remarks>
public enum ProgressShape
{
    /// <summary>The shadcn/ui horizontal bar (default).</summary>
    Line,

    /// <summary>A full circular ring.</summary>
    Circle,

    /// <summary>A half-circle (180°) gauge arc.</summary>
    Gauge,
}

/// <summary>Maps <see cref="ProgressShape"/> onto the value rendered into <c>data-shape</c>.</summary>
public static class ProgressShapeNames
{
    /// <summary><c>ProgressShape</c> → <c>data-shape</c>.</summary>
    public static string ToDataValue(this ProgressShape value) => value switch
    {
        ProgressShape.Circle => "circle",
        ProgressShape.Gauge => "gauge",
        _ => "line",
    };
}
