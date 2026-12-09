using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PopoverTrigger : ShadcnPart
{
    [CascadingParameter] private Popover? Root { get; set; }

    private Task ToggleAsync() =>
        Root is null || Root.Disabled ? Task.CompletedTask : Root.ToggleAsync();
}
