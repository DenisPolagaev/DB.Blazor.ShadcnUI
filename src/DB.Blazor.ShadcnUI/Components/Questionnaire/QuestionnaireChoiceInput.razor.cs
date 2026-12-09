using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireChoiceInput : ShadcnComponent
{
    [CascadingParameter] private QuestionnaireChoice? Choice { get; set; }

    [CascadingParameter] private QuestionnaireItem? Item { get; set; }

    /// <summary>The checked state rendered on the native input.</summary>
    [Parameter] public bool Checked { get; set; }

    /// <summary>The native input type, <c>radio</c> or <c>checkbox</c>.</summary>
    [Parameter] public string Type { get; set; } = "radio";

    /// <summary>The submitted choice value.</summary>
    [Parameter] public string Value { get; set; } = "";

    /// <summary>Disables the native input.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Marks the input invalid when the owning item is invalid.</summary>
    [Parameter] public bool Invalid { get; set; }

    /// <summary>The displayed keyboard shortcut, or <c>null</c>.</summary>
    [Parameter] public string? Shortcut { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "questionnaire-choice-input";

    private string? Name => Item?.Status == QuestionnaireItemStatus.Skipped ? null : Item?.Name;

    private bool Required => Item is { Required: true, Multiple: false, HasInputAnswer: false };

    private string? Classes => MergeClass("cn-questionnaire-choice-input absolute inset-0 z-10 size-full cursor-pointer opacity-0");

    private async Task HandleChangeAsync(ChangeEventArgs args)
    {
        if (Choice is null)
        {
            return;
        }

        // A radio only raises `change` when it becomes selected, and Blazor passes the radio's
        // `value` string (not a bool) for it. Only checkboxes carry an actual checked state.
        var next = Type == "checkbox"
            ? args.Value switch
            {
                bool value => value,
                string text => string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(text, "on", StringComparison.OrdinalIgnoreCase),
                _ => false,
            }
            : true;

        await Choice.SetCheckedAsync(next);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key != "Enter" || args.CtrlKey || args.AltKey || args.MetaKey)
        {
            return;
        }

        if (Choice is { IsChecked: true } && Item?.Owner is { } owner)
        {
            await owner.ConfirmCurrentAsync();
        }
    }
}
