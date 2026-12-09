using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BubbleContent : ShadcnComponent
{
    /// <summary>When set the content renders as a link (shadcn's <c>asChild</c>).</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>When set the content renders as a <c>&lt;button type="button"&gt;</c> (shadcn's <c>asChild</c>).</summary>
    [Parameter] public bool Button { get; set; }

    /// <summary>The bubble text.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-bubble-content w-fit max-w-full min-w-0 overflow-hidden wrap-break-word [button]:text-left [button,a]:transition-colors");
}
