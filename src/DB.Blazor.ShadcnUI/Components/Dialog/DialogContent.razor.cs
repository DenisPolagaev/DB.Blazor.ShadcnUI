using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>DialogContent</c>: overlay + panel. The component renders a
/// <c>data-slot="dialog-portal"</c> wrapper in place and positions the panel with
/// <c>position: fixed</c>; the modal behaviour (focus trap, Escape, scroll lock) is attached after
/// the content renders.
/// </summary>
/// <remarks>
/// <para>
/// The size/style parameters are applied inline, so a consumer can override the preset width
/// without a Tailwind build. <see cref="Side"/> docks the panel to an edge like a sheet; the
/// <c>data-side</c> attribute is always rendered for styling hooks.
/// </para>
/// <para>
/// With <see cref="ShadcnOpenRoot.Portal"/> on, the stable host wrapper is moved into
/// <see cref="ShadcnOpenRoot.Container"/> (or <c>document.body</c>) by <c>dp-shadcn.js</c>
/// (<c>portalToBody</c>) and returned on dispose (<c>restorePortal</c>). The flag is opt-in and
/// defaults to <see langword="false"/>, so the default markup and stacking are unchanged.
/// </para>
/// <para>
/// <see cref="Draggable"/> and <see cref="Resizable"/> render the drag handle and resize handles
/// used by <c>dp-dialog.js</c>. Drag/resize clamp to the viewport and keep the resulting rectangle
/// in inline styles, so the panel stays where the user left it until it is reopened.
/// </para>
/// </remarks>
public partial class DialogContent : ShadcnOverlayBase
{
    /// <summary>Razor-class-library asset path of the drag/resize module.</summary>
    private const string DialogModulePath = "./_content/DB.Blazor.ShadcnUI/dp-dialog.js";

    private ElementReference _panel;
    private ElementReference _portalHost;
    private IJSObjectReference? _dialogModule;
    private DotNetObjectReference<DialogContent>? _dialogSelf;
    private bool _dialogBound;
    private bool _dialogBinding;
    private bool _dialogDisposed;
    private string? _dialogSignature;

    /// <summary>The dialog root this content belongs to.</summary>
    [CascadingParameter]
    public Dialog? Root { get; set; }

    /// <summary>Subscribes to the root state so a nested/consumer-rendered panel updates on close.</summary>
    protected override void OnInitialized()
    {
        base.OnInitialized();
        if (Root is not null)
        {
            Root.Changed += HandleRootChanged;
        }
    }

