using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CollapsibleTrigger : ShadcnPart
{
    [CascadingParameter] private Collapsible? Owner { get; set; }

    private Task ToggleAsync() => Owner?.ToggleAsync() ?? Task.CompletedTask;
}
