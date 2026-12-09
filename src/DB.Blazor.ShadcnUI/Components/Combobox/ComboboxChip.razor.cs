using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxChip<TItem> : ShadcnComponent
{
    [CascadingParameter] private Combobox<TItem>? Root { get; set; }

    /// <summary>The value represented by the chip.</summary>
    [Parameter] public TItem? Value { get; set; }

    /// <summary>Shows the remove button.</summary>
    [Parameter] public bool ShowRemove { get; set; } = true;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private async Task RemoveAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs _)
    {
        if (Root is not null)
        {
            await Root.RemoveValueAsync(Value);
        }
    }

    private string? Classes => MergeClass(
        "cn-combobox-chip has-disabled:pointer-events-none has-disabled:cursor-not-allowed has-disabled:opacity-50");
}
