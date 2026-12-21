using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Toaster : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-toast.js";

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Toaster>? _self;
    private bool _swipeBound;
    /// <summary>How long a toast that does not set its own duration stays on screen.</summary>
    [Parameter] public int DurationMilliseconds { get; set; } = 4000;

    /// <summary>Where the stack sits on screen; bottom-right by default (Sonner's default).</summary>
    [Parameter] public ToasterPosition Position { get; set; } = ToasterPosition.BottomRight;

    /// <summary>
    /// Maximum number of toasts rendered at once, keeping the newest. <see langword="null"/> or a
    /// non-positive value renders every queued toast.
    /// </summary>
    [Parameter] public int? MaxToasts { get; set; }

    /// <summary>
    /// Whether toasts render their close button by default; <see langword="true"/> by default. A
    /// toast whose <see cref="ToastOptions.CloseButton"/> is <see langword="false"/> never renders
    /// one.
    /// </summary>
    [Parameter] public bool CloseButton { get; set; } = true;

    /// <summary>
    /// Lays the stack out expanded (the default, matching the previous behaviour) or as a compact
    /// overlapping stack when <see langword="false"/>.
    /// </summary>
    [Parameter] public bool Expand { get; set; } = true;

    /// <summary>CSS length added as the stack padding, overriding the preset <c>p-4</c> when set.</summary>
    [Parameter] public string? Offset { get; set; }

    /// <summary>Accessible name of the notification region; defaults to the localized "Notifications".</summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>
    /// Enables pointer/touch swipe-to-dismiss on dismissible toasts (<see langword="true"/> by
    /// default, matching Sonner). A toast with <see cref="ToastOptions.Dismissible"/> false never
    /// swipes away; interactive children (buttons, links, fields) keep their own pointer gestures.
    /// </summary>
    [Parameter] public bool SwipeToDismiss { get; set; } = true;

    private const int CloseAnimationMilliseconds = 200;

    private readonly HashSet<Guid> _closing = new();
    private readonly HashSet<Guid> _focusPaused = new();
    private readonly Dictionary<Guid, ToastTimerState> _timers = new();
    private readonly Dictionary<Guid, ToastHandlers> _handlers = new();

    private bool _disposed;

    /// <summary>Injected JS runtime.</summary>
    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>The newest toasts, capped by <see cref="MaxToasts"/>.</summary>
    private IEnumerable<ToastMessage> VisibleToasts =>
        MaxToasts is > 0 ? Toasts.Toasts.Take(MaxToasts.Value) : Toasts.Toasts;

    /// <summary>The <c>data-position</c> value used for styling hooks and tests.</summary>
    private string PositionValue => Position switch
    {
        ToasterPosition.TopLeft => "top-left",
        ToasterPosition.TopCenter => "top-center",
        ToasterPosition.TopRight => "top-right",
        ToasterPosition.BottomLeft => "bottom-left",
        ToasterPosition.BottomCenter => "bottom-center",
        _ => "bottom-right",
    };

    /// <summary>Positioning classes of the stack; the default reproduces the bottom-right preset.</summary>
    private string PositionClasses => Position switch
    {
        ToasterPosition.TopLeft => "top-0 left-0 items-start",
        ToasterPosition.TopCenter => "top-0 inset-x-0 items-center",
        ToasterPosition.TopRight => "top-0 right-0 items-end",
        ToasterPosition.BottomLeft => "bottom-0 left-0 items-start",
        ToasterPosition.BottomCenter => "bottom-0 inset-x-0 items-center",
        _ => "inset-x-0 bottom-0 items-center sm:items-end",
    };

    private string? Classes => MergeClass(Cx(
        "toaster group pointer-events-none fixed z-50 flex flex-col p-4",
        Expand ? "gap-2" : "gap-0",
        PositionClasses));

    private string? OffsetStyle =>
        string.IsNullOrWhiteSpace(Offset) ? null : $"padding: {Offset.Trim()}";

    protected override void OnInitialized() => Toasts.Changed += HandleChanged;

    protected override void OnParametersSet() => ReconcileTimers();

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(
                _module,
                "bindToaster",
                _root,
                _self,
                new { swipeToDismiss = SwipeToDismiss });
            _swipeBound = true;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender / disconnected circuit: the queue still works without pointer gestures.
            _swipeBound = false;
        }
    }

    /// <summary>Called by <c>dp-toast.js</c> when a toast was dragged past the dismiss threshold.</summary>
    /// <param name="id">The <c>ToastMessage.Id</c> of the swiped toast.</param>
    [JSInvokable]
    public Task OnToastSwiped(string? id)
    {
        if (_disposed || !Guid.TryParse(id, out var toastId) || FindToast(toastId) is null)
        {
            return Task.CompletedTask;
        }

        return DismissAnimatedAsync(toastId);
    }

    private async Task UnbindAsync()
    {
        if (!_swipeBound || _module is null)
        {
            return;
        }

        _swipeBound = false;
        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindToaster", _root);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <summary>Re-renders the stack and reconciles the per-toast countdowns with the queue.</summary>
    private void HandleChanged() => _ = InvokeAsync(() =>
    {
        if (_disposed)
        {
            return;
        }

        ReconcileTimers();
        StateHasChanged();
    });

    /// <summary>
    /// Starts a countdown for every new toast, stops the ones that left the queue and restarts a
    /// countdown whose toast received a new duration through <see cref="ToastService.Update(Guid, ToastOptions)"/>.
    /// </summary>
    private void ReconcileTimers()
    {
        if (_disposed)
        {
            return;
        }

        var live = Toasts.Toasts.Select(toast => toast.Id).ToHashSet();
        foreach (var stale in _timers.Keys.Where(id => !live.Contains(id)).ToArray())
        {
            if (_timers.Remove(stale, out var state))
            {
                Cancel(state);
            }
        }

        foreach (var stale in _handlers.Keys.Where(id => !live.Contains(id)).ToArray())
        {
            _handlers.Remove(stale);
        }

        foreach (var toast in Toasts.Toasts)
        {
            var duration = ResolveDuration(toast);
            if (_timers.TryGetValue(toast.Id, out var state))
            {
                if (state.Duration == duration)
                {
                    continue;
                }

                Cancel(state);
                state.Duration = duration;
                state.Remaining = duration ?? TimeSpan.Zero;
                if (duration is null)
                {
                    state.PauseDepth = 0;
                }
                else if (state.PauseDepth == 0)
                {
                    StartCountdown(toast.Id, state);
                }
                else
                {
                    state.StartedAt = DateTimeOffset.UtcNow;
                }
            }
            else if (duration is not null)
            {
                state = new ToastTimerState { Duration = duration, Remaining = duration.Value };
                _timers[toast.Id] = state;
                StartCountdown(toast.Id, state);
            }
        }
    }

    /// <summary>The effective duration of a toast, or <see langword="null"/> when it does not expire.</summary>
    private TimeSpan? ResolveDuration(ToastMessage toast)
    {
        if (!toast.Dismissible)
        {
            return null;
        }

        var duration = toast.Duration ?? TimeSpan.FromMilliseconds(DurationMilliseconds);
        return duration > TimeSpan.Zero ? duration : null;
    }

    /// <summary>
    /// Pauses once per toast even when both <c>focus</c> and <c>focusin</c> fire for the same
    /// element (the browser dispatches both for the toast itself).
    /// </summary>
    private void PauseFocus(Guid id)
    {
        if (_focusPaused.Add(id))
        {
            PauseTimer(id);
        }
    }

    /// <summary>Resumes once the toast has neither focus nor a focused child.</summary>
    private void ResumeFocus(Guid id)
    {
        if (_focusPaused.Remove(id))
        {
            ResumeTimer(id);
        }
    }

    /// <summary>Stops the countdown while the pointer is over the toast or a child has focus.</summary>
    private void PauseTimer(Guid id)
    {
        if (_disposed || !_timers.TryGetValue(id, out var state) || state.Duration is null)
        {
            return;
        }

        state.PauseDepth++;
        if (state.PauseDepth > 1)
        {
            return;
        }

        state.Remaining -= DateTimeOffset.UtcNow - state.StartedAt;
        if (state.Remaining < TimeSpan.Zero)
        {
            state.Remaining = TimeSpan.Zero;
        }

        Cancel(state);
    }

    /// <summary>Resumes the remaining countdown once neither the pointer nor focus holds it.</summary>
    private void ResumeTimer(Guid id)
    {
        if (_disposed || !_timers.TryGetValue(id, out var state) || state.PauseDepth == 0)
        {
            return;
        }

        state.PauseDepth--;
        if (state.PauseDepth > 0 || state.Duration is null)
        {
            return;
        }

        if (state.Remaining <= TimeSpan.Zero)
        {
            _ = InvokeAsync(() => DismissAnimatedAsync(id));
        }
        else
        {
            StartCountdown(id, state);
        }
    }

    /// <summary>Restarts the countdown of one toast from its remaining time.</summary>
    private void StartCountdown(Guid id, ToastTimerState state)
    {
        Cancel(state);
        state.Cancellation = new CancellationTokenSource();
        state.StartedAt = DateTimeOffset.UtcNow;
        _ = CountdownAsync(id, state.Remaining, state.Cancellation.Token);
    }

    /// <summary>Waits for the remaining duration and then plays the exit animation.</summary>
    private async Task CountdownAsync(Guid id, TimeSpan remaining, CancellationToken token)
    {
        try
        {
            await Task.Delay(remaining, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (_disposed || token.IsCancellationRequested)
        {
            return;
        }

        await InvokeAsync(() => DismissAnimatedAsync(id));
    }

    /// <summary>Cancels and disposes the countdown of one toast.</summary>
    private static void Cancel(ToastTimerState state)
    {
        state.Cancellation?.Cancel();
        state.Cancellation?.Dispose();
        state.Cancellation = null;
    }

    private static bool IsAssertive(ToastType type) => type is ToastType.Error or ToastType.Warning;

    private static string TypeName(ToastType type) => type switch
    {
        ToastType.Success => "success",
        ToastType.Info => "info",
        ToastType.Warning => "warning",
        ToastType.Error => "error",
        ToastType.Loading => "loading",
        _ => "default",
    };

    /// <summary>The cached event handlers of one toast, keyed by its id.</summary>
    private ToastHandlers HandlerFor(Guid id)
    {
        if (!_handlers.TryGetValue(id, out var handlers))
        {
            handlers = new ToastHandlers(id, this);
            _handlers[id] = handlers;
        }

        return handlers;
    }

    private ToastMessage? FindToast(Guid id)
    {
        foreach (var toast in Toasts.Toasts)
        {
            if (toast.Id == id)
            {
                return toast;
            }
        }

        return null;
    }

    /// <summary>Invokes the body click callback; the close and action buttons stop propagation.</summary>
    private async Task HandleClickAsync(Guid id)
    {
        if (FindToast(id) is { OnClick: { } onClick } toast)
        {
            await onClick(toast);
        }
    }

    /// <summary>Activates a clickable toast from the keyboard, mirroring a native button.</summary>
    private async Task HandleKeyDownAsync(Guid id, KeyboardEventArgs args)
    {
        if (args.Key is "Enter" or " " && FindToast(id) is { OnClick: { } onClick } toast)
        {
            await onClick(toast);
        }
    }

    /// <summary>Invokes the action callback with the toast, so it sees <see cref="ToastMessage.Payload"/>.</summary>
    private async Task InvokeActionAsync(Guid id)
    {
        if (FindToast(id) is { Action: { } action } toast)
        {
            await action(toast);
        }
    }

    /// <summary>Marks the toast `closed`, lets the exit animation play, then removes it.</summary>
    private async Task DismissAnimatedAsync(Guid id)
    {
        if (_disposed || !_closing.Add(id))
        {
            return;
        }

        await InvokeAsync(StateHasChanged);

        try
        {
            await Task.Delay(CloseAnimationMilliseconds);
        }
        finally
        {
            _closing.Remove(id);
            if (!_disposed)
            {
                Toasts.Dismiss(id);
            }
        }

        if (!_disposed)
        {
            await InvokeAsync(StateHasChanged);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _ = UnbindAsync();
        Cleanup();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await UnbindAsync();
        Cleanup();
    }

    private void Cleanup()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Toasts.Changed -= HandleChanged;
        foreach (var state in _timers.Values)
        {
            Cancel(state);
        }

        _timers.Clear();
        _closing.Clear();
        _focusPaused.Clear();
        _handlers.Clear();
        _self?.Dispose();
        _self = null;
    }

    /// <summary>
    /// The per-toast event handlers. They are created once and reused, so a render does not allocate
    /// a closure for every handler on every toast.
    /// </summary>
    private sealed class ToastHandlers(Guid id, Toaster owner)
    {
        public Func<Task> Click { get; } = () => owner.HandleClickAsync(id);

        public Func<KeyboardEventArgs, Task> KeyDown { get; } = args => owner.HandleKeyDownAsync(id, args);

        public Action Enter { get; } = () => owner.PauseTimer(id);

        public Action Leave { get; } = () => owner.ResumeTimer(id);

        public Action FocusIn { get; } = () => owner.PauseFocus(id);

        public Action FocusOut { get; } = () => owner.ResumeFocus(id);

        public Func<Task> Close { get; } = () => owner.DismissAnimatedAsync(id);

        public Func<Task> RunAction { get; } = () => owner.InvokeActionAsync(id);
    }

    /// <summary>The countdown state of one visible toast.</summary>
    private sealed class ToastTimerState
    {
        /// <summary>The effective duration, or <see langword="null"/> when the toast does not expire.</summary>
        public TimeSpan? Duration { get; set; }

        /// <summary>The time left before the next auto-dismiss.</summary>
        public TimeSpan Remaining { get; set; }

        /// <summary>When the current countdown started.</summary>
        public DateTimeOffset StartedAt { get; set; }

        /// <summary>How many hover/focus sources currently hold the countdown.</summary>
        public int PauseDepth { get; set; }

        /// <summary>The cancellation source of the running countdown.</summary>
        public CancellationTokenSource? Cancellation { get; set; }
    }
}
