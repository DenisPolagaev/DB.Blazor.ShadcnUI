using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Asks the person to approve or reject a tool call before it runs. The question is an
/// <see cref="Item"/> with Deny and Approve buttons; the component only raises the callbacks, the
/// consumer decides what the answer does.
/// </summary>
public partial class AiConfirmation : ShadcnPart
{
    /// <summary>The question, for example <c>Run rm -rf dist?</c>.</summary>
    [Parameter]
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional detail under the question, for example where the command runs.</summary>
    [Parameter]
    public string? Request { get; set; }

    /// <summary>Custom leading icon; <see langword="null"/> renders <see cref="TriangleAlertIcon"/>.</summary>
    [Parameter]
    public RenderFragment? Icon { get; set; }

    /// <summary>Approve button text; <see langword="null"/> uses the localized "Approve".</summary>
    [Parameter]
    public string? ApproveText { get; set; }

    /// <summary>Deny button text; <see langword="null"/> uses the localized "Deny".</summary>
    [Parameter]
    public string? RejectText { get; set; }

    /// <summary>Accessible name of the group; <see langword="null"/> falls back to <see cref="Title"/>.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Disables both answers, for example while a previous answer is in flight.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Raised when the person approves the request.</summary>
    [Parameter]
    public EventCallback OnApprove { get; set; }

    /// <summary>Raised when the person rejects the request.</summary>
    [Parameter]
    public EventCallback OnReject { get; set; }

    private string ApproveTextValue => ApproveText ?? ShadcnLocalizer.Get("Approve");

    private string RejectTextValue => RejectText ?? ShadcnLocalizer.Get("Deny");

    private string ApproveAriaLabel => string.IsNullOrWhiteSpace(Title)
        ? ApproveTextValue
        : ShadcnLocalizer.Format("Approve {0}", Title);

    private string RejectAriaLabel => string.IsNullOrWhiteSpace(Title)
        ? RejectTextValue
        : ShadcnLocalizer.Format("Deny {0}", Title);

    private string EffectiveLabel => AriaLabel
        ?? (string.IsNullOrWhiteSpace(Title) ? ShadcnLocalizer.Get("Confirmation") : Title);

    private string? Classes => MergeClass("flex w-full min-w-0 flex-col");

    private Task ApproveAsync() => OnApprove.InvokeAsync();

    private Task RejectAsync() => OnReject.InvokeAsync();
}
