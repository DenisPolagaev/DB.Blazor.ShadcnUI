using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AccordionItem<TItem> : ShadcnComponent
{
    [CascadingParameter] private Accordion<TItem>? Owner { get; set; }

    /// <summary>The value that identifies this item.</summary>
    [Parameter] public TItem? Value { get; set; }

    /// <summary>Disables the trigger and content interaction for this item.</summary>
    [Parameter] public bool Disabled { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>True when this item is expanded.</summary>
    public bool Open => Owner?.IsOpen(Value) ?? false;

    /// <summary>DOM id of the trigger, used by <c>aria-controls</c>/<c>aria-labelledby</c>.</summary>
    public string TriggerId => $"{ElementId}-trigger";

    /// <summary>DOM id of the panel.</summary>
    public string ContentId => $"{ElementId}-content";

    internal Task ToggleAsync() => Disabled || Owner is null ? Task.CompletedTask : Owner.ToggleAsync(Value);

    Task IAccordionItemContext.ToggleAsync() => ToggleAsync();

    private string? Classes => MergeClass("cn-accordion-item");
}
