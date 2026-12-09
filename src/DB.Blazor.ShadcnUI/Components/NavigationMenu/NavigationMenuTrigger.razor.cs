using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuTrigger : ShadcnComponent
{
    private ElementReference _element;
    private IJSObjectReference? _module;
    private bool _hasPointerMoveOpened;
    private bool _wasClickClose;
    private object? _openItemAtGestureStart;
    private bool _hasGestureStart;

    [CascadingParameter] private INavigationMenuItemContext? Item { get; set; }

    [CascadingParameter] private INavigationMenuContext? Root { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>Disables the trigger (Radix's <c>disabled</c>).</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The trigger label. The chevron is appended after it, like the tsx.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The button element, used to position the indicator.</summary>
    internal ElementReference? Element => _element.Id is null ? null : _element;

    private bool Open => Item?.IsActive == true;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Root is not null)
        {
            Root.StateChanged += HandleRootStateChanged;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || Element is not { } element)
        {
            return;
        }

        Item?.SetTriggerElement(element);

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            // Binds the nav-wide keyboard and dismissal listeners (Enter/Space click suppression,
            // arrow-key focus movement, outside pointer/focus dismissal). The indicator and content
            // arguments are omitted: this call only installs the listeners.
            await ShadcnJs.InvokeVoidAsync(_module, "syncNavigationMenu", null, null, null, element);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private void HandleRootStateChanged() => _ = InvokeAsync(StateHasChanged);

    private void HandlePointerEnter(PointerEventArgs args)
    {
        _hasPointerMoveOpened = false;
        _wasClickClose = false;
        // Remember what was open before this gesture: focus/pointer-move may open this item before
        // the click arrives, and the click must still toggle the state the gesture started from.
        _openItemAtGestureStart = Root is null ? default : Root.CurrentValue;
        _hasGestureStart = true;
        if (Item is not null)
        {
            Item.SkipNextFocusOpen = false;
        }
    }

    private async Task HandlePointerMoveAsync(PointerEventArgs args)
    {
        // Radix opens on the first mouse move after entering (`onPointerMove` + `whenMouse`), and
        // stops reopening after a click closed the item (`wasClickCloseRef`).
        if (Disabled || args.PointerType != "mouse" || _hasPointerMoveOpened || _wasClickClose)
        {
            return;
        }

        _hasPointerMoveOpened = true;
        if (Root is not null && Item is not null)
        {
            await Root.TriggerEnterAsync(Item.ItemValue);
        }
    }

    private void HandlePointerLeave(PointerEventArgs args)
    {
        _hasPointerMoveOpened = false;
        if (Disabled || args.PointerType != "mouse")
        {
            return;
        }

        Root?.TriggerLeave();
    }

    private async Task HandleFocusAsync(FocusEventArgs args)
    {
        if (Disabled || Item is null || Root is null)
        {
            return;
        }

        if (Item.SkipNextFocusOpen)
        {
            Item.SkipNextFocusOpen = false;
            return;
        }

        if (!_hasGestureStart)
        {
            _openItemAtGestureStart = Root.CurrentValue;
            _hasGestureStart = true;
        }

        await Root.TriggerEnterAsync(Item.ItemValue);
    }

    private async Task HandleClickAsync()
    {
        if (Disabled || Item is null || Root is null)
        {
            return;
        }

        // Focus/pointer-move can open this item before the click handler runs. Toggle relative to
        // the value the gesture started with, not to the state the gesture just produced.
        var wasOpen = _hasGestureStart
            ? Root.HasValue(_openItemAtGestureStart)
              && Root.ValuesEqual(_openItemAtGestureStart, Item.ItemValue)
            : Open;
        _openItemAtGestureStart = null;
        _hasGestureStart = false;
        Item.SkipNextFocusOpen = false;
        await Root.SetValueAsync(wasOpen ? null : Item.ItemValue);
        _wasClickClose = wasOpen;
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled || Item is null || Root is null)
        {
            return;
        }

        switch (args.Key)
        {
            case "Enter":
            case " ":
                // The module prevents the native button click for these keys, so this is the only
                // toggle that runs (in bUnit there is no browser click at all).
                await Root.ItemSelectAsync(Item.ItemValue);
                break;
            case "ArrowDown" when !Open:
                // ArrowDown enters the content of an open item (handled by the module); on a closed
                // trigger it opens it.
                await Root.ItemSelectAsync(Item.ItemValue);
                break;
            case "Escape" when Open:
                // Also handled at the nav root (the browser event bubbles); repeating it here keeps
                // Escape working when the key event is delivered straight to the trigger.
                await Root.CloseForEscapeAsync();
                break;
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (Root is not null)
        {
            Root.StateChanged -= HandleRootStateChanged;
        }

        Item?.SetTriggerElement(null);

        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    private string? Classes => MergeClass(Cn.Join(NavigationMenuVariants.TriggerStyle(), "group"));
}
