using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A piece of work the agent is doing, with the steps it has taken so far: a <see cref="Trace"/> line
/// that opens into a nested trace of <see cref="AiTaskStep"/> items.
/// </summary>
/// <remarks>
/// Use <see cref="AiTask"/> when the steps come from the work itself (the agent only knows the next
/// one after the last) and <see cref="AiPlan"/> when every step is known up front. The status is
/// derived from the steps unless <see cref="Status"/> overrides it; the trigger line counts the
/// completed ones ("2 of 4 done").
/// </remarks>
public partial class AiTask : ShadcnPart
{
    /// <summary>What the task does, in the present tense while it runs and the past tense when it is done.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>An optional line above the steps (a note, a path).</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>The steps the agent has taken, in order.</summary>
    [Parameter]
    public IReadOnlyList<AiTaskStep> Steps { get; set; } = [];

    /// <summary>
    /// Lifecycle override: derived from <see cref="Steps"/> when <see langword="null"/> — error when
    /// a step failed, running while one runs, success when every step is done, pending otherwise.
    /// </summary>
    [Parameter]
    public AiPartStatus? Status { get; set; }

    /// <summary>Starts the collapsible open; running tasks usually stay open, finished ones closed.</summary>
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

    private AiPartStatus EffectiveStatus => Status ?? DeriveStatus(Steps);

    private int CompletedCount => Steps.Count(step => step.Status == AiPartStatus.Success);

    private string? ProgressText =>
        Steps.Count == 0 ? null : ShadcnLocalizer.Format("{0} of {1} done", CompletedCount, Steps.Count);

    private string? Classes => MergeClass("cn-ai-task w-full min-w-0");

    internal static AiPartStatus DeriveStatus(IReadOnlyList<AiTaskStep> steps)
    {
        if (steps.Any(step => step.Status == AiPartStatus.Error))
        {
            return AiPartStatus.Error;
        }

        if (steps.Any(step => step.Status == AiPartStatus.Running))
        {
            return AiPartStatus.Running;
        }

        return steps.Count > 0 && steps.All(step => step.Status == AiPartStatus.Success)
            ? AiPartStatus.Success
            : AiPartStatus.Pending;
    }

    internal static RenderFragment StatusIcon(AiPartStatus status) => builder =>
    {
        builder.OpenComponent(0, status switch
        {
            AiPartStatus.Running => typeof(LoaderIcon),
            AiPartStatus.Error => typeof(OctagonXIcon),
            AiPartStatus.Success => typeof(CircleCheckIcon),
            _ => typeof(CircleIcon),
        });
        builder.AddAttribute(1, "Class", status == AiPartStatus.Running ? "size-4 animate-spin" : "size-4");
        builder.CloseComponent();
    };
}
