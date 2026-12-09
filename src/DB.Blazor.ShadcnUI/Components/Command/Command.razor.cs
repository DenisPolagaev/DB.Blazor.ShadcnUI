using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Command : ShadcnComponent
{
    private ElementReference _root;
    private IJSObjectReference? _module;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>The accessible name of the listbox.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>Filters the items by the input value (cmdk's <c>shouldFilter</c>, on by default).</summary>
    [Parameter] public bool ShouldFilter { get; set; } = true;

    /// <summary>Wraps the selection at the ends (cmdk's <c>loop</c>).</summary>
    [Parameter] public bool Loop { get; set; }

    /// <summary>The input, list, groups and items.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The id of the list, used by the input's <c>aria-controls</c>.</summary>
    public string ListId => $"{ElementId}-list";

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            await ShadcnJs.InvokeVoidAsync(_module, "bindCommand", _root);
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

    private string? Classes => MergeClass("cn-command flex size-full flex-col overflow-hidden");
}
