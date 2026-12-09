using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>HoverCardContent</c>: a dismissable card shown next to its trigger.</summary>
public partial class HoverCardContent : ShadcnFloatingContentBase
{
    private ElementReference _panel;

    /// <summary>The hover card root this content belongs to.</summary>
    [CascadingParameter]
    public HoverCard? Root { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Root is not null)
        {
            ConfigurePosition(
                Root.TriggerId,
                Side,
                Align,
                SideOffset,
                originVar: "--radix-hover-card-content-transform-origin",
                focus: "none",
                contentId: Root.ContentId);
        }
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender) => SyncAsync(_panel, Root?.IsVisible == true);

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => Root?.CloseAsync() ?? Task.CompletedTask;


    private string? Classes => MergeClass("cn-hover-card-content z-50 origin-(--radix-hover-card-content-transform-origin) outline-hidden");

}
