using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireDescription : ShadcnComponent
{
    [CascadingParameter] private QuestionnaireItem? Item { get; set; }

    /// <summary>The question description, associated with the item through <c>aria-describedby</c>.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-questionnaire-description text-pretty text-muted-foreground");

    protected override void OnInitialized() => Item?.RegisterDescription(ElementId);

    /// <inheritdoc />
    public void Dispose()
    {
        Item?.UnregisterDescription(ElementId);
        GC.SuppressFinalize(this);
    }
}
