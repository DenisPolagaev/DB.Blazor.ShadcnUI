using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A summary line that expands into the numbered steps an agent took. The status of the summary is
/// derived from the steps: running while one is running, error when one failed, done otherwise.
/// </summary>
public partial class AiChainOfThought : ShadcnPart
{
    /// <summary>The reasoning steps, in the order the agent took them.</summary>
    [Parameter]
    public IReadOnlyList<AiThoughtStep>? Steps { get; set; }

    /// <summary>Summary text override; <see langword="null"/> renders "Reasoning in {n} steps".</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Controlled open state; pair it with <see cref="OpenChanged"/>.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open change callback (<c>@bind-Open</c>).</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Initial state of the uncontrolled collapsible.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; }

    private IReadOnlyList<AiThoughtStep> StepList => Steps ?? [];

    private AiPartStatus SummaryStatus
    {
        get
        {
            if (StepList.Any(step => step.Status == AiPartStatus.Running))
            {
                return AiPartStatus.Running;
            }

            return StepList.Any(step => step.Status == AiPartStatus.Error)
                ? AiPartStatus.Error
                : AiPartStatus.Success;
        }
    }

    private string EffectiveTitle => Title
        ?? ShadcnLocalizer.Format("Reasoning in {0} steps", StepList.Count);

    private string? Classes => MergeClass("flex w-full min-w-0 flex-col text-sm");
}
