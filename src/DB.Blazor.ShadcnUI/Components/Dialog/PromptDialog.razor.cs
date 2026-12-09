using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The built-in single-field prompt rendered by <see cref="IShadcnDialogService.PromptAsync"/>:
/// label, input, inline validation and the confirm/cancel actions.
/// </summary>
public partial class PromptDialog
{


    private readonly string _inputId = ShadcnId.New("prompt-input");
    private string? _value;
    private string? _error;

    /// <summary>The typed handle the buttons settle; a cancellation returns <c>null</c>.</summary>
    [Parameter, EditorRequired]
    public DialogInstance<string> Dialog { get; set; } = default!;

    /// <summary>Optional label rendered above the input and associated through <c>for</c>.</summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>The initial input value.</summary>
    [Parameter]
    public string? DefaultValue { get; set; }

    /// <summary>
    /// Optional validator: returns an error message for a rejected value, or <see langword="null"/>
    /// when the value may be submitted. A rejected value keeps the prompt open.
    /// </summary>
    [Parameter]
    public Func<string, string?>? Validate { get; set; }

    /// <summary>Label of the confirm button.</summary>
    [Parameter]
    public string ConfirmText { get; set; } = ShadcnLocalizer.Get("OK");

    /// <summary>Label of the cancel button.</summary>
    [Parameter]
    public string CancelText { get; set; } = ShadcnLocalizer.Get("Cancel");

    /// <inheritdoc />
    protected override void OnInitialized() => _value = DefaultValue;

    /// <summary>Accepts a new input value and clears the previous validation error.</summary>
    private void OnValueChanged(string? value)
    {
        _value = value;
        _error = null;
    }

    /// <summary>Submits on Enter, matching a native form field.</summary>
    private Task OnKeyDown(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs args) =>
        args.Key == "Enter" ? OnConfirm() : Task.CompletedTask;

    /// <summary>Validates the current value and settles the dialog, or shows the error.</summary>
    private Task OnConfirm()
    {
        var value = _value ?? string.Empty;
        var error = Validate?.Invoke(value);
        if (!string.IsNullOrWhiteSpace(error))
        {
            _error = error;
            return InvokeAsync(StateHasChanged);
        }

        Dialog.Close(value);
        return Task.CompletedTask;
    }

    /// <summary>Dismisses the prompt without a result.</summary>
    private void OnCancel() => Dialog.Cancel();

}
