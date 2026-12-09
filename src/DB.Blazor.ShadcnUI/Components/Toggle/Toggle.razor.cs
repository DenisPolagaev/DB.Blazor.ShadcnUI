using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Toggle : ShadcnComponent
{
    /// <summary>Pressed state (<c>@bind-Pressed</c>).</summary>
    [Parameter] public bool Pressed { get; set; }

    /// <summary>Pressed change callback.</summary>
    [Parameter] public EventCallback<bool> PressedChanged { get; set; }

    /// <summary>Visual variant, <c>default</c> out of the box.</summary>
    [Parameter] public ToggleVariant Variant { get; set; } = ToggleVariant.Default;

    /// <summary>Control size, <c>default</c> out of the box.</summary>
    [Parameter] public ToggleSize Size { get; set; } = ToggleSize.Default;

    /// <summary>Disables the toggle.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Content (an icon and/or a label).</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(ToggleVariants.Get(Variant, Size));

    private async Task ToggleAsync()
    {
        if (Disabled)
        {
            return;
        }

        Pressed = !Pressed;
        await PressedChanged.InvokeAsync(Pressed);
    }
}
