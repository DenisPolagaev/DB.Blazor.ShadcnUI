using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageScrollerItem : ShadcnComponent
{
    /// <summary>The row.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Stable row id, rendered as <c>data-message-id</c> for anchoring and jumps.</summary>
    [Parameter] public string? MessageId { get; set; }

    /// <summary>Marks a turn boundary that anchoring and <c>last-anchor</c> restore use.</summary>
    [Parameter] public bool ScrollAnchor { get; set; }

    private string? Classes => MergeClass(
        "cn-message-scroller-item min-w-0 shrink-0 [contain-intrinsic-size:auto_10rem] [content-visibility:auto]");
}
