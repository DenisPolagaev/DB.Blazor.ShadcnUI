using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireDescription : ShadcnPart
{
    [CascadingParameter] private QuestionnaireItem? Item { get; set; }

    private string? Classes => MergeClass("cn-questionnaire-description text-pretty text-muted-foreground");

    protected override void OnInitialized() => Item?.RegisterDescription(ElementId);

    /// <inheritdoc />
    public void Dispose()
    {
        Item?.UnregisterDescription(ElementId);
        GC.SuppressFinalize(this);
    }
}
