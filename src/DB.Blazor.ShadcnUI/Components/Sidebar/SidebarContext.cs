namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A public facade over <see cref="SidebarProvider"/> for controls outside the cascading tree
/// (a header button, a command palette, a route guard) that need to read or change the sidebar.
/// </summary>
public sealed class SidebarContext
{
    private readonly SidebarProvider _provider;

    internal SidebarContext(SidebarProvider provider) => _provider = provider;

    /// <summary>True when the desktop sidebar is expanded.</summary>
    public bool IsOpen => _provider.IsOpen;

    /// <summary>True below the provider's mobile breakpoint.</summary>
    public bool IsMobile => _provider.IsMobile;

    /// <summary>True when the mobile sidebar sheet is open.</summary>
    public bool OpenMobile => _provider.OpenMobile;

    /// <summary><c>expanded</c> or <c>collapsed</c>.</summary>
    public string State => _provider.State;

    /// <summary>Opens or closes the desktop sidebar.</summary>
    public Task SetOpenAsync(bool value) => _provider.SetOpenAsync(value);

    /// <summary>Opens or closes the mobile sidebar sheet.</summary>
    public Task SetOpenMobileAsync(bool value) => _provider.SetOpenMobileAsync(value);

    /// <summary>Toggles the sidebar (the mobile sheet on a small viewport).</summary>
    public Task ToggleAsync() => _provider.ToggleSidebarAsync();
}
