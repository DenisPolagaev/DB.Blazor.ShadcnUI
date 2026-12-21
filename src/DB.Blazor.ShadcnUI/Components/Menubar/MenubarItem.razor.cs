using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MenubarItem : ShadcnPart
{
    [CascadingParameter] private MenubarMenu? Root { get; set; }

    /// <summary>Indents the item like an item with an indicator.</summary>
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

    private Task HandleKeyDownAsync(KeyboardEventArgs args) =>
        args.Key is "Enter" or " " ? HandleClickAsync() : Task.CompletedTask;

    /// <summary>Replaces the default menu item element with an arbitrary element or component.</summary>
    [Parameter] public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private ShadcnSlotContext Slot => new(Classes, Style, "menubar-item",
        new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["role"] = "menuitem",
            ["data-inset"] = Inset ? "true" : "false",
            ["data-variant"] = Variant == DropdownMenuItemVariant.Destructive ? "destructive" : "default",
            ["data-disabled"] = Disabled ? "true" : "false",
            ["tabindex"] = "-1",
        }, disabled: Disabled);

    private string? Classes => MergeClass("cn-menubar-item group/menubar-item relative flex cursor-default items-center outline-hidden select-none data-disabled:pointer-events-none [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
