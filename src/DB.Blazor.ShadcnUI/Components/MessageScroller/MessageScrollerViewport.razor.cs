using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageScrollerViewport : ShadcnComponent
{
    private ElementReference _viewport;

    /// <summary>The frame that owns the scroll state.</summary>
    [CascadingParameter] private MessageScroller? Root { get; set; }

    /// <summary>The rows.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Native <c>role</c>; <c>region</c> by default like the primitive.</summary>
    [Parameter] public string Role { get; set; } = "region";

    /// <summary>Accessible name; <c>Messages</c> by default.</summary>
    [Parameter] public string? AriaLabel { get; set; } = ShadcnLocalizer.Get("Messages");

    /// <summary>Native <c>tabindex</c>; 0 so the transcript itself is keyboard scrollable.</summary>
    [Parameter] public int TabIndex { get; set; }

    /// <summary>
    /// Keep the first visible row stable when rows are prepended above it (the primitive's
    /// <c>preserveScrollOnPrepend</c>, <c>true</c> by default).
    /// </summary>
    [Parameter] public bool PreserveScrollOnPrepend { get; set; } = true;

    private string? Classes => MergeClass(
        "cn-message-scroller-viewport size-full min-h-0 min-w-0 scroll-fade-b scrollbar-thin scrollbar-gutter-stable overflow-y-auto overscroll-contain contain-content data-autoscrolling:scrollbar-thumb-transparent data-autoscrolling:scrollbar-track-transparent data-pending-scroll:invisible");

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Root is not null)
        {
            // The viewport reference only exists once the div is in the DOM; handing it to the frame
            // here (instead of from the frame's own OnAfterRender) keeps the bind order independent
            // of the parent/child lifecycle order.
            await Root.AttachViewportAsync(_viewport);

            if (!firstRender || !PreserveScrollOnPrepend)
            {
                await Root.SetPrependPreservationAsync(_viewport, PreserveScrollOnPrepend);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Root is not null)
        {
            await Root.UnbindViewportAsync(_viewport);
        }
    }
}
