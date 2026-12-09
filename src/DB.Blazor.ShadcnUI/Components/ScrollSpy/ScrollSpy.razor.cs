using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>ScrollSpy</c> (DiceUI): a navigation list whose active item follows the section that
/// is currently at the reading line of the scroll container.
/// </summary>
/// <remarks>
/// <para>
/// The observer lives in <c>dp-scroll-spy.js</c>: one <c>IntersectionObserver</c> watches every
/// registered section, picks the topmost intersecting one (the section with the highest ratio when
/// several share the line) and reports the active value once, through
/// <c>DotNet.invokeMethodAsync("OnActiveIdChanged", value)</c>. A click is handled in .NET so the
/// consumer sees <see cref="ActiveIdChanged"/> even before the browser scrolls, then the module
/// performs the smooth scroll with <see cref="Offset"/> applied.
/// </para>
/// <para>
/// <see cref="ActiveId"/> is controlled when <see cref="ActiveIdChanged"/> has a delegate and
/// uncontrolled otherwise; the uncontrolled value starts from <see cref="ActiveId"/> and from
/// <see cref="ScrollSpyItem.Value"/> fallbacks.
/// </para>
/// </remarks>
public partial class ScrollSpy : ShadcnComponent, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the observer module; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-scroll-spy.js";

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<ScrollSpy>? _self;
    private string? _uncontrolledActiveId;
    private string? _boundSignature;
    private bool _bound;
    private bool _disposed;

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The section links, in display order.</summary>
    [Parameter]
    public IReadOnlyList<ScrollSpyItem>? Items { get; set; }

    /// <summary>The active link value; pair it with <see cref="ActiveIdChanged"/> to control the spy.</summary>
    [Parameter]
    public string? ActiveId { get; set; }

    /// <summary>Raised when the observer or a click selects a different link (<c>@bind-ActiveId</c>).</summary>
    [Parameter]
    public EventCallback<string?> ActiveIdChanged { get; set; }

    /// <summary>
    /// A CSS selector for the scroll container; <c>null</c> uses the viewport. When set, the module
    /// observes with that element as the <c>IntersectionObserver</c> root and scrolls it
    /// instead of the window.
    /// </summary>
    [Parameter]
    public string? ContainerSelector { get; set; }

    /// <summary>Pixels kept above the section when a link scrolls to it (the primitive's <c>offset</c>).</summary>
    [Parameter]
    public int Offset { get; set; }

    /// <summary>The <c>IntersectionObserver</c> root margin; the default reads the upper 40 % of the container.</summary>
    [Parameter]
    public string? RootMargin { get; set; } = "0px 0px -60% 0px";

    /// <summary>Smooth scrolling for link activation; reduced-motion users always get an instant jump.</summary>
    [Parameter]
    public bool SmoothScroll { get; set; } = true;

    /// <summary><c>vertical</c> (default) stacks the links; <c>horizontal</c> lays them in a row.</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Vertical;

    /// <summary>Disables every link and stops observing; the markup still renders.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The accessible name of the navigation landmark; localized "On this page" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Renders the active-item indicator line next to the label.</summary>
    [Parameter]
    public bool ShowIndicator { get; set; }

    /// <summary>The effective active value: the controlled <see cref="ActiveId"/> or the internal one.</summary>
    public string? CurrentActiveId =>
        ActiveIdChanged.HasDelegate && !string.IsNullOrEmpty(ActiveId)
            ? ActiveId
            : _uncontrolledActiveId ?? ActiveId;

    /// <summary>The resolved accessible name.</summary>
    internal string ResolvedAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("On this page");

    /// <summary>True when <paramref name="item"/> is the active link.</summary>
    internal bool IsActive(ScrollSpyItem item) =>
        !string.IsNullOrEmpty(CurrentActiveId)
        && string.Equals(CurrentActiveId, ItemValue(item), StringComparison.Ordinal);

    /// <summary>The value an item reports; <see cref="ScrollSpyItem.Id"/> when the item omits it.</summary>
    internal static string ItemValue(ScrollSpyItem item) =>
        string.IsNullOrEmpty(item.Value) ? item.Id : item.Value;

    /// <summary>
    /// Called by <c>dp-scroll-spy.js</c> when the observer moved the active section. The value is
    /// applied locally for an uncontrolled spy and always forwarded to the consumer.
    /// </summary>
    /// <param name="value">The new active value, or <c>null</c> when nothing intersects.</param>
    [JSInvokable]
    public async Task OnActiveIdChanged(string? value)
    {
        if (_disposed || Disabled || string.IsNullOrEmpty(value))
        {
            return;
        }

        if (string.Equals(CurrentActiveId, value, StringComparison.Ordinal))
        {
            return;
        }

        _uncontrolledActiveId = value;
        await InvokeAsync(StateHasChanged);
        await ActiveIdChanged.InvokeAsync(value);
    }

    /// <summary>
    /// Scrolls the container to the section with <paramref name="id"/> (the module applies
    /// <see cref="Offset"/> and <see cref="SmoothScroll"/>).
    /// </summary>
    /// <param name="id">The section element id.</param>
    public async Task ScrollToAsync(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);

        if (_disposed || Disabled || !_bound || _module is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "scrollTo", _root, id);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (Disabled || Items is not { Count: > 0 })
        {
            await UnbindAsync();
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        await BindAsync(signature);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await UnbindAsync();
        _self?.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task ActivateAsync(ScrollSpyItem item)
    {
        if (_disposed || Disabled || item.Disabled)
        {
            return;
        }

        var value = ItemValue(item);
        if (!string.Equals(CurrentActiveId, value, StringComparison.Ordinal))
        {
            _uncontrolledActiveId = value;
            await InvokeAsync(StateHasChanged);
            await ActiveIdChanged.InvokeAsync(value);
        }

        await ScrollToAsync(item.Id);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args, ScrollSpyItem item)
    {
        // Space is not synthesised by an anchor; Enter is (the browser turns it into a click), so
        // handling Enter here too would raise ActiveIdChanged and scroll twice.
        if (args.Key is " " or "Spacebar")
        {
            await ActivateAsync(item);
        }
    }

    private async Task BindAsync(string signature)
    {
        try
        {
            // The shared per-runtime module cache (ShadcnJs): importing per instance would be a
            // separate interop round trip on Blazor Server.
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // bUnit loose mode without a module setup: the markup is still correct.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindScrollSpy", _root, _self, new
            {
                ids = (Items ?? []).Select(item => item.Id).ToArray(),
                items = (Items ?? []).Select(item => new
                {
                    id = item.Id,
                    value = ItemValue(item),
                    disabled = item.Disabled,
                }).ToArray(),
                containerSelector = ContainerSelector,
                offset = Offset,
                rootMargin = string.IsNullOrWhiteSpace(RootMargin) ? "0px 0px -60% 0px" : RootMargin,
                smoothScroll = SmoothScroll,
            });

            _bound = true;
            _boundSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    private async Task UnbindAsync()
    {
        if (!_bound || _module is null)
        {
            _bound = false;
            _boundSignature = null;
            return;
        }

        _bound = false;
        _boundSignature = null;

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindScrollSpy", _root);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private string BuildSignature()
    {
        var builder = new StringBuilder();
        builder.Append(Offset)
            .Append('|').Append(RootMargin ?? string.Empty)
            .Append('|').Append(SmoothScroll ? '1' : '0')
            .Append('|').Append(ContainerSelector ?? string.Empty);

        foreach (var item in Items ?? [])
        {
            builder.Append('|').Append(item.Id)
                .Append(':').Append(ItemValue(item))
                .Append(':').Append(item.Disabled ? '1' : '0');
        }

        return builder.ToString();
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;


    private string? Classes => MergeClass(
        Orientation == ShadcnOrientation.Vertical
            ? "cn-scroll-spy flex flex-col gap-1"
            : "cn-scroll-spy flex flex-row items-center gap-1");

    private string? ItemClasses(bool isActive, bool isDisabled) => Cx(
        "cn-scroll-spy-item relative inline-flex items-center gap-2 rounded-md px-3 py-1.5 text-sm text-muted-foreground transition-colors",
        "hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
        isActive ? "bg-muted font-medium text-foreground" : null,
        isDisabled ? "pointer-events-none opacity-50" : null);

}
