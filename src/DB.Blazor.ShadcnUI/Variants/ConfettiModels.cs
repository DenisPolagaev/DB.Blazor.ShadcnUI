namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The particle shape a <see cref="Confetti"/> burst can draw.</summary>
public enum ConfettiShape
{
    /// <summary>A small rotated square (the canvas-confetti default).</summary>
    Square,

    /// <summary>A filled circle.</summary>
    Circle,

    /// <summary>A five-point star.</summary>
    Star,
}

/// <summary>
/// The canvas-relative origin of a <see cref="Confetti"/> burst. <c>(0, 0)</c> is the top-left
/// corner, <c>(1, 1)</c> the bottom-right; upstream calls the pair <c>{ x, y }</c>.
/// </summary>
/// <param name="X">Horizontal fraction, clamped to 0..1.</param>
/// <param name="Y">Vertical fraction, clamped to 0..1.</param>
public sealed record ConfettiOrigin(double X = 0.5, double Y = 0.5);

/// <summary>Maps <see cref="ConfettiShape"/> onto the strings the browser module understands.</summary>
public static class ConfettiShapeNames
{
    /// <summary><see cref="ConfettiShape"/> to <c>square</c>/<c>circle</c>/<c>star</c>.</summary>
    public static string ToDataValue(this ConfettiShape shape) => shape switch
    {
        ConfettiShape.Circle => "circle",
        ConfettiShape.Star => "star",
        _ => "square",
    };
}
