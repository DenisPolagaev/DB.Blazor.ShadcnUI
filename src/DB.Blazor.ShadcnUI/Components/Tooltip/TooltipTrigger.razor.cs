using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TooltipTrigger : ShadcnPart
{
    [CascadingParameter] private Tooltip? Root { get; set; }

    [CascadingParameter] private TooltipSettings? Settings { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

    private ElementReference _trigger;
    private DotNetObjectReference<TooltipTrigger>? _self;
    private IJSObjectReference? _module;
    private bool? _lastVisible;
    private bool _adopted;

    private CancellationTokenSource? _pending;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_adopted)
        {
            // The wrapper is renderless: the ARIA state belongs on the control the consumer passed.
            _adopted = await TriggerA11y.AdoptAsync(Js, _trigger);
        }

        var visible = Root?.IsVisible == true;
        if (!firstRender && visible == _lastVisible)
        {
            return;
        }

        _lastVisible = visible;

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            _self ??= DotNetObjectReference.Create(this);
            if (firstRender)
            {
                await ShadcnJs.InvokeVoidAsync(_module, "bindHoverTrigger", _trigger, _self, new
                {
                    contentId = Root?.ContentId,
                    interactive = Root?.Interactive ?? true,
                });
            }

            // Radix attaches the content listeners when the panel mounts; the trigger renders in the
            // same batch, so this render is the moment the panel element exists (or disappears).
            await ShadcnJs.InvokeVoidAsync(_module, "syncHoverContent", Root?.TriggerId);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <summary>The pointer entered the trigger (a move, like Radix's <c>onPointerMove</c>), or focus arrived.</summary>
    [JSInvokable]
    public void RequestOpen()
    {
        if (Root?.Disabled == true)
        {
            return;
        }

        OpenDelayed();
    }

    /// <summary>The pointer left the trigger and cannot reach the content: close unless it is hovered.</summary>
    [JSInvokable]
    public void RequestClose()
    {
        // A pending delayed open must not fire after the pointer already left the trigger.
        _pending?.Cancel();
        _ = Root?.HandleTriggerLeaveAsync();
    }

    /// <summary>An immediate close: blur, click, pointer down (Radix's <c>onBlur</c>/<c>onClick</c>).</summary>
    [JSInvokable]
    public void RequestDismiss()
    {
        _pending?.Cancel();
        _ = Root?.CloseAsync();
    }

    /// <summary>The hover bridge reports whether the pointer is over the content.</summary>
    [JSInvokable]
    public void SetContentHovered(bool hovered) => Root?.SetContentHovered(hovered);

    private void OpenDelayed()
    {
        if (Root is null)
        {
            return;
        }

        _pending?.Cancel();
        _pending?.Dispose();
        _pending = new CancellationTokenSource();
        _ = OpenAsync(_pending.Token);
    }

    private async Task OpenAsync(CancellationToken token)
    {
        try
        {
            var delay = Settings?.DelayDuration ?? 0;
            if (delay > 0)
            {
                await Task.Delay(delay, token);
            }

            if (!token.IsCancellationRequested && Root is not null)
            {
                await Root.ShowAsync();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _pending?.Cancel();
        _pending?.Dispose();

        if (_module is not null)
        {
            try
            {
                // Detaches the trigger/content listeners and the grace-area listener the module
                // keeps on `document` while the pointer travels to the panel.
                await ShadcnJs.InvokeVoidAsync(_module, "unbindHoverTrigger", _trigger);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        await TriggerA11y.ReleaseAsync(Js, _trigger);
        _self?.Dispose();
    }

}
