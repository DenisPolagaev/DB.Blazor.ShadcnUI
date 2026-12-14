using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One tool call an agent made, from input to output: a <see cref="Trace"/> with a
/// <see cref="TraceCollapsible"/> whose line opens into the input, the output and the error of the
/// call. The typed shape of the call is <see cref="AiToolCall"/>.
/// </summary>
/// <remarks>
/// The root renders <c>data-status</c> from <see cref="AiToolCall.Status"/> and <c>data-state</c>
/// from <see cref="AiToolCall.State"/>; a running call also gets <c>aria-busy="true"</c>. A call
/// with an error opens by default, so the failure is visible without a click. The body is code
/// (<see cref="CodeBlock"/>) because tool input and output are usually a command or JSON.
/// </remarks>
public partial class AiTool : ShadcnPart
{
    /// <summary>The call to render; <see langword="null"/> renders nothing.</summary>
    [Parameter]
    public AiToolCall? Call { get; set; }

    /// <summary>The line shown on the trigger; derived from <see cref="AiToolCall.Name"/> and the
    /// status when unset ("Running …", "Ran …", "Failed to run …", "Pending …").</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Opens the collapsible; an error opens regardless of this value.</summary>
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

    /// <summary>
    /// Custom body of the open call, replacing the default input/output/error sections. The fragment
    /// receives the whole <see cref="AiToolCall"/>, so a consumer can map
    /// <see cref="AiToolCall.Name"/> onto a card of its own (a diff, a chart, an image) while the
    /// trace line above stays the same. <see langword="null"/> keeps the default body.
    /// </summary>
    [Parameter]
    public RenderFragment<AiToolCall>? ContentTemplate { get; set; }

    private string? StatusName => Call?.Status.ToDataValue();

    private bool EffectiveDefaultOpen => DefaultOpen || Call?.Error is not null;

    private string TitleText
    {
        get
        {
            if (Call is not { } call)
            {
                return Title ?? string.Empty;
            }

            return Title ?? call.Title ?? DefaultTitle(call);
        }
    }

    private static string DefaultTitle(AiToolCall call) => call.Status switch
    {
        AiPartStatus.Running => ShadcnLocalizer.Format("Running {0}", call.Name),
        AiPartStatus.Success => ShadcnLocalizer.Format("Ran {0}", call.Name),
        AiPartStatus.Error => ShadcnLocalizer.Format("Failed to run {0}", call.Name),
        _ => ShadcnLocalizer.Format("Pending {0}", call.Name),
    };

    private string? Classes => MergeClass("cn-ai-tool w-full min-w-0");
}
