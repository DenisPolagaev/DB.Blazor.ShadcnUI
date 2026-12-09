using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DropdownMenuTrigger : ShadcnPart
{
    [CascadingParameter] private DropdownMenu? Root { get; set; }

    private Task ToggleAsync() =>
        Root is null || Root.Disabled ? Task.CompletedTask : Root.ToggleAsync();
}
