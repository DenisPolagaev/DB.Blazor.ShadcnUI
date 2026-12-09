using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of the simple parts: a component whose only content is its <c>ChildContent</c>. The part
/// still owns its own root element, class list and <c>data-slot</c>, so the base only removes the
/// repeated parameter declaration.
/// </summary>
public abstract class ShadcnPart : ShadcnComponent
{
    /// <summary>The content rendered inside the part.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }
}
