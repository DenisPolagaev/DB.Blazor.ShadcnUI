using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>SidebarProvider</c>: owns the desktop open state, the mobile sheet state, the
/// Ctrl/Cmd+B shortcut and the <c>sidebar_state</c> cookie.
/// </summary>
public partial class SidebarProvider : ShadcnPart, IAsyncDisposable
{
    private bool _open;
    private bool _openMobile;
    private bool _isMobile;
    private bool _attached;
    private bool _disposed;
    private IJSObjectReference? _module;
    private DotNetObjectReference<SidebarProvider>? _self;
    private SidebarContext? _context;

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Initial open state of an uncontrolled provider.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; } = true;

    /// <summary>Controlled open state.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open change callback; when absent the provider is uncontrolled.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Raised whenever the mobile sidebar sheet opens or closes.</summary>
    [Parameter]
    public EventCallback<bool> OpenMobileChanged { get; set; }

    /// <summary>The keyboard shortcut key (Ctrl/Cmd + key), <c>b</c> like shadcn.</summary>
    [Parameter]
    public string Shortcut { get; set; } = "b";

    /// <summary>The mobile breakpoint in CSS pixels, 768 by default.</summary>
    [Parameter]
    public int MobileBreakpoint { get; set; } = 768;

    /// <summary>True when the sidebar is expanded.</summary>
    public bool IsOpen => OpenChanged.HasDelegate ? Open : _open;

    /// <summary><c>expanded</c> or <c>collapsed</c>.</summary>
    public string State => IsOpen ? "expanded" : "collapsed";

    /// <summary>True below the mobile breakpoint.</summary>
    public bool IsMobile => _isMobile;

    /// <summary>True when the mobile sheet is open.</summary>
    public bool OpenMobile => _openMobile;

    /// <summary>The public context facade other controls can use to read or drive the sidebar.</summary>
    public SidebarContext Context => _context ??= new SidebarContext(this);

    /// <summary>Notifies the sidebar parts that the provider's state or viewport changed.</summary>
    internal event Action? StateChanged;

    /// <inheritdoc />
    protected override void OnInitialized() => _open = DefaultOpen;

    /// <summary>Sets the desktop open state.</summary>
    public async Task SetOpenAsync(bool value)
    {
        if (value == IsOpen)
        {
            return;
        }

        if (OpenChanged.HasDelegate)
        {
            Open = value;
        }
        else
        {
            _open = value;
        }

        await OpenChanged.InvokeAsync(value);
        await SetCookieAsync(value);
        StateChanged?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Sets the mobile sheet state.</summary>
    public async Task SetOpenMobileAsync(bool value)
    {
        if (value == _openMobile)
        {
            return;
        }

        _openMobile = value;
        StateChanged?.Invoke();
        await OpenMobileChanged.InvokeAsync(value);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Toggles the sidebar (mobile sheet on a small screen).</summary>
    public Task ToggleSidebarAsync() => IsMobile
        ? SetOpenMobileAsync(!_openMobile)
        : SetOpenAsync(!IsOpen);

    /// <summary>Called by the browser for the Ctrl/Cmd+B shortcut.</summary>
    [JSInvokable]
    public Task ToggleSidebarFromJs() => ToggleSidebarAsync();

    /// <summary>Called by the browser when the viewport crosses the mobile breakpoint.</summary>
    [JSInvokable]
    public async Task SetMobileFromJs(bool isMobile)
    {
        if (isMobile == _isMobile)
        {
            return;
        }

        _isMobile = isMobile;
        StateChanged?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || _disposed)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindSidebarProvider", ElementId, _self, new
            {
                shortcut = Shortcut,
                breakpoint = MobileBreakpoint,
            });
            // Only a completed bind may be unbound later; a failed interop must not look attached.
            _attached = true;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private async Task SetCookieAsync(bool value)
    {
        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            await ShadcnJs.InvokeVoidAsync(_module, "setSidebarCookie", value);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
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
        if (_attached)
        {
            try
            {
                if (_module is not null)
                {
                    await ShadcnJs.InvokeVoidAsync(_module, "unbindSidebarProvider", ElementId);
                }
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();

        GC.SuppressFinalize(this);
    }


    private string WrapperStyle =>
        string.IsNullOrWhiteSpace(Style)
            ? "--sidebar-width: 16rem; --sidebar-width-icon: 3rem"
            : $"--sidebar-width: 16rem; --sidebar-width-icon: 3rem; {Style}";

    private string? Classes => MergeClass("group/sidebar-wrapper flex min-h-svh w-full has-data-[variant=inset]:bg-sidebar");

}
