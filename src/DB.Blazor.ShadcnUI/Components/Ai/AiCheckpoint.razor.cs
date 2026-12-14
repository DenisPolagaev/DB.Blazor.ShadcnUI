using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A point in the conversation the person can return to. It renders a
/// <see cref="Marker"/> with a label and, when <see cref="OnRestore"/> has a handler, a Restore
/// button; the consumer truncates the thread in the callback.
/// </summary>
public partial class AiCheckpoint : ShadcnPart
{
    /// <summary>The checkpoint label, for example <c>Button renamed</c>.</summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>Custom leading icon; <see langword="null"/> renders <see cref="CircleCheckIcon"/>.</summary>
    [Parameter]
    public RenderFragment? Icon { get; set; }

    /// <summary>Text of the Restore button; <see langword="null"/> uses the localized "Restore".</summary>
    [Parameter]
    public string? RestoreText { get; set; }

    /// <summary>Raised when the person restores the conversation to this checkpoint.</summary>
    [Parameter]
    public EventCallback OnRestore { get; set; }

    private bool ShowRestoreButton => OnRestore.HasDelegate;

    private string RestoreTextValue => RestoreText ?? ShadcnLocalizer.Get("Restore");

    private string RestoreAriaLabel => string.IsNullOrWhiteSpace(Label)
        ? RestoreTextValue
        : ShadcnLocalizer.Format("Restore to {0}", Label);

    private string? Classes => MergeClass("flex w-full min-w-0 items-center text-sm");

    private Task RestoreAsync() => OnRestore.InvokeAsync();
}
