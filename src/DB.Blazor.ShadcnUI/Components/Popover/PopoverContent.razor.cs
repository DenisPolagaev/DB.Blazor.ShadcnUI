using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>PopoverContent</c>: a dismissable floating panel anchored to its trigger.</summary>
public partial class PopoverContent : ShadcnFloatingContentBase
{
    private ElementReference _panel;

    /// <summary>The popover root this content belongs to.</summary>
    [CascadingParameter]
    public Popover? Root { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Root is not null)
        {
            ConfigurePosition(
                Root.AnchorId ?? Root.TriggerId,
                Side,
                Align,
                SideOffset,
                originVar: "--radix-popover-content-transform-origin",
                focus: "panel",
                contentId: Root.ContentId,
                modal: Root.Modal,
                closeOnEscape: Root.CloseOnEscape,
                closeOnOverlayClick: Root.CloseOnOverlayClick,
                autoFocus: Root.AutoFocus);
        }
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender) => SyncAsync(_panel, Root?.IsVisible == true);

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => Root?.CloseAsync() ?? Task.CompletedTask;


    private string? Classes => MergeClass("cn-popover-content z-50 w-72 origin-(--radix-popover-content-transform-origin) outline-hidden");

}
