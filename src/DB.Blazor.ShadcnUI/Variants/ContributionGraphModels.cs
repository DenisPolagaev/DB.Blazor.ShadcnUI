namespace DB.Blazor.ShadcnUI.Components;

/// <summary>One day of a <see cref="ContributionGraph"/>.</summary>
/// <remarks>
/// <see cref="Level"/> is optional, like Kibo's pre-computed <c>level</c>: when it is omitted the
/// graph derives the shade from <see cref="Count"/> relative to the busiest day in the range, so a
/// caller can pass raw activity counts. An explicit level is clamped to the graph's maximum.
/// </remarks>
/// <param name="Date">The calendar day.</param>
/// <param name="Count">The activity count; also the value the accessible label and total use.</param>
/// <param name="Level">The zero-based shade, or <c>null</c> to derive it from <see cref="Count"/>.</param>
public sealed record ContributionDay(DateOnly Date, double Count, int? Level = null);

/// <summary>The color ramp of a <see cref="ContributionGraph"/>.</summary>
public enum ContributionColorScheme
{
    /// <summary>Kibo's default: the muted surface with the muted foreground at 20–80%.</summary>
    Muted,

    /// <summary>GitHub's green ramp.</summary>
    Green,

    /// <summary>A blue ramp built on the theme's primary hues.</summary>
    Blue,

    /// <summary>A violet ramp.</summary>
    Violet,

    /// <summary>An orange ramp.</summary>
    Orange,
}
