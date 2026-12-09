using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireChoiceShortcut : ShadcnComponent
{
    [CascadingParameter] private QuestionnaireChoice? Choice { get; set; }

    /// <summary>The shortcut key to display; falls back to the owning choice when omitted.</summary>
    [Parameter] public string? Shortcut { get; set; }

    private string? ShortcutValue => Shortcut ?? Choice?.Shortcut;

    private string? Classes => MergeClass(
        "cn-questionnaire-choice-shortcut cn-questionnaire-shortcut pointer-events-none ms-auto hidden shrink-0 " +
        "group-data-[shortcut]/questionnaire-choice:inline-flex");
}
