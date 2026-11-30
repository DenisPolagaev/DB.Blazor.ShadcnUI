namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The non-generic surface of <see cref="AccordionItem{TItem}"/> used by <c>AccordionTrigger</c>
/// and <c>AccordionContent</c>, so those parts do not need the item value type.
/// </summary>
public interface IAccordionItemContext
{
    /// <summary>True when this item is expanded.</summary>
    bool Open { get; }

    /// <summary>True when this item is disabled.</summary>
    bool Disabled { get; }

    /// <summary>DOM id of the trigger.</summary>
    string TriggerId { get; }

    /// <summary>DOM id of the panel.</summary>
    string ContentId { get; }

    /// <summary>Toggles this item.</summary>
    Task ToggleAsync();
}
