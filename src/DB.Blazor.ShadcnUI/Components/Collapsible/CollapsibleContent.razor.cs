using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CollapsibleContent : ShadcnComponent
{
    [CascadingParameter] private Collapsible? Owner { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>The <c>data-slot</c> of the panel; <c>collapsible-content</c> unless a family renames it.</summary>
    [Parameter] public string? DataSlot { get; set; } = "collapsible-content";

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private ElementReference _panel;
    private IJSObjectReference? _module;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The panel exists only while the owner keeps it mounted: measuring a detached content
        // would either throw or write the height of the previous render.
        if (Owner?.IsVisible != true)
        {
            return;
        }

        // Only a panel whose class list animates the accordion height (Trace's
        // `data-open:animate-accordion-down`) needs the measurement. A plain collapsible keeps its
        // natural height, so a nested panel can still grow its parent after the outer one opened.
        if (Class?.Contains("animate-accordion-down", StringComparison.Ordinal) != true)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            await ShadcnJs.InvokeVoidAsync(_module, "syncAccordion", _panel, Owner?.IsOpen == true);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender / disconnected circuit: the panel renders collapsed, no measurement.
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
