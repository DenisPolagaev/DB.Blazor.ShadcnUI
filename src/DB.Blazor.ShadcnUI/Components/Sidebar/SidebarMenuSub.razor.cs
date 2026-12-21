using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenuSub : ShadcnPart
{
    /// <summary>Data-driven sub-entries rendered instead of <see cref="ShadcnPart.ChildContent"/>.</summary>
    [Parameter] public IEnumerable<SidebarMenuEntry>? Items { get; set; }

    /// <summary>Replaces the default sub-button rendering of each <see cref="Items"/> entry.</summary>
    [Parameter] public RenderFragment<SidebarMenuEntry>? ItemTemplate { get; set; }

    private Task HandleEntryClickAsync(SidebarMenuEntry entry) =>
        entry.Disabled || entry.OnClick is null ? Task.CompletedTask : entry.OnClick();
}
