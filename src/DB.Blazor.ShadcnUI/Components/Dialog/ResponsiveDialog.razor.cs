using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>ResponsiveDialog</c>: the desktop <see cref="Dialog"/> and the mobile
/// <see cref="Drawer"/> behind one open state and one body.
/// </summary>
/// <remarks>
/// <para>
/// A Blazor render cannot read a media query (and the prerender has no window), so the component
/// renders the desktop tree with its default state and imports <c>dp-responsive-dialog.js</c> after
/// the first render. The module watches <c>matchMedia("(max-width: {Breakpoint - 1}px)")</c> and
/// calls <see cref="OnBreakpointChanged"/> only when the viewport crosses the breakpoint; the
/// component then replaces the whole subtree, which is why the open state is owned here instead of
/// by the inner root (a new root would otherwise start from <see cref="DefaultOpen"/> again).
/// </para>
/// <para>
/// The panel is the existing <see cref="DialogContent"/> or <see cref="DrawerContent"/>, so the
/// focus trap, Escape and scroll lock are not duplicated. <see cref="Title"/> and
/// <see cref="Description"/> render the matching header of the active tree; <see cref="ChildContent"/>
/// is the shared body.
/// </para>
/// </remarks>
public partial class ResponsiveDialog : ShadcnComponent, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the breakpoint bridge; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-responsive-dialog.js";

    /// <summary>Upstream's default breakpoint: below 768 px the drawer replaces the dialog.</summary>
    private const int DefaultBreakpoint = 768;

    private ElementReference _host;
    private IJSObjectReference? _module;
    private DotNetObjectReference<ResponsiveDialog>? _self;
    private bool _internalOpen;
    private bool _isDesktop = true;
    private bool _bound;
    private bool _binding;
    private bool _needsBind = true;
    private int _boundBreakpoint;
    private bool _disposed;

    /// <summary>Injected JS runtime; the module is imported on the first render.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Controlled open state (<c>@bind-Open</c>).</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open change callback; when absent the component is uncontrolled.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Initial state of an uncontrolled component.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; }

    /// <summary>
    /// Width in pixels below which the drawer is rendered; 768 by default. Values below 1 fall back
    /// to the default.
    /// </summary>
    [Parameter]
    public int Breakpoint { get; set; } = DefaultBreakpoint;

    /// <summary>Optional heading rendered as the active tree's title.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Optional supporting text rendered as the active tree's description.</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>Optional class list applied to the overlay/host wrapper instead of the panel.</summary>
    [Parameter]
    public string? WrapperClass { get; set; }

    /// <summary>Panel width as a CSS length; below the breakpoint the drawer keeps its preset width.</summary>
    [Parameter]
    public string? Width { get; set; }

    /// <summary>Panel height as a CSS length; below the breakpoint the drawer keeps its preset height.</summary>
    [Parameter]
    public string? Height { get; set; }

    /// <summary>Minimum panel width as a CSS length.</summary>
    [Parameter]
    public string? MinWidth { get; set; }

    /// <summary>Minimum panel height as a CSS length.</summary>
    [Parameter]
    public string? MinHeight { get; set; }

    /// <summary>
    /// Edge the desktop panel is docked to; <see cref="DialogSide.Center"/> by default. Below the
    /// breakpoint the drawer slides from the matching edge.
    /// </summary>
    [Parameter]
    public DialogSide Side { get; set; }

    /// <summary>Enables pointer dragging of the desktop panel's header strip.</summary>
    [Parameter]
    public bool Draggable { get; set; }

    /// <summary>Enables pointer resizing of the desktop panel.</summary>
    [Parameter]
    public bool Resizable { get; set; }

    /// <summary>Focuses the first focusable element of the panel after it opens.</summary>
    [Parameter]
    public bool AutoFocusFirstElement { get; set; }

    /// <summary>Closes the panel when the overlay is clicked; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool CloseOnOverlayClick { get; set; } = true;

    /// <summary>Closes the panel on Escape; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool CloseOnEscape { get; set; } = true;

    /// <summary>Renders the built-in close button of the desktop panel; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowCloseButton { get; set; } = true;

    /// <summary>Applies the modal focus trap, scroll lock and Escape handling; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool Modal { get; set; } = true;

    /// <summary>Returns focus to the opener on close; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool RestoreFocus { get; set; } = true;

    /// <summary>Keeps Tab inside the panel while it is open; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool TrapFocus { get; set; } = true;

    /// <summary>Accessible name of the panel, rendered as <c>aria-label</c> instead of a generated title reference.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Text direction of the panel: <c>ltr</c>, <c>rtl</c> or <see langword="null"/>.</summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <summary>Inline <c>z-index</c> of the desktop overlay and panel; 50 by default.</summary>
    [Parameter]
    public int ZIndex { get; set; } = 50;

    /// <summary>
    /// Moves the desktop panel into <see cref="Container"/> (or <c>document.body</c>) after render;
    /// <see langword="false"/> by default, keeping the in-place markup. The mobile drawer is not
    /// portalled by this flag.
    /// </summary>
    [Parameter]
    public bool Portal { get; set; }

    /// <summary>
    /// CSS selector of the portal target; <see langword="null"/> uses <c>document.body</c>. Ignored
    /// unless <see cref="Portal"/> is <see langword="true"/>.
    /// </summary>
    [Parameter]
    public string? Container { get; set; }

    /// <summary>The dialog/drawer body, shared by both trees.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>True when the panel is open.</summary>
    public bool IsOpen => OpenChanged.HasDelegate ? Open : _internalOpen;

    /// <summary>True while the desktop dialog is rendered (also the prerender/default state).</summary>
    public bool IsDesktop => _isDesktop;

    /// <summary>True while the mobile drawer is rendered.</summary>
    public bool IsMobile => !_isDesktop;

    /// <summary>The breakpoint the module should watch; non-positive values fall back to 768.</summary>
    private int EffectiveBreakpoint => Breakpoint > 0 ? Breakpoint : DefaultBreakpoint;

    /// <summary>True when there is a title or a description to render above the body.</summary>
    private bool HasHeader => !string.IsNullOrEmpty(Title) || !string.IsNullOrEmpty(Description);

    /// <summary>The rendered <c>data-side</c> value of the host.</summary>
    private string SideValue => Side switch
    {
        DialogSide.Start => "start",
        DialogSide.End => "end",
        DialogSide.Top => "top",
        DialogSide.Bottom => "bottom",
        _ => "center",
    };

    /// <summary>The drawer edge that matches the desktop side; centered dialogs use the bottom drawer.</summary>
    private DrawerDirection DrawerDirection => Side switch
    {
        DialogSide.Start => DrawerDirection.Left,
        DialogSide.End => DrawerDirection.Right,
        DialogSide.Top => DrawerDirection.Top,
        _ => DrawerDirection.Bottom,
    };

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _internalOpen = DefaultOpen;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // A new breakpoint means a new media query: rebind after the next render.
        if (_bound && EffectiveBreakpoint != _boundBreakpoint)
        {
            _needsBind = true;
        }
    }

    /// <summary>Opens the panel.</summary>
    public Task ShowAsync() => SetOpenAsync(true);

    /// <summary>Closes the panel.</summary>
    public Task CloseAsync() => SetOpenAsync(false);

    /// <summary>Flips the panel.</summary>
    public Task ToggleAsync() => SetOpenAsync(!IsOpen);

    /// <summary>Sets the open state and notifies the consumer.</summary>
    public async Task SetOpenAsync(bool value)
    {
        if (_disposed || value == IsOpen)
        {
            return;
        }

        _internalOpen = value;
        if (OpenChanged.HasDelegate)
        {
            Open = value;
        }

        await OpenChanged.InvokeAsync(value);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Called by the module when the viewport crosses the breakpoint. The last value is the rendered
    /// tree, so a repeated report is not a state change.
    /// </summary>
    /// <param name="isDesktop">True above the breakpoint, false below it.</param>
    [JSInvokable]
    public async Task OnBreakpointChanged(bool isDesktop)
    {
        if (_disposed || isDesktop == _isDesktop)
        {
            return;
        }

        _isDesktop = isDesktop;
        await InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed || (_bound && !_needsBind) || _binding)
        {
            return;
        }

        _binding = true;
        try
        {
            await BindAsync();
        }
        finally
        {
            _binding = false;
        }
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

    private async Task BindAsync()
    {
        if (_bound)
        {
            await UnbindAsync();
        }

        try
        {
            // The shared per-runtime module cache (ShadcnJs): importing per component instance is a
            // separate interop round trip on Blazor Server, exactly like the overlays.
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // A hand-written JS runtime mock can answer the import with null: the markup is
                // still correct, only the drawer switch is missing.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindResponsiveDialog", _host, _self, new
            {
                breakpoint = EffectiveBreakpoint,
            });
            _bound = true;
            _boundBreakpoint = EffectiveBreakpoint;
            _needsBind = false;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException or OperationCanceledException)
        {
            // Prerender or a disconnected circuit: keep the request so a later render can retry.
            _needsBind = true;
        }
    }

    private async Task UnbindAsync()
    {
        if (!_bound)
        {
            return;
        }

        _bound = false;
        _needsBind = false;

        if (_module is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindResponsiveDialog", _host);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException or OperationCanceledException)
        {
            // The host is gone (prerender teardown or a closed circuit): nothing to release.
        }
    }

    /// <summary>Bridges the inner root's close/open back to this component's state.</summary>
    private async Task OnInnerOpenChanged(bool value)
    {
        if (_disposed)
        {
            return;
        }

        _internalOpen = value;
        if (OpenChanged.HasDelegate)
        {
            Open = value;
        }

        await OpenChanged.InvokeAsync(value);
        await InvokeAsync(StateHasChanged);
    }
}
