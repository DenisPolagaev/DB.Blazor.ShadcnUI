using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DropdownMenuRadioItem<TItem> : ShadcnComponent
{
    [CascadingParameter] private DropdownMenuRadioGroup<TItem>? Group { get; set; }

    [CascadingParameter] private DropdownMenu? Root { get; set; }

    /// <summary>The value this item represents.</summary>
    [Parameter] public TItem? Value { get; set; }

    /// <summary>Disables the item.</summary>
    [Parameter] public bool Disabled { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool Selected => Group?.IsSelected(Value) ?? false;

    private async Task HandleClickAsync()
    {
        if (Disabled)
        {
            return;
        }

        if (Group is not null)
        {
            await Group.SelectAsync(Value);
        }

        if (Root is not null)
        {
            await Root.CloseAsync();
        }
    }

    private Task HandleKeyDownAsync(KeyboardEventArgs args) =>
        args.Key is "Enter" or " " ? HandleClickAsync() : Task.CompletedTask;

    private string? Classes => MergeClass("cn-dropdown-menu-radio-item relative flex cursor-default items-center outline-hidden select-none data-disabled:pointer-events-none data-disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
