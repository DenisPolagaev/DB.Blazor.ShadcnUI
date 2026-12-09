using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BubbleReactions : ShadcnComponent
{
    /// <summary><c>top</c> or <c>bottom</c>.</summary>
    [Parameter] public BubbleSide Side { get; set; } = BubbleSide.Bottom;

    /// <summary><c>start</c> or <c>end</c>.</summary>
    [Parameter] public BubbleAlign Align { get; set; } = BubbleAlign.End;

    /// <summary>The reaction buttons.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(BubbleReactionsVariants.Get(Side, Align));
}
