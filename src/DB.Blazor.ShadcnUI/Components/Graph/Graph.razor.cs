using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Graph : GraphComponentBase
{
    /// <summary>The graph itself.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? AriaLabelledBy => string.IsNullOrWhiteSpace(Title) ? null : ElementId;

    private string FrameName => Frame switch
    {
        GraphFrameStyle.Corners => "corners",
        GraphFrameStyle.Rule => "rule",
        GraphFrameStyle.None => "none",
        _ => "box",
    };

    private string? Classes => MergeClass(Cx(
        "cn-graph relative w-full min-w-0 font-mono text-sm text-foreground",
        Frame == GraphFrameStyle.Box ? "graph-frame" : null));

    private string? TitleClasses => Cx(
        "tracking-wide whitespace-nowrap uppercase z-10",
        Frame == GraphFrameStyle.None
            ? "mb-4 block truncate"
            : "absolute top-0 left-1/2 flex -translate-x-1/2 -translate-y-1/2 bg-[var(--graph-surface,var(--background))] px-2.5");

    private string? BodyClasses => Cn.Merge(Cx(
        "min-w-0 px-5 py-7 sm:px-8 sm:py-8",
        Frame switch
        {
            GraphFrameStyle.Rule => "px-0 sm:px-0",
            GraphFrameStyle.None => "p-0 sm:p-0",
            _ => null,
        }), BodyClass);

    private static string? CornerClasses(string placement) => Cx(
        "pointer-events-none absolute z-10 flex size-4 items-center justify-center",
        "bg-[var(--graph-surface,var(--background))] font-mono text-sm leading-none text-graph-frame select-none",
        placement);
}
