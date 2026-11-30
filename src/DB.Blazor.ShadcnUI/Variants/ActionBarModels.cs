namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Which side of the selection (or the viewport, in explicit mode) the bar floats on.</summary>
public enum ActionBarPosition
{
    /// <summary><c>top</c>: above the selection rect, or pinned to the top of the viewport.</summary>
    Top,

    /// <summary><c>bottom</c>: below the selection rect, or pinned to the bottom of the viewport.</summary>
    Bottom,
}

/// <summary>Maps <see cref="ActionBarPosition"/> onto the <c>data-position</c> strings.</summary>
public static class ActionBarNames
{
    /// <summary><c>ActionBarPosition</c> → <c>data-position</c>.</summary>
    public static string ToDataValue(this ActionBarPosition value) =>
        value == ActionBarPosition.Bottom ? "bottom" : "top";
}

/// <summary>A viewport-space rectangle reported by the browser for a text selection.</summary>
/// <param name="X">Left edge, in CSS pixels.</param>
/// <param name="Y">Top edge, in CSS pixels.</param>
/// <param name="Width">Width, in CSS pixels.</param>
/// <param name="Height">Height, in CSS pixels.</param>
public readonly record struct ActionBarRect(double X, double Y, double Width, double Height);

/// <summary>
/// The selection an <see cref="ActionBar"/> acts on: the selected text, its offsets and the
/// viewport rectangle the JS module measured for it.
/// </summary>
/// <param name="Text">The selected text (or the explicit-mode summary, such as "3 selected").</param>
/// <param name="Start">The selection start offset inside its text node.</param>
/// <param name="End">The selection end offset inside its text node.</param>
/// <param name="Rect">The bounding rectangle used to place the bar; empty in explicit mode.</param>
public sealed record ActionBarSelection(
    string Text,
    int Start = 0,
    int End = 0,
    ActionBarRect Rect = default);
