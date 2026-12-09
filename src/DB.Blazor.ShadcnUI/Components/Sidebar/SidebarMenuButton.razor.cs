using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenuButton : ShadcnComponent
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

    /// <summary>Click handler.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(SidebarVariants.MenuButton(Variant, Size));
}
