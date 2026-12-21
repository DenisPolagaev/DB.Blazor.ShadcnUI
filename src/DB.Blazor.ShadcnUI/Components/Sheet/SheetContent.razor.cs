using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>SheetContent</c>: a modal panel docked to one edge.</summary>
public partial class SheetContent : ShadcnOverlayBase
{
    private ElementReference _panel;
    private ElementReference _portalHost;

    /// <summary>The sheet root this content belongs to.</summary>
    [CascadingParameter]
    public Sheet? Root { get; set; }

    /// <summary>
    /// Returns focus to the element that opened the sheet when it closes; <see langword="true"/>
    /// by default.
    /// </summary>
    [Parameter]
    public bool RestoreFocus { get; set; } = true;

    /// <summary>
    /// Keeps Tab inside the panel while it is open; <see langword="true"/> by default. When
    /// <see langword="false"/> Tab moves through the page normally.
    /// </summary>
    [Parameter]
    public bool TrapFocus { get; set; } = true;

    /// <summary>
    /// Accessible name of the panel. When set it takes precedence over the generated
    /// <c>aria-labelledby</c>.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Text direction of the panel: <c>ltr</c>, <c>rtl</c> or <see langword="null"/>.</summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await SyncPortalAsync(_portalHost, Root?.ShouldPortal == true, Root?.Container);
        await SyncAsync(_panel, Root?.ContentId, Root?.IsVisible == true, TrapFocus, RestoreFocus);
    }

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => Root?.CloseAsync() ?? Task.CompletedTask;

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;


    /// <summary>The edge the sheet slides in from; <c>right</c> by default.</summary>
    [Parameter] public SheetSide Side { get; set; } = SheetSide.Right;

    /// <summary>The rendered <c>data-slot</c>, <c>sheet-content</c> by default (the sidebar sets <c>sidebar</c>).</summary>
    [Parameter] public string DataSlot { get; set; } = "sheet-content";

    /// <summary>Renders the built-in close button.</summary>
    [Parameter] public bool ShowCloseButton { get; set; } = true;

    private string? Classes => MergeClass("cn-sheet-content data-open:animate-in data-open:fade-in-0 data-[side=bottom]:data-open:slide-in-from-bottom-10 data-[side=left]:data-open:slide-in-from-left-10 data-[side=right]:data-open:slide-in-from-right-10 data-[side=top]:data-open:slide-in-from-top-10 data-closed:animate-out data-closed:fade-out-0 data-[side=bottom]:data-closed:slide-out-to-bottom-10 data-[side=left]:data-closed:slide-out-to-left-10 data-[side=right]:data-closed:slide-out-to-right-10 data-[side=top]:data-closed:slide-out-to-top-10");

}
