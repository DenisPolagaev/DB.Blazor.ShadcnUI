using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The agent's reasoning, as a <see cref="Trace"/> line over a <see cref="ResponseStream"/> body.
/// While the model thinks the line reads "Thinking", the spinner runs and the part is
/// <c>aria-busy</c>; when the answer arrives the line reads "Thought" and the text stays readable.
/// </summary>
/// <remarks>
/// <see cref="ResponseStream"/> owns the reveal and can render <see cref="Markdown"/>, so a streaming
/// reasoning part needs no extra plumbing. <see cref="Duration"/> (measured on the server) is shown
/// as the <see cref="TraceDescription"/> of the line.
/// </remarks>
public partial class AiReasoning : ShadcnPart
{
    /// <summary>The reasoning text; an empty value hides the body and leaves the line only.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>Marks the part as <see cref="AiPartStatus.Running"/> and reveals the text over time.</summary>
    [Parameter]
    public bool Streaming { get; set; }

    /// <summary>
    /// Lifecycle override: <see cref="AiPartStatus.Running"/> while <see cref="Streaming"/> is on,
    /// <see cref="AiPartStatus.Success"/> once text is present, <see cref="AiPartStatus.Pending"/>
    /// otherwise.
    /// </summary>
    [Parameter]
    public AiPartStatus? Status { get; set; }

    /// <summary>How long the model thought; rendered as "12s" or "1m 5s" next to the title.</summary>
    [Parameter]
    public TimeSpan? Duration { get; set; }

    /// <summary>Renders the body as Markdown (the <see cref="ResponseStream.Markdown"/> switch); on by default.</summary>
    [Parameter]
    public bool Markdown { get; set; } = true;

    /// <summary>The line label; a localized "Thinking"/"Thought" when unset.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Starts the collapsible open, so a thinking model shows its work; on by default.</summary>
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

    /// <summary>Accessible name of the reasoning text; omitted by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    private AiPartStatus EffectiveStatus =>
        Status ?? (Streaming ? AiPartStatus.Running
            : string.IsNullOrEmpty(Text) ? AiPartStatus.Pending : AiPartStatus.Success);

    private string? StatusName => EffectiveStatus.ToDataValue();

    private string TitleText => Title ?? ShadcnLocalizer.Get(
        EffectiveStatus == AiPartStatus.Running ? "Thinking" : "Thought");

    private string? DurationText => Duration is { } duration ? FormatDuration(duration) : null;

    private string? Classes => MergeClass("cn-ai-reasoning w-full min-w-0");

    private static string FormatDuration(TimeSpan duration)
    {
        var seconds = Math.Max(0, (int)Math.Round(duration.TotalSeconds));
        return seconds < 60
            ? ShadcnLocalizer.Format("{0}s", seconds)
            : ShadcnLocalizer.Format("{0}m {1}s", seconds / 60, seconds % 60);
    }
}
