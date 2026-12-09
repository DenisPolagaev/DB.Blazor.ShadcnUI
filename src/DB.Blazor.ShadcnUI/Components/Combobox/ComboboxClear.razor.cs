using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxClear : ShadcnComponent
{
    [CascadingParameter] private IComboboxContext? Root { get; set; }

    private async Task ClearAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs _)
    {
        if (Root is not null)
        {
            await Root.ClearAsync();
        }
    }
}
