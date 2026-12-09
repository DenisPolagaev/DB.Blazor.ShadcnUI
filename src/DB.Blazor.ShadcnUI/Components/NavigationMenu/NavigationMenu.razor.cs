using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenu<TItem> : ShadcnComponent
{
    private const int CloseDelayMilliseconds = 150;
    private const int ExitAnimationMilliseconds = 100;

    private readonly List<NavigationMenuItem<TItem>> _items = [];
    private readonly List<INavigationMenuItemContext> _itemContexts = [];

    private TItem? _uncontrolledValue;
    private TItem? _previousValue;
    private bool _exiting;
    private bool _viewportClosing;
    private bool _isOpenDelayed = true;
    private bool _rendered;
    private bool _disposed;
    private CancellationTokenSource? _openCts;
    private CancellationTokenSource? _closeCts;
    private CancellationTokenSource? _skipCts;
    private CancellationTokenSource? _exitCts;

    /// <summary>Raised after every value change; the parts subscribe to re-render with the new state.</summary>
    internal event Action? StateChanged;

    /// <summary>
    /// Renders the single shared <c>NavigationMenuViewport</c> at the end of the nav (Radix's
    /// <c>viewport</c> prop). With <c>false</c> each content is rendered inline inside its item.
    /// </summary>
    [Parameter]
    public bool Viewport { get; set; } = true;

    /// <summary><c>horizontal</c> (default) or <c>vertical</c>; drives <c>data-orientation</c> and the entry key.</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>Radix <c>delayDuration</c>: the hover delay before the first item opens (200 ms).</summary>
    [Parameter]
    public int DelayDuration { get; set; } = 200;

    /// <summary>
    /// Radix <c>skipDelayDuration</c>: after a menu closes, how long switching items still opens
    /// without the hover delay (300 ms).
    /// </summary>
    [Parameter]
    public int SkipDelayDuration { get; set; } = 300;

    /// <summary>Radix <c>activationMode</c>: hover/focus opening (<c>automatic</c>) or click only (<c>manual</c>).</summary>
    [Parameter]
    public NavigationMenuActivationMode ActivationMode { get; set; } = NavigationMenuActivationMode.Automatic;

    /// <summary>Text direction (<c>ltr</c>/<c>rtl</c>); <c>rtl</c> reverses the arrow-key order and the content motion.</summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <summary>Controlled open item value; <c>null</c> means closed.</summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>Open item value change callback (<c>@bind-Value</c>).</summary>
    [Parameter]
    public EventCallback<TItem?> ValueChanged { get; set; }

    /// <summary>Initial open item value for an uncontrolled menu.</summary>
    [Parameter]
    public TItem? DefaultValue { get; set; }

    /// <summary>Equality comparer for item values; defaults to <see cref="EqualityComparer{T}.Default"/>.</summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    /// <summary>The list, items, contents and indicator.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Declarative items: when set, the menu items (trigger + content) are generated from this
    /// collection instead of the manual <c>NavigationMenuItem</c> children.
    /// </summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Trigger content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Panel content when <see cref="Items"/> is set; defaults to <see cref="ToStringFunc"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ContentTemplate { get; set; }

    /// <summary>Converts an item to text for the default trigger and panel content.</summary>
    [Parameter]
    public Func<TItem?, string?>? ToStringFunc { get; set; }

    /// <summary>True when <see cref="ValueChanged"/> drives the open item (Radix's controlled <c>value</c>).</summary>
    internal bool IsControlled => ValueChanged.HasDelegate;

    /// <summary>The item value that is open; <c>null</c> means closed.</summary>
    internal TItem? CurrentValue => IsControlled ? Value : _uncontrolledValue;

    /// <summary>The value the root had before the latest change (drives the <c>to-*</c> motion).</summary>
    internal TItem? PreviousValue => _previousValue;

    /// <summary>True while an item is open.</summary>
    internal bool IsOpen => HasValue(CurrentValue);

    /// <summary>True while the viewport is rendered: open, or playing its exit animation.</summary>
    internal bool ViewportMounted => IsOpen || _viewportClosing;

    /// <summary>True when <see cref="Dir"/> is <c>rtl</c>.</summary>
    internal bool IsRtl => string.Equals(Dir, "rtl", StringComparison.OrdinalIgnoreCase);

    /// <summary><c>data-orientation</c> value.</summary>
    internal string OrientationValue => Orientation.ToDataValue();

    /// <summary>Items in render (registration) order - Radix's collection order.</summary>
    internal IReadOnlyList<NavigationMenuItem<TItem>> RegisteredItems => _items;

    /// <summary>Generated item list for <see cref="Items"/>; <c>null</c> for manual children.</summary>
    public RenderFragment? ItemsContent => Items is null ? null : BuildItemsContent;

    private void BuildItemsContent(RenderTreeBuilder builder)
    {
        var sequence = 0;
        foreach (var item in Items!)
        {
            builder.OpenComponent<NavigationMenuItem<TItem>>(sequence);
            builder.AddAttribute(sequence + 1, "Value", item);
            builder.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(menuItem =>
            {
                menuItem.OpenComponent<NavigationMenuTrigger>(sequence + 3);
                menuItem.AddAttribute(sequence + 4, "ChildContent", RenderItemContent(item));
                menuItem.CloseComponent();

                menuItem.OpenComponent<NavigationMenuContent>(sequence + 5);
                menuItem.AddAttribute(sequence + 6, "ChildContent", RenderContent(item));
                menuItem.CloseComponent();
            }));
            builder.CloseComponent();
            sequence += 10;
        }
    }

    internal string? TextOf(TItem item) =>
        ToStringFunc?.Invoke(item) ?? (item is null ? null : item.ToString());

    private RenderFragment RenderItemContent(TItem item) =>
        ItemTemplate is not null
            ? ItemTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    private RenderFragment RenderContent(TItem item) =>
        ContentTemplate is not null
            ? ContentTemplate(item)
            : content => content.AddContent(0, TextOf(item));

    internal IEqualityComparer<TItem> ItemComparer => Comparer ?? EqualityComparer<TItem>.Default;

    /// <summary>True when both values are the same item.</summary>
    internal bool ValuesEqual(TItem? left, TItem? right) => ItemComparer.Equals(left!, right!);

    /// <summary>
    /// True when <paramref name="value"/> represents an open item. <c>null</c> is closed; an empty
    /// string is also closed, which keeps the old <c>""</c> sentinel working for a controlled
    /// string menu.
    /// </summary>
    internal bool HasValue(TItem? value) =>
        value is not null && (value is not string text || text.Length > 0);

    /// <summary>True when <paramref name="value"/> is the open item.</summary>
    internal bool IsActive(TItem? value) => HasValue(CurrentValue) && ValuesEqual(CurrentValue, value);

    /// <summary>The item whose content is open.</summary>
    internal NavigationMenuItem<TItem>? ActiveItem => _items.FirstOrDefault(item => item.IsActive);

    /// <summary>The item whose content is still mounted while it animates out.</summary>
    internal NavigationMenuItem<TItem>? ExitingItem =>
        _exiting ? _items.FirstOrDefault(item => ValuesEqual(item.ItemValue, _previousValue)) : null;

    /// <summary>True while the content of <paramref name="value"/> has to stay in the DOM (open or exiting).</summary>
    internal bool IsContentMounted(TItem? value) =>
        ValuesEqual(CurrentValue, value)
        || (_exiting && ValuesEqual(_previousValue, value));

    /// <inheritdoc />
    protected override void OnInitialized() => _uncontrolledValue = DefaultValue;

    /// <summary>
    /// The content components register with their item during the first render pass, and the
    /// viewport renders after the list in that same pass — so a menu that starts open would show an
    /// empty viewport until the next state change. One refresh after the first render commits the
    /// registered contents, exactly once.
    /// </summary>
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        _rendered = true;
        if (firstRender && IsOpen)
        {
            Notify();
        }

        return Task.CompletedTask;
    }

    internal void RegisterItem(NavigationMenuItem<TItem> item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        _itemContexts.Add(item);
        RefreshWhenRendered();
    }

    internal void UnregisterItem(NavigationMenuItem<TItem> item)
    {
        if (_items.Remove(item))
        {
            _itemContexts.Remove(item);
            RefreshWhenRendered();
        }
    }

    /// <summary>Re-renders the parts after the current render pass (never during a render).</summary>
    internal void RefreshWhenRendered()
    {
        if (!_rendered || _disposed)
        {
            return;
        }

        _ = InvokeAsync(() =>
        {
            if (!_disposed)
            {
                Notify();
            }
        });
    }

    /// <summary>Opens <paramref name="value"/>, or closes the menu when it is <c>null</c> (Radix's <c>onValueChange</c>).</summary>
    internal async Task SetValueAsync(TItem? value)
    {
        var current = CurrentValue;
        if (ValuesEqual(current, value) || (!HasValue(current) && !HasValue(value)))
        {
            return;
        }

        Cancel(ref _openCts);
        Cancel(ref _closeCts);
        Cancel(ref _skipCts);

        _previousValue = current;
        _exiting = HasValue(current);
        _viewportClosing = !HasValue(value) && _exiting;
        ScheduleExit();

        if (HasValue(value))
        {
            // Radix clears the skip-delay window as soon as a new item opens, so switching between
            // triggers stays instant until the menu has been closed for `skipDelayDuration`.
            if (SkipDelayDuration > 0)
            {
                _isOpenDelayed = false;
            }
        }
        else
        {
            _skipCts = NewTimer();
            var token = _skipCts.Token;
            _ = RunAfterAsync(SkipDelayDuration, token, () =>
            {
                _isOpenDelayed = true;
                return Task.CompletedTask;
            });
        }

        if (!IsControlled)
        {
            _uncontrolledValue = value;
        }

        await ValueChanged.InvokeAsync(value);
        Notify();
    }

    /// <summary>Radix <c>onTriggerEnter</c>: starts the open delay, or opens at once inside the skip-delay window.</summary>
    internal async Task TriggerEnterAsync(TItem? value)
    {
        if (ActivationMode != NavigationMenuActivationMode.Automatic)
        {
            return;
        }

        Cancel(ref _openCts);
        if (ValuesEqual(CurrentValue, value))
        {
            // Moving back from the content to the already open trigger only has to keep it open.
            Cancel(ref _closeCts);
            return;
        }

        if (_isOpenDelayed && DelayDuration > 0)
        {
            _openCts = NewTimer();
            var token = _openCts.Token;
            _ = RunAfterAsync(DelayDuration, token, async () =>
            {
                Cancel(ref _closeCts);
                await SetValueAsync(value);
            });
            return;
        }

        await SetValueAsync(value);
    }

    /// <summary>Radix <c>onTriggerLeave</c>: closes after the 150 ms close delay.</summary>
    internal void TriggerLeave()
    {
        if (ActivationMode != NavigationMenuActivationMode.Automatic)
        {
            return;
        }

        Cancel(ref _openCts);
        StartCloseTimer();
    }

    /// <summary>Radix <c>onContentEnter</c>: the pointer is over the content, keep the item open.</summary>
    internal void ContentEnter()
    {
        if (ActivationMode != NavigationMenuActivationMode.Automatic)
        {
            return;
        }

        Cancel(ref _closeCts);
    }

    /// <summary>Radix <c>onContentLeave</c>: closes after the 150 ms close delay.</summary>
    internal void ContentLeave()
    {
        if (ActivationMode != NavigationMenuActivationMode.Automatic)
        {
            return;
        }

        StartCloseTimer();
    }

    /// <summary>Radix <c>onItemSelect</c>: a click toggles the item.</summary>
    internal Task ItemSelectAsync(TItem? value) =>
        SetValueAsync(ValuesEqual(CurrentValue, value) ? default : value);

    /// <summary>Closes the menu and returns focus to the trigger it was opened from (Escape).</summary>
    internal async Task CloseForEscapeAsync()
    {
        var item = ActiveItem;
        if (item is not null)
        {
            // Focusing the trigger must not immediately re-open it (Radix's `wasEscapeCloseRef`).
            item.SkipNextFocusOpen = true;
        }

        await SetValueAsync(default);
        if (item is not null)
        {
            await item.FocusTriggerAsync();
        }
    }

    /// <summary>Radix <c>onItemDismiss</c>.</summary>
    internal Task DismissAsync() => SetValueAsync(default);

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Escape" && IsOpen)
        {
            await CloseForEscapeAsync();
        }
    }

    // Focus can open an item (`activationMode=automatic`); leaving the nav must cancel that pending
    // open, otherwise it would fire after the user tabbed away.
    private void HandleFocusOut(FocusEventArgs args) => Cancel(ref _openCts);

    private void StartCloseTimer()
    {
        Cancel(ref _closeCts);
        _closeCts = NewTimer();
        var token = _closeCts.Token;
        _ = RunAfterAsync(CloseDelayMilliseconds, token, () => SetValueAsync(default));
    }

    /// <summary>
    /// Keeps the outgoing content mounted for the exit animation (Radix's <c>Presence</c>): the value
    /// is already closed, so the element renders <c>data-state="closed"</c> until this timer clears
    /// <see cref="PreviousValue"/>.
    /// </summary>
    private void ScheduleExit()
    {
        Cancel(ref _exitCts);
        if (!_exiting)
        {
            return;
        }

        _exitCts = NewTimer();
        var token = _exitCts.Token;
        _ = ClearExitAsync(token);
    }

    private async Task ClearExitAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(ExitAnimationMilliseconds, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || _disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(() =>
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                _exiting = false;
                // The previous value is deliberately kept: Radix's `previousValue` survives the exit
                // animation, so the entering content keeps its `data-motion="from-*"` attribute
                // instead of losing the animation class halfway through. The next change replaces it.
                _viewportClosing = false;
                Notify();
            });
        }
        catch (ObjectDisposedException)
        {
            // The owner was disposed between the delay and the dispatcher hop.
        }
    }

    private async Task RunAfterAsync(int milliseconds, CancellationToken token, Func<Task> action)
    {
        try
        {
            await Task.Delay(Math.Max(0, milliseconds), token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || _disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                if (token.IsCancellationRequested || _disposed)
                {
                    return;
                }

                await action();
            });
        }
        catch (ObjectDisposedException)
        {
            // The owner was disposed between the delay and the dispatcher hop.
        }
    }

    private void Notify()
    {
        StateChanged?.Invoke();
        StateHasChanged();
    }

    private static CancellationTokenSource NewTimer() => new();

    private static void Cancel(ref CancellationTokenSource? source)
    {
        source?.Cancel();
        source?.Dispose();
        source = null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Cancel(ref _openCts);
        Cancel(ref _closeCts);
        Cancel(ref _skipCts);
        Cancel(ref _exitCts);
        StateChanged = null;
        GC.SuppressFinalize(this);
    }

    private string? Classes =>
        MergeClass("cn-navigation-menu group/navigation-menu relative flex max-w-max flex-1 items-center justify-center");

    private static TItem? ToItem(object? value) => value is TItem item ? item : default;

    event Action? INavigationMenuContext.StateChanged
    {
        add => StateChanged += value;
        remove => StateChanged -= value;
    }

    bool INavigationMenuContext.IsOpen => IsOpen;

    bool INavigationMenuContext.ViewportMounted => ViewportMounted;

    bool INavigationMenuContext.IsRtl => IsRtl;

    string INavigationMenuContext.OrientationValue => OrientationValue;

    IReadOnlyList<INavigationMenuItemContext> INavigationMenuContext.Items => _itemContexts;

    INavigationMenuItemContext? INavigationMenuContext.ActiveItem => ActiveItem;

    INavigationMenuItemContext? INavigationMenuContext.ExitingItem => ExitingItem;

    object? INavigationMenuContext.CurrentValue => CurrentValue;

    object? INavigationMenuContext.PreviousValue => PreviousValue;

    bool INavigationMenuContext.IsActive(object? value) => IsActive(ToItem(value));

    bool INavigationMenuContext.IsContentMounted(object? value) => IsContentMounted(ToItem(value));

    bool INavigationMenuContext.ValuesEqual(object? left, object? right) => ValuesEqual(ToItem(left), ToItem(right));

    bool INavigationMenuContext.HasValue(object? value) => HasValue(ToItem(value));

    Task INavigationMenuContext.SetValueAsync(object? value) => SetValueAsync(ToItem(value));

    Task INavigationMenuContext.TriggerEnterAsync(object? value) => TriggerEnterAsync(ToItem(value));

    void INavigationMenuContext.TriggerLeave() => TriggerLeave();

    void INavigationMenuContext.ContentEnter() => ContentEnter();

    void INavigationMenuContext.ContentLeave() => ContentLeave();

    Task INavigationMenuContext.ItemSelectAsync(object? value) => ItemSelectAsync(ToItem(value));

    Task INavigationMenuContext.CloseForEscapeAsync() => CloseForEscapeAsync();

    Task INavigationMenuContext.DismissAsync() => DismissAsync();

    void INavigationMenuContext.RefreshWhenRendered() => RefreshWhenRendered();
}
