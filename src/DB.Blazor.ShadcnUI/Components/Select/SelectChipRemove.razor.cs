using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The remove affordance of a multiple-select chip. It stops the click from also toggling the
/// surrounding Select trigger.
/// </summary>
public partial class SelectChipRemove
{


    /// <summary>Invoked when the remove control is clicked.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnRemove { get; set; }

    /// <summary>The glyph or text inside the remove control.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args) =>
        OnRemove.InvokeAsync(args);

}
