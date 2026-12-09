using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BubbleReactions : ShadcnPart
{
    /// <summary><c>top</c> or <c>bottom</c>.</summary>
    [Parameter] public BubbleSide Side { get; set; } = BubbleSide.Bottom;

    /// <summary><c>start</c> or <c>end</c>.</summary>
    [Parameter] public BubbleAlign Align { get; set; } = BubbleAlign.End;

    private string? Classes => MergeClass(BubbleReactionsVariants.Get(Side, Align));
}
