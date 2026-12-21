using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenu : ShadcnPart
{
    /// <summary>Data-driven entries rendered instead of <see cref="ShadcnPart.ChildContent"/>.</summary>
    [Parameter] public IEnumerable<SidebarMenuEntry>? Items { get; set; }

    /// <summary>Replaces the default menu-button rendering of each <see cref="Items"/> entry.</summary>
    [Parameter] public RenderFragment<SidebarMenuEntry>? ItemTemplate { get; set; }

    /// <summary>Template forwarded to nested <see cref="SidebarMenuSub"/> children; defaults to <see cref="ItemTemplate"/>.</summary>
    [Parameter] public RenderFragment<SidebarMenuEntry>? SubItemTemplate { get; set; }

    private RenderFragment<SidebarMenuEntry>? ResolvedSubItemTemplate =>
        SubItemTemplate ?? ItemTemplate;

    private Task HandleEntryClickAsync(SidebarMenuEntry entry) =>
        entry.Disabled || entry.OnClick is null ? Task.CompletedTask : entry.OnClick();
}
