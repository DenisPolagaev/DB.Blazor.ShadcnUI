using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireChoiceLabel : ShadcnPart
{
    private string? Classes => MergeClass(
        "cn-questionnaire-choice-label cn-questionnaire-choice-content flex min-w-0 flex-1 flex-col leading-snug");
}
