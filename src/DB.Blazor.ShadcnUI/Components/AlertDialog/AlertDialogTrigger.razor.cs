using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AlertDialogTrigger : ShadcnPart
{
    [CascadingParameter] private AlertDialog? Root { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

    private ElementReference _host;
    private bool _adopted;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_adopted)
        {
            return;
        }

        // The wrapper is renderless: the ARIA state belongs on the control the consumer passed.
        _adopted = await TriggerA11y.AdoptAsync(Js, _host);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await TriggerA11y.ReleaseAsync(Js, _host);

    private Task OpenAsync() => Root?.ShowAsync() ?? Task.CompletedTask;
}
