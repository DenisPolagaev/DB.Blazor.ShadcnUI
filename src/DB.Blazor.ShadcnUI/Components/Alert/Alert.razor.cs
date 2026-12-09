using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Alert : ShadcnComponent
{
    /// <summary>Visual variant; <see cref="AlertVariant.Banner"/> is the edge-to-edge strip.</summary>
    [Parameter] public AlertVariant Variant { get; set; } = AlertVariant.Default;

    /// <summary>The alert body: <see cref="AlertTitle"/>, <see cref="AlertDescription"/> and friends.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Leading icon. It is rendered as the alert's first child rather than wrapped, because the
    /// <c>cn-alert</c> rules place the icon with <c>:has(&gt;svg)</c>; diceui's <c>BannerIcon</c>
    /// is the same glyph, only without that grid contract.
    /// </summary>
    [Parameter] public RenderFragment? Icon { get; set; }

    /// <summary>Renders the close button and the <c>data-dismissible</c> hook (diceui <c>banner</c>).</summary>
    [Parameter] public bool Dismissible { get; set; }

    /// <summary>Invoked once when the close button is pressed; the alert then hides itself.</summary>
    [Parameter] public EventCallback OnDismiss { get; set; }

    /// <summary>
    /// Optional accessible name of the alert. When <c>null</c> (the default) no <c>aria-label</c>
    /// is rendered and the alert is named by its own content.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>
    /// ARIA role of the alert, <c>alert</c> by default. Informational alerts that should not
    /// interrupt the screen reader can pass <c>status</c>; destructive and error-like alerts keep
    /// the assertive <c>alert</c> role.
    /// </summary>
    [Parameter] public string Role { get; set; } = "alert";

    private bool _dismissed;
    private bool _dismissing;

    private string? DismissibleValue => Dismissible ? "true" : null;

    // The close button sits where `cn-alert-action` sits, so it reserves the same right gutter.
    private string? Classes => MergeClass(Dismissible
        ? Cx(AlertVariants.Get(Variant), "pr-18")
        : AlertVariants.Get(Variant));

    private async Task DismissAsync()
    {
        if (_dismissed || _dismissing)
        {
            return;
        }

        _dismissing = true;
        try
        {
            await OnDismiss.InvokeAsync();
            _dismissed = true;
        }
        finally
        {
            _dismissing = false;
        }
    }
}
