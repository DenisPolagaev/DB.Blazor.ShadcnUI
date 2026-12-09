using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireChoices : ShadcnPart
{
    [CascadingParameter] private Questionnaire? Root { get; set; }

    private string? Shortcuts => Root?.ShortcutMode is { } mode ? mode.ToDataValue() : null;

    private string? Classes => MergeClass("cn-questionnaire-choices group/questionnaire-choices grid min-w-0");

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Root is not null)
        {
            Root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Root is not null)
        {
            Root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }
}
