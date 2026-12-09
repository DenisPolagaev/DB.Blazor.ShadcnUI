using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenuSkeleton : ShadcnComponent
{
    private readonly string _width = $"{Random.Shared.Next(50, 91)}%";

    /// <summary>Renders the icon skeleton.</summary>
    [Parameter] public bool ShowIcon { get; set; }

    private string WidthStyle => $"--skeleton-width: {_width}";
}
