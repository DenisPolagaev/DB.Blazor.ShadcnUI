using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CollapsibleTrigger : ShadcnComponent
{
    [CascadingParameter] private Collapsible? Owner { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task ToggleAsync() => Owner?.ToggleAsync() ?? Task.CompletedTask;
}
