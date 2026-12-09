using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireTitle : ShadcnComponent
{
    /// <summary>The question title (the fieldset legend).</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-questionnaire-title cn-font-heading text-pretty");
}
