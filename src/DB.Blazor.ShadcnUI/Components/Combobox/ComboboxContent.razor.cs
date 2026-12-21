using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>ComboboxContent</c>: the positioned popup of the filtered list.</summary>
public partial class ComboboxContent : ShadcnFloatingContentBase
{
    private ElementReference _panel;
    private ElementReference _portalHost;

    /// <summary>Creates the content with the combobox placement: below the input, start-aligned, 6 px gap.</summary>
    public ComboboxContent()
    {
        Align = "start";
        SideOffset = 6;
    }

    /// <summary>The combobox root this content belongs to.</summary>
    [CascadingParameter]
    public IComboboxContext? Root { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Root is not null)
        {
            Root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Root is not null)
        {
            Root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Alignment offset, 0 by default.</summary>
    [Parameter]
    public double AlignOffset { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Root is not null)
        {
            ConfigurePosition(
                Root.AnchorSelector ?? Root.TriggerId,
                Side,
                Align,
                SideOffset,
                originVar: "--transform-origin",
                availableHeightVar: "--available-height",
                anchorWidthVar: "--anchor-width",
                availableWidthVar: "--available-width",
                alignOffset: AlignOffset,
                focus: "none",
                contentId: Root.ContentId,
                anchorSelector: Root.AnchorSelector ?? Root.TriggerId);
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


    private string? Classes => MergeClass(
        "cn-combobox-content cn-combobox-content-logical cn-menu-target cn-menu-translucent group/combobox-content relative isolate z-50 " +
        "max-h-(--available-height) w-(--anchor-width) max-w-(--available-width) " +
        "min-w-[calc(var(--anchor-width)+--spacing(7))] origin-(--transform-origin) data-[chips=true]:min-w-(--anchor-width)");

    private Task ToggleSelectAllAsync() => Root?.ToggleSelectAllAsync() ?? Task.CompletedTask;

}
