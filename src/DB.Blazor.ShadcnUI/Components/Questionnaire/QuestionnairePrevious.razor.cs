using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnairePrevious : QuestionnaireNavigationButton
{
    protected override ButtonVariant DefaultVariant => ButtonVariant.Outline;

    protected override bool Visible => Root is { Total: > 1, First: false };

    protected override string Slot => "questionnaire-previous";

    protected override string LayoutClasses =>
        "cn-questionnaire-previous col-start-1 row-start-1 min-h-11 justify-self-start sm:min-h-0";

    protected override string DefaultLabel => ShadcnLocalizer.Get("Previous");

    protected override Task NavigateAsync() => Root?.GoPreviousAsync() ?? Task.CompletedTask;
}
