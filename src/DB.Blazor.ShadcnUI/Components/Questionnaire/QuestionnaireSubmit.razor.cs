using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireSubmit : QuestionnaireNavigationButton
{
    protected override bool Visible => Root is { Total: > 0, Last: true };

    protected override string Slot => "questionnaire-submit";

    protected override string LayoutClasses =>
        "cn-questionnaire-submit col-start-3 row-start-1 min-h-11 justify-self-end sm:min-h-0";

    protected override string DefaultLabel => ShadcnLocalizer.Get("Submit");

    protected override string? KeyboardShortcut => "Enter";

    protected override Task NavigateAsync() => Root is null ? Task.CompletedTask : Root.SubmitAsync();
}
