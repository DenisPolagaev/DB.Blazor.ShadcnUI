using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenuButton : ShadcnPart
{
    [CascadingParameter] private SidebarProvider? Root { get; set; }

    /// <summary>When set the button renders as a link (shadcn's <c>asChild</c>).</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Marks the active menu item.</summary>
    [Parameter] public bool IsActive { get; set; }

    /// <summary><c>default</c> or <c>outline</c>.</summary>
    [Parameter] public SidebarMenuButtonVariant Variant { get; set; } = SidebarMenuButtonVariant.Default;

    /// <summary><c>default</c>, <c>sm</c> or <c>lg</c>.</summary>
    [Parameter] public SidebarMenuButtonSize Size { get; set; } = SidebarMenuButtonSize.Default;

    /// <summary>Tooltip text shown when the sidebar is collapsed on desktop.</summary>
    [Parameter] public string? Tooltip { get; set; }

    /// <summary>Disables the button and ignores its click.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Click handler.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    private Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args) =>
        Disabled ? Task.CompletedTask : OnClick.InvokeAsync(args);

    /// <summary>Renders the link as a Blazor <c>NavLink</c> for <see cref="Href"/>.</summary>
    [Parameter] public bool NavLink { get; set; }

    /// <summary>The active class applied by <c>NavLink</c>; <c>"active"</c> by default.</summary>
    [Parameter] public string? ActiveClass { get; set; } = "active";

    /// <summary>How <c>NavLink</c> matches the current route; prefix matching by default.</summary>
    [Parameter] public NavLinkMatch Match { get; set; } = NavLinkMatch.Prefix;

    /// <summary>Replaces the default link/button with an arbitrary element or component.</summary>
    [Parameter] public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private ShadcnSlotContext Slot => ShadcnSlotContext.Create(
        Classes,
        Style,
        "sidebar-menu-button",
        [
            ("data-sidebar", "menu-button"),
            ("data-size", SidebarVariants.SizeValue(Size)),
            ("data-active", IsActive ? "true" : "false"),
        ],
        Href,
        disabled: Disabled,
        active: IsActive);

    private string? Classes => MergeClass(SidebarVariants.MenuButton(Variant, Size));
}
