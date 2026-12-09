using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Bubble : ShadcnComponent
{
    /// <summary><c>default</c>, <c>secondary</c>, <c>muted</c>, <c>tinted</c>, <c>outline</c>, <c>ghost</c> or <c>destructive</c>.</summary>
    [Parameter] public BubbleVariant Variant { get; set; } = BubbleVariant.Default;

    /// <summary><c>start</c> or <c>end</c>.</summary>
    [Parameter] public BubbleAlign Align { get; set; } = BubbleAlign.Start;

    /// <summary>The bubble content and reactions.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(BubbleVariants.Get(Variant));
}
