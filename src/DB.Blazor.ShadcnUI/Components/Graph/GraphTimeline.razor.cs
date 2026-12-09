using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphTimeline : GraphComponentBase
{
    /// <summary>The events, in order.</summary>
    [Parameter] public IReadOnlyList<GraphTimelineEvent> Events { get; set; } = [];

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
