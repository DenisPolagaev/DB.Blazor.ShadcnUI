using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireChoices : ShadcnComponent
{
    [CascadingParameter] private Questionnaire? Root { get; set; }

    /// <summary>The choices (and optional freeform input) of the current item.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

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
