using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The links the agent used for a reply: a <see cref="Trace"/> line that counts them ("Used 3
/// sources") and opens into a list of <see cref="AiSource"/> links.
/// </summary>
/// <remarks>
/// The count in the trigger tells a reader what opens before they open it. The deduplicated
/// <c>source-url</c> parts of an AI SDK message map straight onto <see cref="Items"/>.
/// </remarks>
public partial class AiSources : ShadcnPart
{
    /// <summary>The sources to list; rendered in order.</summary>
    [Parameter]
    public IReadOnlyList<AiSourceItem> Items { get; set; } = [];

    /// <summary>The line label; a localized "Used {0} sources" with the count when unset.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>
    /// Lifecycle of the source gathering: renders <c>data-status</c> and <c>aria-busy="true"</c>
    /// while <see cref="AiPartStatus.Running"/>.
    /// </summary>
    [Parameter]
    public AiPartStatus? Status { get; set; }

    /// <summary>Starts the collapsible open, so the links are visible at once; on by default.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; } = true;

    /// <summary>Controlled open state of the collapsible; pair it with <see cref="OpenChanged"/>.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open change callback of the collapsible (<c>@bind-Open</c>).</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Disables the collapsible trigger.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    private string TitleText => Title ?? ShadcnLocalizer.Format("Used {0} sources", Items.Count);

    private string? Classes => MergeClass("cn-ai-sources w-full min-w-0");
}
