using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Radix's <c>HoverCard</c>: a floating card shown on hover/focus with an open and a close delay.
/// </summary>
public partial class HoverCard : ShadcnFloatingRoot
{
    /// <summary>Delay before the card appears (Radix default 700 ms).</summary>
    [Parameter]
    public int OpenDelay { get; set; } = 700;

    /// <summary>Grace period before the card closes (Radix default 300 ms).</summary>
    [Parameter]
    public int CloseDelay { get; set; } = 300;

    /// <summary>
    /// Prevents the trigger from opening the card; a card opened programmatically is closed on the
    /// next parameter update.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Accessible name of the card panel, rendered as <c>aria-label</c>.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (Disabled && IsOpen)
        {
            _ = CloseAsync();
        }
    }
}
