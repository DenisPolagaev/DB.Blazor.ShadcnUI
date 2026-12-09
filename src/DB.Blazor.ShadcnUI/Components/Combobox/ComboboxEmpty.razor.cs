using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxEmpty : ShadcnPart
{
    [CascadingParameter] private IComboboxContext? Root { get; set; }

    private string? CreateClasses => MergeClass(
        "cn-combobox-item cn-combobox-create relative flex w-full cursor-default items-center outline-hidden select-none");

    private async Task CreateAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs _)
    {
        if (Root is not null)
        {
            await Root.CreateFromInputAsync();
        }
    }

    private async Task HandleKeyDownAsync(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs args)
    {
        if (Root is not null && (args.Key is "Enter" or " "))
        {
            await Root.CreateFromInputAsync();
        }
    }
}
