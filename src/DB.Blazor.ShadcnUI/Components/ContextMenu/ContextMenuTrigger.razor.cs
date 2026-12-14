using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ContextMenuTrigger : ShadcnPart
{
    [CascadingParameter] private ContextMenu? Root { get; set; }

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

    private Task HandleContextMenuAsync(MouseEventArgs args) =>
        Root is null || Root.Disabled
            ? Task.CompletedTask
            : Root.OpenAtAsync(args.ClientX, args.ClientY);

    /// <summary>
    /// Opens the menu from the keyboard where the platform expects a context menu: Shift+F10 and
    /// the dedicated ContextMenu key. There is no pointer position, so the panel opens at the
    /// trigger's lower-left corner like the native control.
    /// </summary>
    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Root is null || Root.Disabled)
        {
            return;
        }

        if (args.Key != "ContextMenu" && !(args.Key == "F10" && args.ShiftKey))
        {
            return;
        }

        var rect = await TriggerA11y.RectAsync(Js, _host);
        if (rect is null || rect.Length < 4)
        {
            return;
        }

        await Root.OpenAtAsync(rect[0], rect[3]);
    }
}
