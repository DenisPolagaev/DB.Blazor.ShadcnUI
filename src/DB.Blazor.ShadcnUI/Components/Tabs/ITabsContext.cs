using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The non-generic surface of <see cref="Tabs{TItem}"/> used by <c>TabsList</c>. The value-bearing
/// <c>TabsTrigger&lt;TItem&gt;</c> and <c>TabsContent&lt;TItem&gt;</c> consume the typed root
/// directly.
/// </summary>
public interface ITabsContext
{
    /// <summary>Tab orientation.</summary>
    ShadcnOrientation Orientation { get; }

    /// <summary>Generated triggers when the root has <c>Items</c>; <c>null</c> for manual children.</summary>
    RenderFragment? TriggersContent { get; }
}
