using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageScrollerContent : ShadcnComponent
{
    /// <summary>The rows, every direct child wrapped in a <see cref="MessageScrollerItem"/>.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Native <c>role</c>; <c>log</c> by default so new rows can be announced.</summary>
    [Parameter] public string Role { get; set; } = "log";

    /// <summary>Native <c>aria-relevant</c>; <c>additions</c> by default.</summary>
    [Parameter] public string AriaRelevant { get; set; } = "additions";

    /// <summary>
    /// Extra classes for the internal tail spacer (the primitive's <c>spacerClassName</c>),
    /// merged with the consumer class list.
    /// </summary>
    [Parameter] public string? SpacerClass { get; set; }

    private string? Classes => MergeClass("cn-message-scroller-content flex h-max min-h-full flex-col");

    private string? SpacerClasses => MergeClass(SpacerClass);
}
