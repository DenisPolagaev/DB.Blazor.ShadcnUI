using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ConfirmDialog
{
    /// <summary>The typed handle the buttons settle.</summary>
    [Parameter, EditorRequired]
    public DialogInstance<bool> Dialog { get; set; } = default!;

    /// <summary>Optional body text; <see cref="IShadcnDialogService.ConfirmAsync"/> uses the header instead.</summary>
    [Parameter]
    public string? Message { get; set; }

    /// <summary>Label of the confirm button.</summary>
    [Parameter]
    public string ConfirmText { get; set; } = ShadcnLocalizer.Get("OK");

    /// <summary>Label of the cancel button.</summary>
    [Parameter]
    public string CancelText { get; set; } = ShadcnLocalizer.Get("Cancel");

    /// <summary>
    /// Renders the cancel button; <see langword="true"/> by default. <see cref="IShadcnDialogService.AlertAsync"/>
    /// turns it off to show a single acknowledgement action.
    /// </summary>
    [Parameter]
    public bool ShowCancel { get; set; } = true;

    /// <summary>Visual variant of the confirm button.</summary>
    [Parameter]
    public ButtonVariant ConfirmVariant { get; set; } = ButtonVariant.Default;

    private void OnConfirm() => Dialog.Close(true);

    private void OnCancel() => Dialog.Close(false);
}
