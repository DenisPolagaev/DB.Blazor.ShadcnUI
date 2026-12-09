using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>ActionBar</c> (DiceUI): a floating toolbar that acts on a text selection, or on an
/// explicit selection supplied by the consumer (rows in a table, checked cards, …).
/// </summary>
/// <remarks>
/// <para>
/// <c>dp-text-selection.js</c> owns the browser plumbing: it listens to <c>selectionchange</c>,
/// <c>mouseup</c> and <c>keyup</c>, measures the selection with a single
/// <c>Range.getBoundingClientRect()</c>, reports the text and rectangle through
/// <c>DotNet.invokeMethodAsync("OnSelectionChanged", …)</c> and writes the fixed viewport
/// coordinates onto the root element. The coordinates never travel per <c>mousemove</c>; .NET only
/// re-renders when the selection itself changes.
/// </para>
/// <para>
/// The bar stays out of the DOM until <see cref="Open"/> (or an observed selection) opens it.
/// <see cref="Modal"/> pins an observed selection: clearing the selection or scrolling no longer
/// dismisses the bar, and the consumer closes it explicitly. Explicit mode sets
/// <see cref="ObserveTextSelection"/> to <c>false</c> and drives <see cref="Open"/> and
/// <see cref="SelectionCount"/> itself.
/// </para>
/// </remarks>
public partial class ActionBar : ShadcnComponent, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the selection module; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-text-selection.js";

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<ActionBar>? _self;
    private ActionBarSelection? _selection;
    private string? _boundSignature;
    private bool _open;
    private bool _bound;
    private bool _pendingPosition;
    private bool _disposed;
    private bool _lastOpenParameter;

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>
    /// Whether the toolbar is visible. Pair it with <see cref="OpenChanged"/> to control it, or set
    /// it from an explicit-selection expression such as <c>Selected.Count &gt; 0</c>.
    /// </summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the bar opens on a selection, or closes on Escape/dismissal (<c>@bind-Open</c>).</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Which side of the selection the bar floats on; <c>top</c> by default.</summary>
    [Parameter]
    public ActionBarPosition Position { get; set; } = ActionBarPosition.Top;

    /// <summary>
    /// Observes the document (or <see cref="ContainerSelector"/>) for text selection; set to
    /// <c>false</c> for the explicit selection mode.
    /// </summary>
    [Parameter]
    public bool ObserveTextSelection { get; set; } = true;

    /// <summary>Restricts the observed selection to this CSS selector, e.g. a prose container.</summary>
    [Parameter]
    public string? ContainerSelector { get; set; }

    /// <summary>The distance in pixels between the selection (or viewport edge) and the bar.</summary>
    [Parameter]
    public int Offset { get; set; } = 8;

    /// <summary>Hides the bar, stops observing and renders nothing.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Pins an observed selection: clearing it or scrolling no longer dismisses the bar.</summary>
    [Parameter]
    public bool Modal { get; set; }

    /// <summary>The toolbar content, typically <see cref="Button"/>s and separators.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// The selection-aware part of the toolbar (a summary, a count, a close button). Receives the
    /// current <see cref="ActionBarSelection"/>; rendered before <see cref="ChildContent"/>.
    /// </summary>
    [Parameter]
    public RenderFragment<ActionBarSelection>? ContentTemplate { get; set; }

    /// <summary>The toolbar's accessible name; localized "Actions" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Dismisses an observed selection when the page scrolls (ignored in <see cref="Modal"/> mode).</summary>
    [Parameter]
    public bool HideOnScroll { get; set; } = true;

    /// <summary>
    /// Explicit-mode selection size: <c>&gt; 0</c> renders the localized "N selected" summary when
    /// <see cref="ContentTemplate"/> is not set.
    /// </summary>
    [Parameter]
    public int SelectionCount { get; set; }

    /// <summary>True when the toolbar is rendered: open, enabled and not disabled.</summary>
    public bool IsOpen => !Disabled && (Open || _open);

    /// <summary>The current selection: the observed text selection, or the explicit-mode summary.</summary>
    public ActionBarSelection Selection =>
        _selection ?? (SelectionCount > 0
            ? new ActionBarSelection(ShadcnLocalizer.Format("{0} selected", SelectionCount))
            : new ActionBarSelection(string.Empty));

    /// <summary>The visible selection text; <c>null</c> when there is nothing to show.</summary>
    internal string? SelectionText =>
        string.IsNullOrWhiteSpace(Selection.Text) ? null : Selection.Text;

    /// <summary>The resolved accessible name.</summary>
    internal string ResolvedAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Actions");

    /// <summary>The selection rect as <c>x,y,width,height</c>, or <c>null</c> in explicit mode.</summary>
    internal string? RectValue => _selection is { Rect.Width: > 0, Rect.Height: > 0 } selection
        ? string.Join(
            ',',
            selection.Rect.X.ToString("0.##", CultureInfo.InvariantCulture),
            selection.Rect.Y.ToString("0.##", CultureInfo.InvariantCulture),
            selection.Rect.Width.ToString("0.##", CultureInfo.InvariantCulture),
            selection.Rect.Height.ToString("0.##", CultureInfo.InvariantCulture))
        : null;

    /// <summary>
    /// Called by <c>dp-text-selection.js</c> when the selection changed. Opens the bar, keeps the
    /// selection for <see cref="ContentTemplate"/> and queues the JS-side positioning.
    /// </summary>
    /// <param name="text">The selected text; empty clears the bar.</param>
    /// <param name="start">The selection start offset inside its text node.</param>
    /// <param name="end">The selection end offset inside its text node.</param>
    /// <param name="x">The selection rectangle's left edge, in CSS pixels.</param>
    /// <param name="y">The selection rectangle's top edge, in CSS pixels.</param>
    /// <param name="width">The selection rectangle's width, in CSS pixels.</param>
    /// <param name="height">The selection rectangle's height, in CSS pixels.</param>
    [JSInvokable]
    public async Task OnSelectionChanged(
        string? text,
        int start,
        int end,
        double x,
        double y,
        double width,
        double height)
    {
        if (_disposed || Disabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            await ClearSelectionAsync();
            return;
        }

        _selection = new ActionBarSelection(text, start, end, new ActionBarRect(x, y, width, height));
        _pendingPosition = true;

        var wasOpen = IsOpen;
        SetOpenState(true);
        if (!wasOpen)
        {
            await OpenChanged.InvokeAsync(true);
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Called by <c>dp-text-selection.js</c> when the selection became empty.</summary>
    [JSInvokable]
    public Task OnSelectionCleared()
    {
        if (_disposed || Disabled || Modal)
        {
            return Task.CompletedTask;
        }

        return ClearSelectionAsync();
    }

    /// <summary>Called by <c>dp-text-selection.js</c> when Escape was pressed while a selection was shown.</summary>
    [JSInvokable]
    public Task OnEscape() => CloseAsync();

    /// <summary>Closes the toolbar and notifies <see cref="OpenChanged"/>.</summary>
    public async Task CloseAsync()
    {
        if (_disposed || !IsOpen)
        {
            return;
        }

        SetOpenState(false);
        _selection = null;
        _pendingPosition = false;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "hideActionBar", _root, true);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
        await OpenChanged.InvokeAsync(false);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // A controlled parent may pass Open=false after a JS-driven open; honour a changed value on
        // the next parameter pass. An unchanged false keeps an uncontrolled bar (OpenChanged only)
        // alive between ordinary parent renders.
        if (Open != _lastOpenParameter)
        {
            _lastOpenParameter = Open;
            _open = Open;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (Disabled || !ObserveTextSelection)
        {
            await UnbindAsync();
            return;
        }

        var signature = BuildSignature();
        if (!_bound || !string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            await BindAsync(signature);
        }

        await PositionAsync();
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

    private async Task ClearSelectionAsync()
    {
        if (_selection is null && !IsOpen)
        {
            return;
        }

        _selection = null;
        _pendingPosition = false;
        await CloseAsync();
    }

    private async Task BindAsync(string signature)
    {
        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // bUnit loose mode without a module setup: the markup is still correct.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(
                _module,
                "bindActionBar",
                _root,
                _self,
                CreateOptions());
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
            await ShadcnJs.InvokeVoidAsync(_module, "unbindActionBar", _root);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private async Task PositionAsync()
    {
        if (!_pendingPosition || !IsOpen || _selection is not { } selection || _module is null)
        {
            return;
        }

        _pendingPosition = false;
        try
        {
            await ShadcnJs.InvokeVoidAsync(
                _module,
                "positionActionBar",
                _root,
                new
                {
                    x = selection.Rect.X,
                    y = selection.Rect.Y,
                    width = selection.Rect.Width,
                    height = selection.Rect.Height,
                },
                CreateOptions());
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private object CreateOptions() => new
    {
        containerSelector = ContainerSelector,
        offset = Offset,
        hideOnScroll = HideOnScroll,
        modal = Modal,
        position = Position.ToDataValue(),
        observeTextSelection = ObserveTextSelection,
    };

    private void SetOpenState(bool value)
    {
        _open = value;
        Open = value;
        _lastOpenParameter = value;
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
        {
            await CloseAsync();
        }
    }

    private string BuildSignature()
    {
        return string.Join(
            '|',
            Position.ToDataValue(),
            ContainerSelector ?? string.Empty,
            Offset.ToString(CultureInfo.InvariantCulture),
            HideOnScroll ? '1' : '0',
            Modal ? '1' : '0',
            ObserveTextSelection ? '1' : '0',
            Disabled ? '1' : '0');
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;


    private string? Classes => MergeClass(
        Cn.Join(
            "cn-action-bar fixed z-50 max-w-[calc(100vw-2rem)] items-center gap-1 rounded-lg border bg-background p-1 shadow-lg",
            // `hidden`/`flex` are exclusive: putting `flex` in the base list would override the
            // user-agent `[hidden] { display: none }` and leave the closed bar visible.
            IsOpen ? "flex" : "hidden"));

    private string SelectionClasses =>
        "cn-action-bar-selection flex items-center gap-2 px-2 text-sm font-medium";

    private string PositionStyle => Position == ActionBarPosition.Bottom
        ? $"bottom: {Offset}px; left: 50%; transform: translateX(-50%)"
        : $"top: {Offset}px; left: 50%; transform: translateX(-50%)";

}
