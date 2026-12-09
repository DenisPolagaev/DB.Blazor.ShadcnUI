using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuItem<TItem> : ShadcnComponent
{
    private string? _generatedValue;

    [CascadingParameter] private NavigationMenu<TItem>? Root { get; set; }

    /// <summary>
    /// The value this item is identified by. When omitted, a generated value is used for a
    /// <c>string</c> item type (like Radix's <c>useId()</c> fallback); for any other <typeparamref
    /// name="TItem"/> the value is required.
    /// </summary>
    [Parameter]
    public TItem? Value { get; set; }

    /// <summary>The trigger and content of this item.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The value used for the open state, the ARIA ids and the motion computation.</summary>
    internal TItem? ItemValue => Value is not null ? Value : GeneratedValue();

    /// <summary>DOM id of the trigger, referenced by the content's <c>aria-labelledby</c>.</summary>
    public string TriggerId => $"{ElementId}-trigger";

    /// <summary>DOM id of the content, referenced by the trigger's <c>aria-controls</c>.</summary>
    public string ContentId => $"{ElementId}-content";

    /// <summary>The trigger's element, used by the viewport to position the indicator.</summary>
    internal ElementReference? TriggerElement => _triggerElement;

    /// <summary>Skips the next focus-open (set when Escape restores focus to the trigger).</summary>
    internal bool SkipNextFocusOpen { get; set; }

    /// <summary>True when this item is the open one.</summary>
    internal bool IsActive => Root?.IsActive(ItemValue) == true;

    /// <inheritdoc />
    protected override void OnInitialized() => Root?.RegisterItem(this);

    /// <summary>Moves focus back to the trigger (Escape).</summary>
    internal async Task FocusTriggerAsync()
    {
        if (TriggerElement is { } element)
        {
            try
            {
                await element.FocusAsync();
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _triggerElement = null;
        _content = null;
        Root?.UnregisterItem(this);
        GC.SuppressFinalize(this);
    }

    private TItem? GeneratedValue()
    {
        if (typeof(TItem) == typeof(string))
        {
            _generatedValue ??= ShadcnId.New("navigation-menu-item");
            return (TItem)(object)_generatedValue;
        }

        throw new InvalidOperationException(
            $"NavigationMenuItem requires a Value when the owning NavigationMenu uses '{typeof(TItem).Name}'.");
    }

    private string? Classes => MergeClass("cn-navigation-menu-item relative");

    private ElementReference? _triggerElement;
    private INavigationMenuContentContext? _content;

    object? INavigationMenuItemContext.ItemValue => ItemValue;

    bool INavigationMenuItemContext.IsActive => IsActive;

    bool INavigationMenuItemContext.Open => IsActive;

    bool INavigationMenuItemContext.SkipNextFocusOpen
    {
        get => SkipNextFocusOpen;
        set => SkipNextFocusOpen = value;
    }

    INavigationMenuContentContext? INavigationMenuItemContext.Content
    {
        get => _content;
        set => _content = value;
    }

    void INavigationMenuItemContext.SetTriggerElement(ElementReference? element) => _triggerElement = element;

    ElementReference? INavigationMenuItemContext.TriggerElement => _triggerElement;
}
