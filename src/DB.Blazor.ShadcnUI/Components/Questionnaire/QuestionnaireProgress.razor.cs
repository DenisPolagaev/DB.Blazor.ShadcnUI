using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireProgress : ShadcnComponent
{
    [CascadingParameter] private Questionnaire? Root { get; set; }

    /// <summary>Optional custom progress content; defaults to the primitive's "Question N of M" text.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private int Total => Root?.Total ?? 0;

    private int Current => Root?.Current ?? 0;

    private bool First => Root?.First ?? false;

    private bool Last => Root?.Last ?? false;

    private string? Label => Total > 0
        ? ShadcnLocalizer.Format("QuestionOf", Current, Total)
        : null;

    private RenderFragment? TextLabel => Label is null
        ? null
        : (RenderFragment)(builder => builder.AddContent(0, Label));

    private string? Classes => MergeClass(
        "cn-questionnaire-progress min-h-[1lh] w-fit min-w-[14ch] font-medium text-muted-foreground tabular-nums");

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
