using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One section link of a <see cref="ScrollSpy"/>: the anchor/id of the section element and the
/// label rendered in the navigation list.
/// </summary>
/// <param name="Id">The <c>id</c> of the section element the link points at (and the anchor target).</param>
/// <param name="Label">The visible link text.</param>
/// <param name="Value">
/// The value the link reports as active; when omitted, <paramref name="Id"/> is used. Set it when the
/// section id and the logical value differ (for example a prefixed DOM id).
/// </param>
/// <param name="Icon">An optional leading icon (any fragment, typically an inline SVG).</param>
/// <param name="Disabled">Renders the link as disabled: not focusable and ignored by the observer.</param>
public sealed record ScrollSpyItem(
    string Id,
    string Label,
    string? Value = null,
    RenderFragment? Icon = null,
    bool Disabled = false);
