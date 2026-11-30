using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The non-generic surface of <see cref="NavigationMenuContent"/> used by the shared viewport.
/// </summary>
public interface INavigationMenuContentContext
{
    /// <summary>The content element.</summary>
    RenderFragment Body { get; }
}
