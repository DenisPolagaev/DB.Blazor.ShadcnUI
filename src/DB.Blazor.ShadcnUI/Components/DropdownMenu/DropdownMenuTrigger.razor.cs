using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DropdownMenuTrigger : ShadcnComponent
{
    [CascadingParameter] private DropdownMenu? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task ToggleAsync() =>
        Root is null || Root.Disabled ? Task.CompletedTask : Root.ToggleAsync();
}
