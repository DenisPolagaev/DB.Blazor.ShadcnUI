using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MenubarTrigger : ShadcnComponent
{
    [CascadingParameter] private MenubarMenu? Root { get; set; }

    [CascadingParameter] private Menubar? Bar { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private async Task ToggleAsync()
    {
        if (Root is null || Bar?.Disabled == true)
        {
            return;
        }

        if (!Root.IsOpen && Bar is not null)
        {
            await Bar.CloseOthersAsync(Root);
        }

        await Root.ToggleAsync();
    }

    private async Task OpenOnHoverAsync()
    {
        if (Root is null || Bar?.Disabled == true || Root.IsOpen || Bar?.HasOpenMenu != true)
        {
            return;
        }

        await Bar.CloseOthersAsync(Root);
        await Root.ShowAsync();
    }

    private string? Classes => MergeClass("cn-menubar-trigger flex items-center outline-hidden select-none");
}
