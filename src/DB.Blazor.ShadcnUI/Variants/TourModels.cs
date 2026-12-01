using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Where a <see cref="Tour"/> card is placed relative to the highlighted target.</summary>
public enum TourPlacement
{
    /// <summary>Let <c>dp-tour.js</c> choose the side with the most room.</summary>
    Auto = 0,

    /// <summary>Above the target.</summary>
    Top = 1,

    /// <summary>Below the target.</summary>
    Bottom = 2,

    /// <summary>To the left of the target.</summary>
    Left = 3,

    /// <summary>To the right of the target.</summary>
    Right = 4,
}

/// <summary>Maps <see cref="TourPlacement"/> onto the <c>data-placement</c> strings the JS module reads.</summary>
public static class TourPlacementNames
{
    /// <summary><see cref="TourPlacement"/> → <c>auto</c>/<c>top</c>/<c>bottom</c>/<c>left</c>/<c>right</c>.</summary>
    /// <param name="placement">The placement to map.</param>
    public static string ToDataValue(this TourPlacement placement) => placement switch
    {
        TourPlacement.Top => "top",
        TourPlacement.Bottom => "bottom",
        TourPlacement.Left => "left",
        TourPlacement.Right => "right",
        _ => "auto",
    };
}

/// <summary>One step of a <see cref="Tour"/>: what to highlight and what the card says.</summary>
public sealed class TourStep
{
    /// <summary>Stable id, rendered as <c>data-step-id</c> and passed to the callbacks.</summary>
    public string? Id { get; init; }

    /// <summary>A CSS selector for the element to highlight (for example <c>#save-button</c>).</summary>
    public string? TargetSelector { get; init; }

    /// <summary>
    /// The id of the element to highlight, without the <c>#</c>. Used when
    /// <see cref="TargetSelector"/> is empty.
    /// </summary>
    public string? TargetId { get; init; }

    /// <summary>The card heading.</summary>
    public required string Title { get; init; }

    /// <summary>The card body text; ignored when <see cref="Content"/> is set.</summary>
    public string? Description { get; init; }

    /// <summary>Overrides the tour's <see cref="Tour.Placement"/> for this step.</summary>
    public TourPlacement Placement { get; init; } = TourPlacement.Auto;

    /// <summary>Replaces the description with arbitrary card content.</summary>
    public RenderFragment? Content { get; init; }

    /// <summary>Shows the next/finish button (default <c>true</c>).</summary>
    public bool ShowNext { get; init; } = true;

    /// <summary>Shows the previous button (default <c>true</c>).</summary>
    public bool ShowPrevious { get; init; } = true;

    /// <summary>Extra space around the highlighted rectangle, in CSS pixels.</summary>
    public int HighlightPadding { get; init; } = 4;

    /// <summary>
    /// Leaves the highlighted element clickable by punching the overlay cutout around it; the
    /// tour card itself always keeps its pointer events.
    /// </summary>
    public bool DisableInteraction { get; init; }

    /// <summary>An optional asynchronous hook awaited before the step is shown.</summary>
    public Func<TourStep, Task>? BeforeStep { get; init; }

    /// <summary>An optional asynchronous hook awaited after the step is left.</summary>
    public Func<TourStep, Task>? AfterStep { get; init; }

    /// <summary>The selector the module resolves: <see cref="TargetSelector"/> or <c>#TargetId</c>.</summary>
    public string? EffectiveSelector =>
        !string.IsNullOrWhiteSpace(TargetSelector)
            ? TargetSelector
            : string.IsNullOrWhiteSpace(TargetId)
                ? null
                : $"#{TargetId}";
}