    private void HandleRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Renders the built-in close button (shadcn's <c>showCloseButton</c>).</summary>
    [Parameter]
    public bool ShowCloseButton { get; set; } = true;

    /// <summary>Edge the panel is docked to; <see cref="DialogSide.Center"/> by default.</summary>
    [Parameter]
    public DialogSide Side { get; set; }

    /// <summary>Panel width as a CSS length; <see langword="null"/> keeps the preset width.</summary>
    [Parameter]
    public string? Width { get; set; }

    /// <summary>Panel height as a CSS length; <see langword="null"/> keeps the content height.</summary>
    [Parameter]
    public string? Height { get; set; }

    /// <summary>Minimum panel width as a CSS length.</summary>
    [Parameter]
    public string? MinWidth { get; set; }

    /// <summary>Minimum panel height as a CSS length.</summary>
    [Parameter]
    public string? MinHeight { get; set; }

    /// <summary>Enables pointer dragging by the header strip.</summary>
    [Parameter]
    public bool Draggable { get; set; }

    /// <summary>Enables pointer resizing by the bottom/right handles.</summary>
    [Parameter]
    public bool Resizable { get; set; }

    /// <summary>
    /// Focuses the first focusable element of the panel (falling back to the panel) after it opens.
    /// </summary>
    [Parameter]
    public bool AutoFocusFirstElement { get; set; }

    /// <summary>Closes the panel when the overlay is clicked; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool CloseOnOverlayClick { get; set; } = true;

    /// <summary>Closes the panel on Escape; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool CloseOnEscape { get; set; } = true;

    /// <summary>Applies the modal focus trap, scroll lock and Escape handling; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool Modal { get; set; } = true;

    /// <summary>
    /// Returns focus to the element that opened the dialog when it closes; <see langword="true"/>
    /// by default. When <see langword="false"/> the opener keeps no focus.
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
    /// <c>aria-labelledby</c>, so a dialog without a title is still named.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Text direction of the panel: <c>ltr</c>, <c>rtl</c> or <see langword="null"/> for the
    /// document default.
    /// </summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <summary>Inline <c>z-index</c> of the overlay and panel; 50 by default.</summary>
    [Parameter]
    public int ZIndex { get; set; } = 50;

    /// <summary>Class list applied to the overlay/host wrapper rather than the panel.</summary>
    [Parameter]
    public string? WrapperClass { get; set; }

    /// <summary>Reports the final panel rectangle to <see cref="BoundsChanged"/> after a drag or resize.</summary>
    [Parameter]
    public bool ReportBounds { get; set; }

    /// <summary>Raised with the final rectangle after a drag or resize when <see cref="ReportBounds"/> is set.</summary>
    [Parameter]
    public EventCallback<DialogBounds> BoundsChanged { get; set; }

    /// <summary>Dialog body.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The last rectangle reported by the browser, if any.</summary>
    public DialogBounds? LastBounds { get; private set; }

    /// <summary>The rendered <c>data-side</c> value.</summary>
    private string SideValue => Side switch
    {
        DialogSide.Start => "start",
        DialogSide.End => "end",
        DialogSide.Top => "top",
        DialogSide.Bottom => "bottom",
        _ => "center",
    };

    /// <summary>The panel classes of the active side; upstream's centered list is the default.</summary>
    private string BaseClasses => Side switch
    {
        DialogSide.Start => "cn-dialog-content fixed inset-y-0 left-0 z-50 h-full w-full max-w-[calc(100%-2rem)] outline-none sm:max-w-sm",
        DialogSide.End => "cn-dialog-content fixed inset-y-0 right-0 z-50 h-full w-full max-w-[calc(100%-2rem)] outline-none sm:max-w-sm",
        DialogSide.Top => "cn-dialog-content fixed inset-x-0 top-0 z-50 max-h-[80vh] w-full max-w-[calc(100%-2rem)] outline-none",
        DialogSide.Bottom => "cn-dialog-content fixed inset-x-0 bottom-0 z-50 max-h-[80vh] w-full max-w-[calc(100%-2rem)] outline-none",
        _ => "cn-dialog-content fixed top-1/2 left-1/2 z-50 w-full -translate-x-1/2 -translate-y-1/2 outline-none",
    };

    /// <summary>The panel style: consumer style, then the size, min-size and stacking declarations.</summary>
    /// <remarks>
    /// A centered panel is kept on screen with <c>inset: 0; margin: auto</c> instead of the
    /// <c>-translate-x/y-1/2</c> classes: a transform makes the panel the containing block of the
    /// <c>position: fixed</c> floating layers inside it (select lists, menus, popovers), and their
    /// viewport coordinates then place them in a corner. Without the transform they resolve against
    /// the viewport, which is what <c>positionFloating</c> computes.
    /// </remarks>
    private string? PanelStyle => StyleWith(
        Length("width", Width),
        Length("height", Height),
        Length("min-width", MinWidth),
        Length("min-height", MinHeight),
        Side == DialogSide.Center
            ? "transform: none; translate: none; rotate: none; scale: none; top: 0; right: 0; bottom: 0; left: 0; margin: auto"
                + (HasHeight ? null : "; height: fit-content")
            : null,
        $"z-index: {ZIndex}",
        HasWidth || HasHeight ? "max-width: calc(100vw - 2rem)" : null,
        HasHeight ? "max-height: calc(100vh - 2rem)" : null);

    /// <summary>The overlay shares the panel's stacking order.</summary>
    private string OverlayStyle => $"z-index: {ZIndex}";

    /// <summary>True when the drag/resize/focus module has something to do.</summary>
    private bool NeedsDialogModule => Draggable || Resizable || AutoFocusFirstElement || (!Modal && CloseOnEscape);

    /// <summary>The options a binding was created with; a change rebinds the module.</summary>
    private string DialogSignature =>
        $"{Draggable}|{Resizable}|{AutoFocusFirstElement}|{CloseOnEscape}|{Modal}|{ReportBounds}";

    private bool HasWidth => !string.IsNullOrWhiteSpace(Width);

    private bool HasHeight => !string.IsNullOrWhiteSpace(Height);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var open = Root?.IsVisible == true;
        await SyncPortalAsync(_portalHost, Root?.Portal == true, Root?.Container);

        if (Modal)
        {
            await SyncAsync(_panel, Root?.ContentId, open, TrapFocus, RestoreFocus);
        }
        else
        {
            await HideModalAsync();
        }

        await SyncDialogAsync(open);
    }

