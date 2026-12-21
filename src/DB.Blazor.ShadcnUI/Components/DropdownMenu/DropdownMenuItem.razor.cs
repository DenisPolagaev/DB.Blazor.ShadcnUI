using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DropdownMenuItem : ShadcnPart
{
    [CascadingParameter] private DropdownMenu? Root { get; set; }

    /// <summary>Indents the item to line up with items that have an indicator.</summary>
    [Parameter] public bool Inset { get; set; }

    /// <summary><c>default</c> or <c>destructive</c>.</summary>
    [Parameter] public DropdownMenuItemVariant Variant { get; set; } = DropdownMenuItemVariant.Default;

    /// <summary>Disables the item.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Runs when the item is chosen; the menu then closes.</summary>
    [Parameter] public EventCallback OnClick { get; set; }

    private async Task HandleClickAsync()
    {
        if (Disabled)
        {
            return;
        }

        await OnClick.InvokeAsync();
        if (Root is not null)
        {
            await Root.CloseAsync();
        }
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key is "Enter" or " ")
        {
            await HandleClickAsync();
        }
    }

    /// <summary>Replaces the default menu item element with an arbitrary element or component.</summary>
    [Parameter] public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private ShadcnSlotContext Slot => new(Classes, Style, "dropdown-menu-item",
        new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["role"] = "menuitem",
            ["data-inset"] = Inset ? "true" : "false",
            ["data-variant"] = Variant == DropdownMenuItemVariant.Destructive ? "destructive" : "default",
            ["data-disabled"] = Disabled ? "true" : "false",
            ["tabindex"] = "-1",
        }, disabled: Disabled);

    private string? Classes => MergeClass("cn-dropdown-menu-item group/dropdown-menu-item relative flex cursor-default items-center outline-hidden select-none data-disabled:pointer-events-none data-disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
