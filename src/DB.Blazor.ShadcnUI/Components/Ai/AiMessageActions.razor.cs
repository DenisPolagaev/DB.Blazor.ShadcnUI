using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The action toolbar of one assistant message: copy, retry and edit. Each action is an
/// <see cref="EventCallback"/> the consumer wires; an action whose callback has no delegate is not
/// rendered, so a read-only reply shows no dead buttons.
/// </summary>
/// <remarks>
/// The labels come from <see cref="ShadcnLocalizer"/> (<c>Copy</c>, <c>Retry</c>, <c>Edit</c>) and are
/// used as both <c>aria-label</c> and <c>title</c> of the icon buttons. Extra actions (a share, a
/// thumbs-down) go into <see cref="ShadcnPart.ChildContent"/>.
/// </remarks>
public partial class AiMessageActions : ShadcnPart
{
    /// <summary>Raised when the copy action is pressed.</summary>
    [Parameter]
    public EventCallback Copy { get; set; }

    /// <summary>Raised when the retry action is pressed.</summary>
    [Parameter]
    public EventCallback Retry { get; set; }

    /// <summary>Raised when the edit action is pressed.</summary>
    [Parameter]
    public EventCallback Edit { get; set; }

    /// <summary>Accessible name of the copy button; a localized "Copy" when unset.</summary>
    [Parameter]
    public string? CopyLabel { get; set; }

    /// <summary>Accessible name of the retry button; a localized "Retry" when unset.</summary>
    [Parameter]
    public string? RetryLabel { get; set; }

    /// <summary>Accessible name of the edit button; a localized "Edit" when unset.</summary>
    [Parameter]
    public string? EditLabel { get; set; }

    /// <summary>Disables every rendered action.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    private string CopyText => CopyLabel ?? ShadcnLocalizer.Get("Copy");

    private string RetryText => RetryLabel ?? ShadcnLocalizer.Get("Retry");

    private string EditText => EditLabel ?? ShadcnLocalizer.Get("Edit");

    private bool HasActions =>
        Copy.HasDelegate || Retry.HasDelegate || Edit.HasDelegate || ChildContent is not null;

    private string? Classes => MergeClass("cn-ai-message-actions flex items-center gap-0.5");

    private Task HandleCopyAsync() => Copy.InvokeAsync();

    private Task HandleRetryAsync() => Retry.InvokeAsync();

    private Task HandleEditAsync() => Edit.InvokeAsync();
}
