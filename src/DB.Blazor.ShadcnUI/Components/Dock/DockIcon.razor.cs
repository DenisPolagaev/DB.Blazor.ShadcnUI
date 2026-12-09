using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The composed form of a dock entry, the port of Magic UI's <c>DockIcon</c>: place it inside a
/// <see cref="Dock"/> to build the row in markup instead of a <see cref="DockItem"/> list.
/// </summary>
public partial class DockIcon
{
    /// <summary>Renders the entry as a data-driven <see cref="DockItem"/>.</summary>
    private DockItem Item => new(Id, Label, ChildContent, Href, OnClick, Active, Badge);


    /// <summary>A stable identifier rendered as <c>data-id</c>; generated when omitted.</summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>The accessible name and the tooltip text.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>The icon or arbitrary trigger content.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>When set, the trigger renders an <c>&lt;a&gt;</c> instead of a <c>&lt;button&gt;</c>.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Raised when the trigger is clicked.</summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>Marks the current destination and renders the active dot.</summary>
    [Parameter] public bool Active { get; set; }

    /// <summary>A short badge rendered on the icon corner.</summary>
    [Parameter] public string? Badge { get; set; }

    /// <summary>The zero-based position in the dock, rendered as <c>data-index</c>.</summary>
    [Parameter] public int Index { get; set; }

}
