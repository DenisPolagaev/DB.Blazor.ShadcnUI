using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The non-generic surface of <see cref="NavigationMenuItem{TItem}"/> used by
/// <c>NavigationMenuTrigger</c>, <c>NavigationMenuContent</c> and the viewport.
/// </summary>
public interface INavigationMenuItemContext
{
    /// <summary>The value that identifies this item.</summary>
    object? ItemValue { get; }

    /// <summary>True when this item is the open one.</summary>
    bool IsActive { get; }

    /// <summary>True when this item is expanded (same as <see cref="IsActive"/>).</summary>
    bool Open { get; }

    /// <summary>DOM id of the trigger.</summary>
    string TriggerId { get; }

    /// <summary>DOM id of the content.</summary>
    string ContentId { get; }

    /// <summary>Skips the next focus-open (set when Escape restores focus to the trigger).</summary>
    bool SkipNextFocusOpen { get; set; }

    /// <summary>The trigger's element, used by the indicator/viewport.</summary>
    ElementReference? TriggerElement { get; }

    /// <summary>The content of this item.</summary>
    INavigationMenuContentContext? Content { get; set; }

    /// <summary>Sets or clears the trigger's element.</summary>
    void SetTriggerElement(ElementReference? element);
}
