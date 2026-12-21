using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Panel width of an <see cref="AlertDialogContent"/> (shadcn's <c>size</c> prop).</summary>
public enum AlertDialogContentSize
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>sm</c></summary>
    Small,
}

/// <summary>
/// shadcn/ui <c>AlertDialogContent</c>. It is a modal like <see cref="DialogContent"/> but cannot be
/// dismissed by clicking the overlay (an alert dialog requires an explicit action or cancel).
/// </summary>
public partial class AlertDialogContent : ShadcnOverlayBase
{
    private ElementReference _panel;
    private ElementReference _portalHost;

    /// <summary>The alert dialog root this content belongs to.</summary>
    [CascadingParameter]
    public AlertDialog? Root { get; set; }

    /// <summary>
    /// Returns focus to the element that opened the alert dialog when it closes;
    /// <see langword="true"/> by default.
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


    /// <summary>Panel width preset, <c>default</c> or <c>sm</c>.</summary>
    [Parameter] public AlertDialogContentSize Size { get; set; } = AlertDialogContentSize.Default;

    private string SizeValue => Size == AlertDialogContentSize.Small ? "sm" : "default";

    private string? Classes => MergeClass("cn-alert-dialog-content group/alert-dialog-content fixed top-1/2 left-1/2 z-50 grid w-full -translate-x-1/2 -translate-y-1/2 outline-none");

}
