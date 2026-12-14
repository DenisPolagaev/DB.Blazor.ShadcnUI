using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A test run by the agent. The summary line counts what passed, failed and was skipped; opening it
/// shows the counts as badges and every <see cref="AiTestResult"/>, where a failure opens into the
/// runner output.
/// </summary>
public partial class AiTestResults : ShadcnPart
{
    /// <summary>The tests, in the order the runner printed them.</summary>
    [Parameter]
    public IReadOnlyList<AiTestResult>? Results { get; set; }

    /// <summary>Summary line override; <see langword="null"/> builds the localized counts.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Starts the run open; <see langword="false"/> by default.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; }

    private int TotalCount => Results?.Count ?? 0;

    private int PassedCount => Results?.Count(result => result.Status == AiTestStatus.Passed) ?? 0;

    private int FailedCount => Results?.Count(result => result.Status == AiTestStatus.Failed) ?? 0;

    private int SkippedCount => Results?.Count(result => result.Status == AiTestStatus.Skipped) ?? 0;

    private string Summary
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Title))
            {
                return Title;
            }

            var summary = ShadcnLocalizer.Format("Ran {0} tests", TotalCount);
            if (FailedCount > 0)
            {
                summary = $"{summary}, {ShadcnLocalizer.Format("{0} failed", FailedCount)}";
            }

            if (SkippedCount > 0)
            {
                summary = $"{summary}, {ShadcnLocalizer.Format("{0} skipped", SkippedCount)}";
            }

            return summary;
        }
    }

    private string PassedText => ShadcnLocalizer.Format("{0} passed", PassedCount);

    private string FailedText => ShadcnLocalizer.Format("{0} failed", FailedCount);

    private string SkippedText => ShadcnLocalizer.Format("{0} skipped", SkippedCount);

    private string? Classes => MergeClass("flex w-full min-w-0 flex-col text-sm");
}
