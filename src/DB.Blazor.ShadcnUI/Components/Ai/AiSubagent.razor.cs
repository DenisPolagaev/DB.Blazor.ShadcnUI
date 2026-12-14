using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A line for work the agent handed to a subagent. The run is the <see cref="TraceLine"/> title;
/// opening it shows the model and tools, the task and the trace content the subagent produced.
/// </summary>
public partial class AiSubagent : ShadcnPart
{
    /// <summary>The run title, for example <c>Ran the research subagent</c>.</summary>
    [Parameter]
    public string Name { get; set; } = string.Empty;

    /// <summary>The task the subagent was given; rendered above its trace.</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>Current state of the run; <see cref="AiPartStatus.Running"/> marks the component busy.</summary>
    [Parameter]
    public AiPartStatus Status { get; set; } = AiPartStatus.Success;

    /// <summary>Optional model name, rendered as a secondary badge.</summary>
    [Parameter]
    public string? Model { get; set; }

    /// <summary>Optional tool names, each rendered as an outline badge.</summary>
    [Parameter]
    public IReadOnlyList<string>? Tools { get; set; }

    /// <summary>Optional duration, rendered in the title line (<c>48s</c>).</summary>
    [Parameter]
    public string? Duration { get; set; }

    /// <summary>Starts the run open; <see langword="true"/> by default, like the docs demo.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; } = true;

    private string? Classes => MergeClass("flex w-full min-w-0 flex-col text-sm");
}
