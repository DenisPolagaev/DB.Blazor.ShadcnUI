using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The non-generic surface of <see cref="Tabs{TItem}"/> used by <c>TabsList</c>. The value-bearing
/// <c>TabsTrigger&lt;TItem&gt;</c> and <c>TabsContent&lt;TItem&gt;</c> consume the typed root
/// directly.
/// </summary>
public interface ITabsContext
{
    /// <summary>Raised when the tab order, hidden set or selection changes.</summary>
    event Action? StateChanged;

    /// <summary>Tab orientation.</summary>
    ShadcnOrientation Orientation { get; }

    /// <summary>Generated triggers when the root has <c>Items</c>; <c>null</c> for manual children.</summary>
    RenderFragment? TriggersContent { get; }

    /// <summary>How the list handles triggers that do not fit.</summary>
    TabsOverflowMode Overflow { get; }

    /// <summary>True when at least one trigger is hidden behind the "More" dropdown.</summary>
    bool HasOverflow { get; }

    /// <summary><c>more</c> or <c>none</c>; rendered as the list's <c>data-overflow</c>.</summary>
    string OverflowDataValue { get; }

    /// <summary>The hidden tabs rendered by the "More" dropdown.</summary>
    IReadOnlyList<TabsOverflowItem> OverflowItems { get; }

    /// <summary>Selects a tab chosen from the "More" dropdown.</summary>
    /// <param name="item">One of <see cref="OverflowItems"/>.</param>
    Task SelectOverflowItemAsync(TabsOverflowItem item);
}
