using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PaginationLink : ShadcnComponent
{
    /// <summary>Marks the current page (<c>aria-current="page"</c> + the outline variant).</summary>
    [Parameter] public bool IsActive { get; set; }

    /// <summary>Button size, <c>icon</c> like shadcn's <c>PaginationLink</c>.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.Icon;

    /// <summary>Anchor target.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Click handler.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => Cn.Merge(
        ButtonVariants.Get(IsActive ? ButtonVariant.Outline : ButtonVariant.Ghost, Size),
        "cn-pagination-link",
        Class);
}
