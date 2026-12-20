using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>DrawerContent</c>: a modal panel docked to an edge. <c>dp-drawer.js</c> adds the
/// swipe-to-dismiss gesture and, when the bottom drawer has snap points, the drag between them.
/// </summary>
public partial class DrawerContent : ShadcnOverlayBase
{
    /// <summary>Razor-class-library asset path of the swipe bridge; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-drawer.js";

    private ElementReference _portalHost;
    private ElementReference _panel;
    private IJSObjectReference? _swipeModule;
    private DotNetObjectReference<DrawerContent>? _swipeSelf;
    private bool _swipeBound;
    private string? _boundDirection;
    private string? _boundAxis;
    private string? _boundSnapSignature;

    /// <summary>The drawer root this content belongs to.</summary>
    [CascadingParameter]
    public Drawer? Root { get; set; }

    /// <summary>
    /// Returns focus to the element that opened the drawer when it closes; <see langword="true"/>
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

        var open = Root?.IsOpen == true;
        // `IsVisible` also covers the two-phase close: the modal stack stays attached while the
        // exit animation plays, but the swipe gesture must not start on a closing panel.
        await SyncAsync(_panel, Root?.ContentId, Root?.IsVisible == true, TrapFocus, RestoreFocus);

        if (open)
        {
            await BindSwipeAsync();
        }
        else
        {
            await UnbindSwipeAsync();
        }
    }

    /// <inheritdoc />
    protected override Task RequestDismissAsync() => Root?.CloseAsync() ?? Task.CompletedTask;

    /// <summary>Called by the swipe module after the popup has animated off-screen.</summary>
    [JSInvokable]
    public Task OnSwipeDismissed() => Root?.CloseAsync() ?? Task.CompletedTask;

    /// <summary>Called by the swipe module when a drag settles on a new snap point.</summary>
    [JSInvokable]
    public Task OnSnapPointChanged(double? value) =>
        Root?.NotifySnapPointChanged(value) ?? Task.CompletedTask;

    /// <inheritdoc />
    protected override async ValueTask DisposeOverlayAsync()
    {
        await UnbindSwipeAsync();
        _swipeSelf?.Dispose();
        _swipeSelf = null;
    }

    private async Task BindSwipeAsync()
    {
        if (Root is null)
        {
            return;
        }

        var direction = Root.SwipeDirectionValue;
        var axis = Root.SwipeAxisValue;
        var snapSignature = Root.HasSnapPoints
            ? $"{string.Join(',', Root.SnapPoints!)}|{Root.DefaultSnapPoint}|{Root.SnapToSequentialPoints}"
            : null;
        if (_swipeBound &&
            _boundDirection == direction &&
            _boundAxis == axis &&
            _boundSnapSignature == snapSignature)
        {
            return;
        }

        await UnbindSwipeAsync();

        try
        {
            _swipeModule ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_swipeModule is null)
            {
                // A hand-written JS runtime mock can answer the import with null: the markup is
                // still correct, only the gesture is missing.
                return;
            }

            _swipeSelf ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_swipeModule, "bindDrawerContent", _panel, _swipeSelf, new
            {
                swipeDirection = direction,
                swipeAxis = axis,
                snapPoints = Root.HasSnapPoints ? Root.SnapPoints : null,
                defaultSnapPoint = Root.DefaultSnapPoint,
                snapToSequentialPoints = Root.SnapToSequentialPoints,
            });
            _swipeBound = true;
            _boundDirection = direction;
            _boundAxis = axis;
            _boundSnapSignature = snapSignature;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException or OperationCanceledException)
        {
            // Prerender or a disconnected circuit: the next render retries.
            _swipeBound = false;
        }
    }

    private async Task UnbindSwipeAsync()
    {
        if (!_swipeBound)
        {
            return;
        }

        _swipeBound = false;
        _boundDirection = null;
        _boundAxis = null;
        _boundSnapSignature = null;

        if (_swipeModule is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_swipeModule, "unbindDrawerContent", _panel);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException or OperationCanceledException)
        {
            // The panel is already gone (prerender teardown or a closed circuit): nothing to release.
        }
    }

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;


    private string? Classes => MergeClass("cn-drawer-content cn-drawer-popup group/drawer-content group/drawer-popup data-[swipe-axis=x]:flex-row fixed z-50 duration-200 data-open:animate-in data-open:fade-in-0 data-[vaul-drawer-direction=bottom]:data-open:slide-in-from-bottom-10 data-[vaul-drawer-direction=left]:data-open:slide-in-from-left-10 data-[vaul-drawer-direction=right]:data-open:slide-in-from-right-10 data-[vaul-drawer-direction=top]:data-open:slide-in-from-top-10 data-closed:animate-out data-closed:fade-out-0 data-[vaul-drawer-direction=bottom]:data-closed:slide-out-to-bottom-10 data-[vaul-drawer-direction=left]:data-closed:slide-out-to-left-10 data-[vaul-drawer-direction=right]:data-closed:slide-out-to-right-10 data-[vaul-drawer-direction=top]:data-closed:slide-out-to-top-10 data-[vaul-drawer-direction=bottom]:inset-x-0 data-[vaul-drawer-direction=bottom]:bottom-0 data-[vaul-drawer-direction=bottom]:mt-24 data-[vaul-drawer-direction=bottom]:max-h-[80vh] data-[vaul-drawer-direction=left]:inset-y-0 data-[vaul-drawer-direction=left]:left-0 data-[vaul-drawer-direction=left]:w-3/4 data-[vaul-drawer-direction=right]:inset-y-0 data-[vaul-drawer-direction=right]:right-0 data-[vaul-drawer-direction=right]:w-3/4 data-[vaul-drawer-direction=top]:inset-x-0 data-[vaul-drawer-direction=top]:top-0 data-[vaul-drawer-direction=top]:mb-24 data-[vaul-drawer-direction=top]:max-h-[80vh] data-[vaul-drawer-direction=left]:sm:max-w-sm data-[vaul-drawer-direction=right]:sm:max-w-sm");

}
