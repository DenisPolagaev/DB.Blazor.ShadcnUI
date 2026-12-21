using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PaginationLink : ShadcnPart
{
    /// <summary>Marks the current page (<c>aria-current="page"</c> + the outline variant).</summary>
    [Parameter] public bool IsActive { get; set; }

    /// <summary>Button size, <c>icon</c> like shadcn's <c>PaginationLink</c>.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.Icon;

    /// <summary>Anchor target.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Click handler.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    /// <summary>Disables the link: it is removed from the tab order and its click callback is ignored.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Renders the link as a Blazor <c>NavLink</c> for <see cref="Href"/>.</summary>
    [Parameter] public bool NavLink { get; set; }

    /// <summary>The active class applied by <c>NavLink</c>; <c>"active"</c> by default.</summary>
    [Parameter] public string? ActiveClass { get; set; } = "active";

    /// <summary>How <c>NavLink</c> matches the current route; prefix matching by default.</summary>
    [Parameter] public NavLinkMatch Match { get; set; } = NavLinkMatch.Prefix;

    /// <summary>Replaces the default link/button/span with an arbitrary element or component.</summary>
    [Parameter] public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args) =>
        Disabled ? Task.CompletedTask : OnClick.InvokeAsync(args);

    private ShadcnSlotContext Slot => new(Classes, Style, "pagination-link",
        new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["data-active"] = IsActive ? "true" : "false",
        }, Href, active: IsActive);

    private string? Classes => Cn.Merge(
        ButtonVariants.Get(IsActive ? ButtonVariant.Outline : ButtonVariant.Ghost, Size),
        "cn-pagination-link",
        Class);
}
