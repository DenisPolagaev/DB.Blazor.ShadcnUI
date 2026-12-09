using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AlertDialogAction : ShadcnComponent
{
    [CascadingParameter] private AlertDialog? Root { get; set; }

    /// <summary>Button variant, <c>default</c> like shadcn.</summary>
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Default;

    /// <summary>Button size.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.Default;

    /// <summary>Runs after the dialog closed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private async Task InvokeAsync()
    {
        if (Root is not null)
        {
            await Root.CloseAsync();
        }

        await OnClick.InvokeAsync();
    }
}
