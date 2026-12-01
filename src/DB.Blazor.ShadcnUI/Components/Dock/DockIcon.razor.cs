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
}
