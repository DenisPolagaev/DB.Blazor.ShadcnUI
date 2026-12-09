using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphTimeline : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>The events, in order.</summary>
    [Parameter] public IReadOnlyList<GraphTimelineEvent> Events { get; set; } = [];

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private string MarkClass(GraphTimelineState state) => state switch
    {
        GraphTimelineState.Now => GraphClasses.Tone(GraphTone.Primary, Palette),
        GraphTimelineState.Next => GraphClasses.Tone(GraphTone.Secondary, Palette),
        _ => "text-foreground",
    };

    private string LabelClass(GraphTimelineState state) => state switch
    {
        GraphTimelineState.Now => GraphClasses.Tone(GraphTone.Primary, Palette),
        GraphTimelineState.Next => GraphClasses.Tone(GraphTone.Secondary, Palette),
        _ => "text-foreground",
    };
}
