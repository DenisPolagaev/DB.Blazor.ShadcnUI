using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BubbleContent : ShadcnPart
{
    /// <summary>When set the content renders as a link (shadcn's <c>asChild</c>).</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>When set the content renders as a <c>&lt;button type="button"&gt;</c> (shadcn's <c>asChild</c>).</summary>
    [Parameter] public bool Button { get; set; }

    /// <summary>Replaces the default element with an arbitrary element or component.</summary>
    [Parameter] public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private ShadcnSlotContext Slot => new(Classes, Style, "bubble-content", href: Href);

    private string? Classes => MergeClass(
        "cn-bubble-content w-fit max-w-full min-w-0 overflow-hidden wrap-break-word [button]:text-left [button,a]:transition-colors");

    private IReadOnlyDictionary<string, object> RootAttributes =>
        BuildRootAttributes(
            ("data-slot", "bubble-content"),
            ("class", Classes),
            ("style", Style));
}
