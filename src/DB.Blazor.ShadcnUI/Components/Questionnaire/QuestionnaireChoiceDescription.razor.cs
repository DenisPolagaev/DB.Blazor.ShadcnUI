using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireChoiceDescription : ShadcnComponent
{
    /// <summary>The secondary description of a choice.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-questionnaire-choice-description");
}
