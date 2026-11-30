namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Presentation options of a dialog opened through <see cref="IShadcnDialogService"/>: the values
/// that end up on the <see cref="ResponsiveDialog"/> host.
/// </summary>
/// <remarks>
/// <see cref="Title"/> and <see cref="Description"/> render the matching header of the active tree;
/// <see cref="Breakpoint"/> selects the drawer below that viewport width; <see cref="Class"/> is the
/// panel class list, merged exactly like the component's own <c>Class</c> parameter.
/// </remarks>
public sealed record DialogOptions
{
    /// <summary>Optional heading rendered above the dialog body.</summary>
    public string? Title { get; init; }

    /// <summary>Optional supporting text rendered under the heading.</summary>
    public string? Description { get; init; }

    /// <summary>Width in pixels below which the drawer replaces the dialog; 768 by default.</summary>
    public int Breakpoint { get; init; } = 768;

    /// <summary>Optional class list applied to the active panel.</summary>
    public string? Class { get; init; }
}
