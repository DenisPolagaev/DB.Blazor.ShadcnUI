using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The agent's todo list, split into what is left and what is done. It is a <see cref="Trace"/>
/// with one collapsible summary: the summary counts the completed todos, the content lists them,
/// and a todo with a <see cref="AiQueueItem.Description"/> opens into it.
/// </summary>
public partial class AiQueue : ShadcnPart
{
    /// <summary>The todos, in the order the agent reported them.</summary>
    [Parameter]
    public IReadOnlyList<AiQueueItem>? Items { get; set; }

    /// <summary>Starts the list open; <see langword="true"/> by default, like the docs demo.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; } = true;

    /// <summary>
    /// Accessible name of the list. When <see langword="null"/> the localized "Queue" string is
    /// used.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    private int TotalCount => Items?.Count ?? 0;

    private int CompletedCount => Items?.Count(item => item.Status == AiPartStatus.Success) ?? 0;

    private int RunningCount => Items?.Count(item => item.Status == AiPartStatus.Running) ?? 0;

    private string Summary => ShadcnLocalizer.Format(
        "{0} of {1} completed",
        CompletedCount,
        TotalCount);

    private string EffectiveLabel => AriaLabel ?? ShadcnLocalizer.Get("Queue");

    private string? Classes => MergeClass("flex w-full min-w-0 flex-col gap-2 text-sm");
}
