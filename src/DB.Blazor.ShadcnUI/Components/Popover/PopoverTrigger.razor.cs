using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PopoverTrigger : ShadcnComponent
{
    [CascadingParameter] private Popover? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task ToggleAsync() =>
        Root is null || Root.Disabled ? Task.CompletedTask : Root.ToggleAsync();
}
