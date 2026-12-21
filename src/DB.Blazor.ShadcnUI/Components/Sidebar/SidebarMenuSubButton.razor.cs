using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenuSubButton : ShadcnPart
{
    /// <summary>Link target (shadcn's <c>asChild</c> use case).</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary><c>md</c> (default) or <c>sm</c>.</summary>
    [Parameter] public SidebarMenuSubButtonSize Size { get; set; } = SidebarMenuSubButtonSize.Md;

    /// <summary>Marks the active sub-item.</summary>
    [Parameter] public bool IsActive { get; set; }

    /// <summary>Disables the sub-item and ignores its click.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Click handler (the button branch, or a click on the link).</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    private Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args) =>
        Disabled ? Task.CompletedTask : OnClick.InvokeAsync(args);

    private string? Classes => MergeClass(
        "cn-sidebar-menu-sub-button flex min-w-0 -translate-x-px items-center overflow-hidden outline-hidden " +
        "group-data-[collapsible=icon]:hidden disabled:pointer-events-none disabled:opacity-50 aria-disabled:pointer-events-none aria-disabled:opacity-50 " +
        "[&>span:last-child]:truncate [&>svg]:shrink-0");
}
