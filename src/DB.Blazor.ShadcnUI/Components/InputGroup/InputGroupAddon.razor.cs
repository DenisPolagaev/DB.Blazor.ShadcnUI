using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class InputGroupAddon : ShadcnComponent
{
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private ElementReference _addon;
    private IJSObjectReference? _module;

    /// <summary>Where the addon sits inside the group (Radix <c>align</c>).</summary>
    [Parameter] public InputGroupAlign Align { get; set; } = InputGroupAlign.InlineStart;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(Cx(InputGroupVariants.AddonBase, InputGroupVariants.AddonAlign(Align)));

    /// <summary>
    /// Clicking the addon's padding, icon or text focuses the group's input/textarea, exactly like
    /// the React original; clicks on a nested button are left to the button.
    /// </summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            await ShadcnJs.InvokeVoidAsync(_module, "bindInputGroupAddon", _addon);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {

        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
