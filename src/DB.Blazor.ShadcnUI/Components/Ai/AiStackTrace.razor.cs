using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Displays a failed tool call and its stack frames. The error is the
/// <see cref="TraceLine"/> title; opening it shows the full error and the frames, where a frame with
/// an <see cref="AiStackFrame.Href"/> is a link to the file and line.
/// </summary>
public partial class AiStackTrace : ShadcnPart
{
    /// <summary>The exception text, for example <c>TypeError: Cannot read properties of …</c>.</summary>
    [Parameter]
    public string Error { get; set; } = string.Empty;

    /// <summary>The frames, outermost first. Framework frames are folded into their own line.</summary>
    [Parameter]
    public IReadOnlyList<AiStackFrame>? Frames { get; set; }

    /// <summary>Starts the frame list open; <see langword="true"/> by default, like the docs demo.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; } = true;

    private IReadOnlyList<AiStackFrame> AppFrames =>
        Frames?.Where(frame => !frame.IsFramework).ToArray() ?? [];

    private IReadOnlyList<AiStackFrame> FrameworkFrames =>
        Frames?.Where(frame => frame.IsFramework).ToArray() ?? [];

    private string Summary => ShadcnLocalizer.Format("Failed: {0}", Error);

    private string FrameworkSummary => ShadcnLocalizer.Format("{0} framework frames", FrameworkFrames.Count);

    private string? Classes => MergeClass("flex w-full min-w-0 flex-col text-sm");
}
