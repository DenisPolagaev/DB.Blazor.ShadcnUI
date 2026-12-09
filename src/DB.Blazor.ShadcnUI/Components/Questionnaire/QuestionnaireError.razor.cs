using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireError : ShadcnComponent
{
    [CascadingParameter] private QuestionnaireItem? Item { get; set; }

    /// <summary>Custom error text; when omitted the primitive's default message is used.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string DefaultMessage => ShadcnLocalizer.Get(Item?.Required == true
        ? "QuestionnaireErrorRequired"
        : "QuestionnaireErrorOptional");

    private RenderFragment Content => ChildContent ?? (RenderFragment)(builder => builder.AddContent(0, DefaultMessage));

    private string? Classes => MergeClass("cn-questionnaire-error text-destructive");

    /// <inheritdoc />
    protected override string SlotName => "questionnaire-error";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        Item?.RegisterError(ElementId);

        if (Item?.Owner is { } owner)
        {
            owner.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Item is { } item)
        {
            item.UnregisterError(ElementId);

            if (item.Owner is { } owner)
            {
                owner.Changed -= OnRootChanged;
            }
        }

        GC.SuppressFinalize(this);
    }
}
