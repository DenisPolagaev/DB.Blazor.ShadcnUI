using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AccordionTrigger : ShadcnComponent
{
    [CascadingParameter] private IAccordionItemContext? Item { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task HandleClickAsync() => Item?.ToggleAsync() ?? Task.CompletedTask;

    private string? Classes => MergeClass("cn-accordion-trigger group/accordion-trigger relative flex flex-1 items-start justify-between border border-transparent transition-all outline-none disabled:pointer-events-none disabled:opacity-50");
}
