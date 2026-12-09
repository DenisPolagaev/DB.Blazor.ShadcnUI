using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireTitle : ShadcnPart
{
    private string? Classes => MergeClass("cn-questionnaire-title cn-font-heading text-pretty");
}
