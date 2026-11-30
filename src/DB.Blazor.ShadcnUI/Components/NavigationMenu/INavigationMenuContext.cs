using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The non-generic surface of <see cref="NavigationMenu{TItem}"/> used by the shell parts
/// (<c>NavigationMenuList</c>, <c>NavigationMenuLink</c>, <c>NavigationMenuIndicator</c>,
/// <c>NavigationMenuViewport</c>, <c>NavigationMenuTrigger</c>, <c>NavigationMenuContent</c>).
/// The value-bearing <c>NavigationMenuItem&lt;TItem&gt;</c> consumes the typed root directly.
/// </summary>
public interface INavigationMenuContext
{
    /// <summary>Raised after every value change.</summary>
    event Action? StateChanged;

    /// <summary>Renders the shared viewport at the end of the nav.</summary>
    bool Viewport { get; }

    /// <summary>True while an item is open.</summary>
    bool IsOpen { get; }

    /// <summary>True while the viewport is rendered (open or exiting).</summary>
    bool ViewportMounted { get; }

    /// <summary>True when the direction is right-to-left.</summary>
    bool IsRtl { get; }

    /// <summary>Text direction.</summary>
    string? Dir { get; }

    /// <summary>The <c>data-orientation</c> value.</summary>
    string OrientationValue { get; }

    /// <summary>Items in registration order.</summary>
    IReadOnlyList<INavigationMenuItemContext> Items { get; }

    /// <summary>Generated item list when the root has <c>Items</c>; <c>null</c> for manual children.</summary>
    RenderFragment? ItemsContent { get; }

    /// <summary>The item whose content is open.</summary>
    INavigationMenuItemContext? ActiveItem { get; }

    /// <summary>The item whose content is still mounted while it animates out.</summary>
    INavigationMenuItemContext? ExitingItem { get; }

    /// <summary>The open item value, or <c>null</c> when closed.</summary>
    object? CurrentValue { get; }

    /// <summary>The previous open item value.</summary>
    object? PreviousValue { get; }

    /// <summary>True when the value is the open item.</summary>
    bool IsActive(object? value);

    /// <summary>True while the content of the value has to stay in the DOM.</summary>
    bool IsContentMounted(object? value);

    /// <summary>True when both values represent the same item.</summary>
    bool ValuesEqual(object? left, object? right);

    /// <summary>True when the value represents an open item.</summary>
    bool HasValue(object? value);

    /// <summary>Opens the value, or closes the menu when it is <c>null</c>.</summary>
    Task SetValueAsync(object? value);

    /// <summary>Starts the hover/focus open sequence for the value.</summary>
    Task TriggerEnterAsync(object? value);

    /// <summary>The pointer left a trigger.</summary>
    void TriggerLeave();

    /// <summary>The pointer entered a content panel.</summary>
    void ContentEnter();

    /// <summary>The pointer left a content panel.</summary>
    void ContentLeave();

    /// <summary>A click toggles the value.</summary>
    Task ItemSelectAsync(object? value);

    /// <summary>Closes the menu and restores focus to the trigger.</summary>
    Task CloseForEscapeAsync();

    /// <summary>Radix <c>onItemDismiss</c>.</summary>
    Task DismissAsync();

    /// <summary>Re-renders the parts after the current render pass.</summary>
    void RefreshWhenRendered();
}
