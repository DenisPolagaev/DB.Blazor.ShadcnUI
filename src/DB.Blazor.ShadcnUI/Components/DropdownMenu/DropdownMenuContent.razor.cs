using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>DropdownMenuContent</c>: a dismissable menu panel with roving arrow-key focus and
/// the Radix <c>--radix-dropdown-menu-content-available-height</c> variable shadcn's max-height
/// utility reads.
/// </summary>
public partial class DropdownMenuContent : ShadcnFloatingContentBase
{
    private ElementReference _panel;
    private ElementReference _portalHost;

    /// <summary>The dropdown root this content belongs to.</summary>
    [CascadingParameter]
    public DropdownMenu? Root { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Root is not null)
        {
            ConfigurePosition(
                Root.AnchorSelector ?? Root.AnchorId ?? Root.TriggerId,
                Side,
                Align,
                SideOffset,
                originVar: "--radix-dropdown-menu-content-transform-origin",
                availableHeightVar: "--radix-dropdown-menu-content-available-height",
                focus: "first",
                contentId: Root.ContentId,
                loop: Root.Loop,
                modal: Root.Modal,
                anchorSelector: Root.AnchorSelector ?? Root.AnchorId ?? Root.TriggerId);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await SyncPortalAsync(_portalHost, Portal || Root?.ShouldPortal == true, Root?.Container ?? Container);
        await SyncAsync(_panel, Root?.IsVisible == true);
    }

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => Root?.CloseAsync() ?? Task.CompletedTask;


    private string? Classes => MergeClass("cn-dropdown-menu-content cn-menu-target cn-menu-translucent z-50 max-h-(--radix-dropdown-menu-content-available-height) w-(--radix-dropdown-menu-trigger-width) origin-(--radix-dropdown-menu-content-transform-origin) overflow-x-hidden overflow-y-auto data-[state=closed]:overflow-hidden");

}
