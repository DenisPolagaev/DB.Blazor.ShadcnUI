using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PaginationPrevious : ShadcnComponent
{
    /// <summary>The label, <c>Previous</c> by default.</summary>
    [Parameter] public string Text { get; set; } = ShadcnLocalizer.Get("Previous");

    /// <summary>The link the control navigates to; a plain action is used when it is omitted.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Raised when the control is clicked.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    private string? Classes => Cx("cn-pagination-previous", Class);
}
