using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphSlope : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>The heading of the left (before) column.</summary>
    [Parameter, EditorRequired] public string FromLabel { get; set; } = string.Empty;

    /// <summary>The heading of the right (after) column.</summary>
    [Parameter, EditorRequired] public string ToLabel { get; set; } = string.Empty;

    /// <summary>The rows to compare.</summary>
    [Parameter] public IReadOnlyList<GraphSlopeItem> Items { get; set; } = [];

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private string ArrowClass(bool up, bool down) => up
        ? GraphClasses.Tone(GraphTone.Primary, Palette)
        : down
            ? GraphClasses.Tone(GraphTone.Secondary, Palette)
            : GraphClasses.Tone(GraphTone.Empty, Palette);

    private string ValueClass(bool up, bool down) => up
        ? GraphClasses.Tone(GraphTone.Primary, Palette)
        : down
            ? GraphClasses.Tone(GraphTone.Secondary, Palette)
            : "text-foreground";

    private static string Format(double value) => GraphData.Number(value, 1);
}
