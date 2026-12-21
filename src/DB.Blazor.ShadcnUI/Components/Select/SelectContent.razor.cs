using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>SelectContent</c>: the listbox panel, the list viewport and the two scroll buttons.
/// </summary>
/// <remarks>
/// The panel is mounted while the select is closed (with the <c>hidden</c> attribute) so the items
/// keep registering their content for <c>SelectValue</c> and the native form options, the
/// same way Radix keeps them in a detached fragment. Placement is either <c>item-aligned</c> (the
/// shadcn default: the checked item sits over the trigger) or <c>popper</c>.
/// </remarks>
public partial class SelectContent : ShadcnDismissableBase
{
    private ElementReference _panel;
    private ElementReference _portalHost;

    /// <summary>The select root this content belongs to.</summary>
    [CascadingParameter]
    public ISelectContext? Root { get; set; }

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

    /// <summary>Radix <c>position</c>: <c>item-aligned</c> by default, or <c>popper</c>.</summary>
    [Parameter]
    public SelectPosition Position { get; set; } = SelectPosition.ItemAligned;

    /// <summary>Alignment against the trigger when <see cref="Position"/> is <c>popper</c>.</summary>
    [Parameter]
    public string Align { get; set; } = "center";

    /// <summary>Gap between trigger and panel for the <c>popper</c> position (4 by default).</summary>
    [Parameter]
    public double SideOffset { get; set; } = 4;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Root is not null)
        {
            ConfigurePosition(
                Root.AnchorSelector ?? Root.TriggerElementId,
                "bottom",
                Align,
                SideOffset,
                originVar: "--radix-select-content-transform-origin",
                availableHeightVar: "--radix-select-content-available-height",
                focus: "first",
                contentId: Root.ContentId,
                listbox: true,
                itemAligned: Position == SelectPosition.ItemAligned,
                anchorSelector: Root.AnchorSelector ?? Root.TriggerElementId);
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


    private string? Styles => StyleWith(
        Root?.IsVisible == true
            // Out of flow before the browser paints: the shadcn class list says `relative`, which
            // would otherwise push the page layout for one frame until the placement script runs.
            ? "display: flex; flex-direction: column; outline: none; position: fixed; left: 0; top: 0; visibility: hidden;"
            : "display: none; flex-direction: column; outline: none;");

    private string? Classes => MergeClass(Cx(
        "cn-select-content cn-menu-target cn-menu-translucent relative z-50 " +
        "max-h-(--radix-select-content-available-height) " +
        "origin-(--radix-select-content-transform-origin) overflow-x-hidden overflow-y-auto " +
        "data-[align-trigger=true]:animate-none",
        Position == SelectPosition.Popper
            ? "data-[side=bottom]:translate-y-1 data-[side=left]:-translate-x-1 data-[side=right]:translate-x-1 data-[side=top]:-translate-y-1"
            : null));

    private string? ViewportClasses => Cx(
        "cn-select-viewport data-[position=popper]:h-(--radix-select-trigger-height) " +
        "data-[position=popper]:w-full data-[position=popper]:min-w-(--radix-select-trigger-width)");

    private Task HandleFilterInputAsync(ChangeEventArgs args) =>
        Root?.SetFilterTextAsync(args.Value?.ToString()) ?? Task.CompletedTask;

    private Task ToggleSelectAllAsync() => Root?.ToggleSelectAllAsync() ?? Task.CompletedTask;

}
