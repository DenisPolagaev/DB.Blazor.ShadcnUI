using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The steps the agent decided on before it started, and how far it has got: a <see cref="Trace"/>
/// line titled "Plan: …" that opens into the whole checklist, pending steps included.
/// </summary>
/// <remarks>
/// The difference from <see cref="AiTask"/> is when the steps are known: a plan lists every step from
/// the start and counts the finished ones ("2 of 4 done"), a task reports the steps it has taken.
/// The status is derived from the steps unless <see cref="Status"/> overrides it.
/// </remarks>
public partial class AiPlan : ShadcnPart
{
    /// <summary>The goal of the plan; rendered as "Plan: {goal}".</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>An optional description shown above the steps (the approach, a caveat).</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>Every step of the plan, in order, including the pending ones.</summary>
    [Parameter]
    public IReadOnlyList<AiTaskStep> Steps { get; set; } = [];

    /// <summary>
    /// Lifecycle override: derived from <see cref="Steps"/> when <see langword="null"/> — error when
    /// a step failed, running while one runs, success when every step is done, pending otherwise.
    /// </summary>
    [Parameter]
    public AiPartStatus? Status { get; set; }

    /// <summary>Starts the collapsible open; a plan usually shows its steps while it runs.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; }

    /// <summary>Controlled open state of the collapsible; pair it with <see cref="OpenChanged"/>.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open change callback of the collapsible (<c>@bind-Open</c>).</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Disables the collapsible trigger.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    private AiPartStatus EffectiveStatus => Status ?? AiTask.DeriveStatus(Steps);

    private int CompletedCount => Steps.Count(step => step.Status == AiPartStatus.Success);

    private string? ProgressText =>
        Steps.Count == 0 ? null : ShadcnLocalizer.Format("{0} of {1} done", CompletedCount, Steps.Count);

    private string TitleText => string.IsNullOrWhiteSpace(Title)
        ? ShadcnLocalizer.Get("Plan")
        : ShadcnLocalizer.Format("Plan: {0}", Title);

    private string? Classes => MergeClass("cn-ai-plan w-full min-w-0");
}