    /// <summary>
    /// Called by <c>dp-dialog.js</c> with the final rectangle of a drag/resize. The last value is
    /// kept on <see cref="LastBounds"/> so a consumer can persist it.
    /// </summary>
    /// <param name="x">Left edge in viewport pixels.</param>
    /// <param name="y">Top edge in viewport pixels.</param>
    /// <param name="width">Panel width in pixels.</param>
    /// <param name="height">Panel height in pixels.</param>
    [JSInvokable]
    public async Task OnDialogBoundsChanged(double x, double y, double width, double height)
    {
        LastBounds = new DialogBounds(x, y, width, height);
        await BoundsChanged.InvokeAsync(LastBounds.Value);
    }

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => CloseOnEscape ? CloseAsync() : Task.CompletedTask;

    /// <inheritdoc />
    protected override async ValueTask DisposeOverlayAsync()
    {
        if (Root is not null)
        {
            Root.Changed -= HandleRootChanged;
        }

        _dialogDisposed = true;
        await UnbindDialogAsync();
        _dialogSelf?.Dispose();
        _dialogSelf = null;
    }

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;

    private Task OnOverlayClickAsync() => CloseOnOverlayClick ? CloseAsync() : Task.CompletedTask;

    private static string? Length(string name, string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : $"{name}: {value.Trim()}";

    private async Task SyncDialogAsync(bool open)
    {
        if (_dialogDisposed || _dialogBinding)
        {
            return;
        }

        if (!open || !NeedsDialogModule)
        {
            await UnbindDialogAsync();
            return;
        }

        var signature = DialogSignature;
        if (_dialogBound && signature == _dialogSignature)
        {
            return;
        }

        _dialogBinding = true;
        try
        {
            if (_dialogBound)
            {
                await UnbindDialogAsync();
            }

            _dialogModule ??= await ShadcnJs.ImportAsync(Js, DialogModulePath);
            if (_dialogModule is null)
            {
                // A hand-written JS runtime mock can answer the import with null: the markup is
                // still correct, only drag/resize/focus are missing.
                return;
            }

            _dialogSelf ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_dialogModule, "bindDialog", _panel, _dialogSelf, new
            {
                draggable = Draggable,
                resizable = Resizable,
                autoFocus = AutoFocusFirstElement,
                closeOnEscape = CloseOnEscape,
                modal = Modal,
                reportBounds = ReportBounds,
            });
            _dialogBound = true;
            _dialogSignature = signature;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException or OperationCanceledException)
        {
            // Prerender or a disconnected circuit: keep the request so a later render can retry.
            _dialogBound = false;
            _dialogSignature = null;
        }
        finally
        {
            _dialogBinding = false;
        }
    }

    private async Task UnbindDialogAsync()
    {
        if (!_dialogBound)
        {
            _dialogSignature = null;
            return;
        }

        _dialogBound = false;
        _dialogSignature = null;

        if (_dialogModule is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_dialogModule, "unbindDialog", _panel);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // The panel went away with the renderer: nothing left to release.
        }
    }


    private string? Classes => MergeClass(BaseClasses);

}
