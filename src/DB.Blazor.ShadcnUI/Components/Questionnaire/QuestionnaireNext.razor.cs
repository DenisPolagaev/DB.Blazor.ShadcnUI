using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireNext : QuestionnaireNavigationButton
{
    protected override bool Visible => Root is { Total: > 1, Last: false };

    protected override string Slot => "questionnaire-next";

    protected override string LayoutClasses =>
        "cn-questionnaire-next col-start-3 row-start-1 min-h-11 justify-self-end sm:min-h-0";

    protected override string DefaultLabel => ShadcnLocalizer.Get("Next");

    protected override string? KeyboardShortcut => "Enter";

    protected override Task NavigateAsync() => Root?.GoNextAsync() ?? Task.CompletedTask;
}
