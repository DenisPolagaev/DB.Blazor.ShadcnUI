using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class InputGroupButton : ShadcnComponent
{
    /// <summary>The rendered <c>data-slot</c>, <c>button</c> by default.</summary>
    [Parameter] public string DataSlot { get; set; } = "button";

    /// <summary>Button variant, <c>ghost</c> by default like shadcn.</summary>
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Ghost;

    /// <summary>Group button size, <c>xs</c> by default.</summary>
    [Parameter] public InputGroupButtonSize Size { get; set; } = InputGroupButtonSize.Xs;

    /// <summary>Native <c>type</c>, <c>button</c> by default.</summary>
    [Parameter] public string Type { get; set; } = "button";

    /// <summary>Click handler.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes =>
        Cn.Merge(Cn.Join(InputGroupVariants.ButtonBase, InputGroupVariants.ButtonSize(Size)), Class);
}
