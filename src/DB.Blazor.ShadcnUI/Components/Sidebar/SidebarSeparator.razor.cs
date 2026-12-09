using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarSeparator : ShadcnComponent
{
    /// <summary>Separator orientation, horizontal by default.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;
}
