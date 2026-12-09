using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireSkip : QuestionnaireNavigationButton
{
    protected override ButtonVariant DefaultVariant => ButtonVariant.Outline;

    protected override bool Visible => Root?.ActiveItemRequired == false;

    protected override string Slot => "questionnaire-skip";

    protected override string LayoutClasses =>
        "cn-questionnaire-skip col-start-2 row-start-1 min-h-11 justify-self-end sm:min-h-0";

    protected override string DefaultLabel => ShadcnLocalizer.Get("Skip");

    protected override Task NavigateAsync() => Root?.SkipCurrentAsync() ?? Task.CompletedTask;
}
