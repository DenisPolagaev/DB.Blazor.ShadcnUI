using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Bubble : ShadcnPart
{
    /// <summary><c>default</c>, <c>secondary</c>, <c>muted</c>, <c>tinted</c>, <c>outline</c>, <c>ghost</c> or <c>destructive</c>.</summary>
    [Parameter] public BubbleVariant Variant { get; set; } = BubbleVariant.Default;

    /// <summary><c>start</c> or <c>end</c>.</summary>
    [Parameter] public BubbleAlign Align { get; set; } = BubbleAlign.Start;

    /// <summary>
    /// Lifecycle of the bubble: renders <c>data-status</c> and <c>aria-busy="true"</c> while
    /// <see cref="AiPartStatus.Running"/>. <see langword="null"/> (the default) renders neither.
    /// </summary>
    [Parameter] public AiPartStatus? Status { get; set; }

    private string? Classes => MergeClass(BubbleVariants.Get(Variant));
}
