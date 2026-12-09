using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphSlope : GraphComponentBase
{
    /// <summary>The heading of the left (before) column.</summary>
    [Parameter, EditorRequired] public string FromLabel { get; set; } = string.Empty;

    /// <summary>The heading of the right (after) column.</summary>
    [Parameter, EditorRequired] public string ToLabel { get; set; } = string.Empty;

    /// <summary>The rows to compare.</summary>
    [Parameter] public IReadOnlyList<GraphSlopeItem> Items { get; set; } = [];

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
