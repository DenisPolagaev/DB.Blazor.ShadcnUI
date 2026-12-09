using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AccordionContent : ShadcnComponent
{
    [CascadingParameter] private IAccordionItemContext? Item { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private ElementReference _panel;
    private IJSObjectReference? _module;
    private bool _animate;
    private bool? _previousOpen;

    private string? Classes => MergeClass("cn-accordion-content-inner h-(--radix-accordion-content-height) [&_a]:underline [&_a]:underline-offset-3 [&_a]:hover:text-foreground [&_p:not(:last-child)]:mb-4");

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // A panel that is already open on its first render has no measured height yet. Its CSS
        // animation would resolve `--radix-accordion-content-height` to `auto` and jump to the
        // full height in one frame, then play again once `syncAccordion` has measured it. Hold the
        // animation back until the open state actually changes: the first toggle happens after
        // the measurement, so its height target is real.
        var open = Item?.Open == true;
        if (_previousOpen is { } previous && previous != open)
        {
            _animate = true;
        }

        _previousOpen = open;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            await ShadcnJs.InvokeVoidAsync(_module, "syncAccordion", _panel, Item?.Open == true);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender / disconnected circuit: the panel renders collapsed, no measurement.
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
