using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuViewport : ShadcnComponent
{
    private ElementReference _element;
    private IJSObjectReference? _module;
    private string? _lastSync;

    [CascadingParameter] private INavigationMenuContext? Root { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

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
        if (Root is null || _element.Id is null)
        {
            return;
        }

        // The helper resolves the active content, the indicator and the open trigger from the
        // viewport element itself, so it only has to run when the open item (and therefore the
        // active content) changed. A size change inside an unchanged content is followed by the
        // module's own ResizeObserver. The active index is used instead of the value's ToString(),
        // so an arbitrary TItem does not have to override it.
        var activeIndex = -1;
        for (var index = 0; index < Root.Items.Count; index++)
        {
            if (Root.Items[index].IsActive)
            {
                activeIndex = index;
                break;
            }
        }

        var sync = $"{activeIndex}|{Root.ViewportMounted}";
        if (!firstRender && string.Equals(sync, _lastSync, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            // The helper resolves the active content, the indicator and the open trigger from the
            // viewport element, so the viewport only has to hand over itself.
            await ShadcnJs.InvokeVoidAsync(_module, "syncNavigationMenu", _element, null, null, null);
            _lastSync = sync;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private void HandlePointerEnter(PointerEventArgs args) => Root?.ContentEnter();

    private void HandlePointerLeave(PointerEventArgs args) => Root?.ContentLeave();

    private void HandleRootStateChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (Root is not null)
        {
            Root.StateChanged -= HandleRootStateChanged;
        }


        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    private string? Classes =>
        MergeClass("cn-navigation-menu-viewport origin-top-center relative mt-1.5 h-(--radix-navigation-menu-viewport-height) w-full overflow-hidden md:w-(--radix-navigation-menu-viewport-width)");
}
