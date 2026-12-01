namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The background a <see cref="BackgroundPattern"/> draws.</summary>
public enum BackgroundPatternKind
{
    /// <summary>A 1px grid (Magic UI <c>GridPattern</c>), 40 px cells by default.</summary>
    Grid,

    /// <summary>A dot grid (Magic UI <c>DotPattern</c>), 16 px cells by default.</summary>
    Dots,

    /// <summary>A grid whose square lights up under the pointer (Magic UI <c>InteractiveGridPattern</c>).</summary>
    InteractiveGrid,

    /// <summary>A perspective grid scrolling toward the horizon (Magic UI <c>RetroGrid</c>).</summary>
    RetroGrid,

    /// <summary>Falling meteor streaks (Magic UI <c>Meteors</c>).</summary>
    Meteors,

    /// <summary>A linear gradient wash, for hero sections.</summary>
    LinearGradient,
}

/// <summary>Maps <see cref="BackgroundPatternKind"/> onto the <c>data-pattern</c> strings.</summary>
public static class BackgroundPatternNames
{
    /// <summary><see cref="BackgroundPatternKind"/> to <c>grid</c>, <c>dots</c>, <c>interactive-grid</c>, <c>retro-grid</c>, <c>meteors</c> or <c>linear-gradient</c>.</summary>
    public static string ToDataValue(this BackgroundPatternKind kind) => kind switch
    {
        BackgroundPatternKind.Dots => "dots",
        BackgroundPatternKind.InteractiveGrid => "interactive-grid",
        BackgroundPatternKind.RetroGrid => "retro-grid",
        BackgroundPatternKind.Meteors => "meteors",
        BackgroundPatternKind.LinearGradient => "linear-gradient",
        _ => "grid",
    };
}
