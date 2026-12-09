using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuIndicator : ShadcnComponent
{
    private ElementReference _element;
    private IJSObjectReference? _module;

    [CascadingParameter] private INavigationMenuContext? Root { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>The element passed to the module for positioning.</summary>
    internal ElementReference? Element => _element.Id is null ? null : _element;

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
        // In viewport mode the viewport component runs the same sync (and also sizes the viewport);
        // without a viewport nothing else would position the indicator, so it syncs itself.
        if (Root is not { } root || root.Viewport)
        {
            return;
        }

        var trigger = (root.ActiveItem ?? root.ExitingItem)?.TriggerElement;
        if (Element is not { } indicator)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            if (trigger is { } triggerElement)
            {
                await ShadcnJs.InvokeVoidAsync(_module, "syncNavigationMenu", null, null, indicator, triggerElement);
            }
            else
            {
                // No open item: the module only keeps its listeners bound and leaves the last
                // indicator position (Radix keeps the previous trigger while the indicator fades).
                await ShadcnJs.InvokeVoidAsync(_module, "syncNavigationMenu", null, null, indicator, (object?)null);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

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
        MergeClass("cn-navigation-menu-indicator top-full z-1 flex h-1.5 items-end justify-center overflow-hidden");
}
