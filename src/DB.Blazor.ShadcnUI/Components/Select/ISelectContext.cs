using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The non-generic surface of <see cref="Select{TItem}"/> used by the shell parts
/// (<c>SelectTrigger</c>, <c>SelectValue</c>, <c>SelectContent</c>). The value-bearing
/// <c>SelectItem&lt;TItem&gt;</c> consumes the typed root directly, so the shell parts do not
/// need a generic type parameter.
/// </summary>
public interface ISelectContext
{
    /// <summary>Raised when the selection or the item registry changes.</summary>
    event Action? Changed;

    /// <summary>True when the panel is open.</summary>
    bool IsOpen { get; }

    /// <summary>True while the panel is rendered (open or playing its exit animation).</summary>
    bool IsVisible { get; }

    /// <summary>Disables the trigger and every item.</summary>
    bool Disabled { get; }

    /// <summary>True when something is selected.</summary>
    bool HasValue { get; }

    /// <summary>True when the select allows several values.</summary>
    bool Multiple => false;

    /// <summary>True when the select-all row is rendered for a multiple select.</summary>
    bool ShowSelectAll => false;

    /// <summary>True when every currently loaded/filtered option is selected.</summary>
    bool IsAllSelected => false;

    /// <summary>True when a search field is rendered in the content.</summary>
    bool AllowFiltering => false;

    /// <summary>True when an item source (<c>Items</c>/<c>ItemsProvider</c>) can be filtered.</summary>
    bool CanFilter => false;

    /// <summary>The current search text.</summary>
    string? FilterText => null;

    /// <summary>Marks the trigger as required.</summary>
    bool Required { get; }

    /// <summary>Accessible name of the trigger; <c>null</c> uses the consumer's own label wiring.</summary>
    string? AriaLabel => null;

    /// <summary>Shows a clear control on the trigger when something is selected.</summary>
    bool Clearable => false;

    /// <summary>True when the bound field has validation messages (drives <c>aria-invalid</c>).</summary>
    bool IsInvalid { get; }

    /// <summary>The id of the trigger element.</summary>
    string TriggerId { get; }

    /// <summary>The id of the panel.</summary>
    string ContentId { get; }

    /// <summary>The selected item's children, or <c>null</c> when nothing is selected.</summary>
    RenderFragment? SelectedContent { get; }

    /// <summary>Generated item list when the root has <c>Items</c>; <c>null</c> for manual children.</summary>
    RenderFragment? ItemsContent { get; }

    /// <summary>Opens or closes the panel.</summary>
    Task ToggleAsync();

    /// <summary>Closes the panel.</summary>
    Task CloseAsync();

    /// <summary>Clears the selection (used by the optional trigger clear control).</summary>
    Task ClearAsync() => Task.CompletedTask;

    /// <summary>Updates the search text and filters the options.</summary>
    Task SetFilterTextAsync(string? value) => Task.CompletedTask;

    /// <summary>Toggles every currently loaded/filtered option.</summary>
    Task ToggleSelectAllAsync() => Task.CompletedTask;
}
