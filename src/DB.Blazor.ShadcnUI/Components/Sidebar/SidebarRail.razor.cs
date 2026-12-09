using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarRail : ShadcnComponent
{
    [CascadingParameter] private SidebarProvider? Root { get; set; }

    private Task ToggleAsync() => Root?.ToggleSidebarAsync() ?? Task.CompletedTask;

    private string? Classes => MergeClass(
        "cn-sidebar-rail absolute inset-y-0 z-20 hidden w-4 transition-all ease-linear " +
        "group-data-[side=left]:-right-4 group-data-[side=right]:left-0 after:absolute after:inset-y-0 after:start-1/2 after:w-[2px] sm:flex ltr:-translate-x-1/2 rtl:-translate-x-1/2 " +
        "in-data-[side=left]:cursor-w-resize in-data-[side=right]:cursor-e-resize " +
        "[[data-side=left][data-state=collapsed]_&]:cursor-e-resize [[data-side=right][data-state=collapsed]_&]:cursor-w-resize " +
        "group-data-[collapsible=offcanvas]:translate-x-0 group-data-[collapsible=offcanvas]:after:left-full hover:group-data-[collapsible=offcanvas]:bg-sidebar " +
        "[[data-side=left][data-collapsible=offcanvas]_&]:-right-2 [[data-side=right][data-collapsible=offcanvas]_&]:-left-2");
}
