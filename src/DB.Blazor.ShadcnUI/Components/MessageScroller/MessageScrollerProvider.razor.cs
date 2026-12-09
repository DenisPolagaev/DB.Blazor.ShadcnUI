using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageScrollerProvider : ShadcnComponent
{
    /// <summary>
    /// Follow new content at the bottom while the viewport is already at the end. The primitive
    /// defaults this to <c>false</c>; the styled shadcn/ui demos turn it on explicitly, and the
    /// Blazor port keeps it on out of the box so a chat transcript follows a streamed reply.
    /// </summary>
    [Parameter] public bool AutoScroll { get; set; } = true;

    /// <summary>Where a saved transcript opens on the first non-empty render, <c>end</c> by default.</summary>
    [Parameter] public MessageScrollerDefaultScrollPosition DefaultScrollPosition { get; set; } =
        MessageScrollerDefaultScrollPosition.End;

    /// <summary>Distance from an edge that still counts as at-the-edge, 8 px by default.</summary>
    [Parameter] public double ScrollEdgeThreshold { get; set; } = 8;

    /// <summary>Pixels of the previous row kept visible above an anchored turn, 64 by default.</summary>
    [Parameter] public double ScrollPreviousItemPeek { get; set; } = 64;

    /// <summary>Margin on the aligned edge for programmatic jumps, 0 by default.</summary>
    [Parameter] public double ScrollMargin { get; set; }

    /// <summary>The transcript scroller.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private MessageScrollerSettings Settings => new(
        AutoScroll,
        DefaultScrollPosition,
        ScrollEdgeThreshold,
        ScrollPreviousItemPeek,
        ScrollMargin);
}
