using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>MenubarContent</c>: the panel of one menubar menu.</summary>
public partial class MenubarContent : ShadcnFloatingContentBase
{
    private ElementReference _panel;

    /// <summary>Creates the content with the menubar alignment: below the trigger, aligned to its start.</summary>
    public MenubarContent()
    {
        Align = "start";
    }

    /// <summary>The menubar menu this content belongs to.</summary>
    [CascadingParameter]
    public MenubarMenu? Root { get; set; }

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
                originVar: "--radix-menubar-content-transform-origin",
                focus: "first",
                contentId: Root.ContentId,
                loop: Root.Bar?.Loop ?? true,
                modal: Root.Bar?.Modal ?? false);
        }
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender) => SyncAsync(_panel, Root?.IsVisible == true);

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => Root?.CloseAsync() ?? Task.CompletedTask;


    private string? Classes => MergeClass("cn-menubar-content cn-menu-target cn-menu-translucent z-50 origin-(--radix-menubar-content-transform-origin) overflow-hidden");

}
