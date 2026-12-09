using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>ContextMenuContent</c>: a menu panel placed at the pointer.</summary>
public partial class ContextMenuContent : ShadcnDismissableBase
{
    private ElementReference _panel;
    private ElementReference _portalHost;

    /// <summary>The context menu root this content belongs to.</summary>
    [CascadingParameter]
    public ContextMenu? Root { get; set; }

    /// <summary>Menu content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Root is not null)
        {
            ConfigurePosition(
                Root.TriggerId,
                originVar: "--radix-context-menu-content-transform-origin",
                focus: "first",
                contentId: Root.ContentId,
                fixedPosition: true,
                loop: Root.Loop,
                modal: Root.Modal);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await SyncPortalAsync(_portalHost, Root?.Portal == true, Root?.Container);
        await SyncAsync(_panel, Root?.IsVisible == true);
    }

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => Root?.CloseAsync() ?? Task.CompletedTask;


    private string? Classes => MergeClass("cn-context-menu-content cn-menu-target cn-menu-translucent z-50 max-h-(--radix-context-menu-content-available-height) origin-(--radix-context-menu-content-transform-origin) overflow-x-hidden overflow-y-auto");

}
