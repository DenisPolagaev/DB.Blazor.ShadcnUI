using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class HoverCardTrigger : ShadcnPart
{
    [CascadingParameter] private HoverCard? Root { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

    private ElementReference _trigger;
    private DotNetObjectReference<HoverCardTrigger>? _self;
    private IJSObjectReference? _module;

    private CancellationTokenSource? _open;
    private CancellationTokenSource? _close;
    private bool? _lastVisible;
    private bool _adopted;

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
                // A content id switches the module from "simple hover" (close on leave) to the
                // trigger↔panel bridge with a grace area, which is what makes the card hoverable.
                await ShadcnJs.InvokeVoidAsync(_module, "bindHoverTrigger", _trigger, _self, new { contentId = Root?.ContentId });
            }

            // The panel mounts in the same batch as this render: attach or detach its listeners.
            await ShadcnJs.InvokeVoidAsync(_module, "syncHoverContent", Root?.TriggerId);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <summary>The browser entered or focused the trigger (the wrapper has no box of its own).</summary>
    [JSInvokable]
    public void RequestOpen()
    {
        if (Root?.Disabled == true)
        {
            return;
        }

        Cancel(ref _close);
        Cancel(ref _open);
        _open = new CancellationTokenSource();
        _ = OpenAsync(_open.Token);
    }

    /// <summary>The browser left or blurred the trigger.</summary>
    [JSInvokable]
    public void RequestClose()
    {
        Cancel(ref _open);
        Cancel(ref _close);
        _close = new CancellationTokenSource();
        _ = CloseAsync(_close.Token);
    }

    private async Task OpenAsync(CancellationToken token)
    {
        try
        {
            var delay = Root?.OpenDelay ?? 0;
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

    private async Task CloseAsync(CancellationToken token)
    {
        try
        {
            var delay = Root?.CloseDelay ?? 0;
            if (delay > 0)
            {
                await Task.Delay(delay, token);
            }

            if (!token.IsCancellationRequested && Root is not null)
            {
                await Root.CloseAsync();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static void Cancel(ref CancellationTokenSource? source)
    {
        source?.Cancel();
        source?.Dispose();
        source = null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Cancel(ref _open);
        Cancel(ref _close);

        if (_module is not null)
        {
            try
            {
                // Detaches the pointer/focus listeners the module attached to the control the
                // consumer passed as ChildContent.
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
