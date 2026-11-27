using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Questionnaire state machine and markup contract: the <c>data-slot</c> attributes, the
/// derived <c>data-*</c> state, progress text, validation, navigation, answers and shortcuts.
/// </summary>
public class QuestionnaireTests : BunitContext
{
    private static readonly RenderFragment Empty = _ => { };

    [Fact]
    public void Questionnaire_RendersEverySlotAndStateAttribute()
    {
        var cut = RenderQuestionnaire(
            Group(
                Progress(),
                Item(
                    "direction",
                    "Direction",
                    Choices(Choice("a", "Delegation"), Choice("b", "Questions"), Input()),
                    required: true,
                    invalid: true),
                Actions(Previous(), Skip(), NextButton(), Submit())),
            parameters => parameters
                .Add(p => p.DefaultItem, "direction")
                .Add(p => p.Shortcuts, (QuestionnaireShortcutMode?)QuestionnaireShortcutMode.Letters));

        var form = cut.Find("form");
        Assert.Equal("questionnaire", form.GetAttribute("data-slot"));
        Assert.Equal("letters", form.GetAttribute("data-shortcuts"));
        Assert.Contains("cn-questionnaire", form.ClassName);

        Assert.Equal("Question 1 of 1", cut.Find("[data-slot='questionnaire-progress']").TextContent.Trim());

        var item = cut.Find("[data-slot='questionnaire-item']");
        Assert.True(item.HasAttribute("data-active"));
        Assert.Equal("unanswered", item.GetAttribute("data-status"));
        Assert.True(item.HasAttribute("data-required"));
        Assert.True(item.HasAttribute("data-invalid"));
        Assert.False(item.HasAttribute("data-multiple"));
        Assert.False(item.HasAttribute("data-disabled"));

        Assert.Equal("Direction", cut.Find("[data-slot='questionnaire-title']").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-slot='questionnaire-choices'][data-shortcuts='letters']"));

        var choice = cut.Find("[data-slot='questionnaire-choice']");
        Assert.Equal("radio", choice.GetAttribute("data-type"));
        Assert.True(choice.HasAttribute("data-unchecked"));
        Assert.Equal("A", choice.GetAttribute("data-shortcut"));
        Assert.NotNull(choice.QuerySelector("[data-slot='questionnaire-choice-input'][type='radio']"));
        Assert.NotNull(choice.QuerySelector("[data-slot='questionnaire-choice-indicator']"));
        Assert.NotNull(choice.QuerySelector("[data-slot='questionnaire-choice-indicator-dot']"));
        Assert.NotNull(choice.QuerySelector("[data-slot='questionnaire-choice-indicator-check']"));
        Assert.NotNull(choice.QuerySelector("[data-slot='questionnaire-choice-label']"));
        Assert.NotNull(choice.QuerySelector("[data-slot='questionnaire-choice-shortcut']"));

        Assert.NotNull(cut.Find("[data-slot='questionnaire-input-wrapper'] input[data-slot='questionnaire-input']"));
        Assert.NotNull(cut.Find("[data-slot='questionnaire-error']"));
        Assert.Equal("Choose an answer to continue.", cut.Find("[data-slot='questionnaire-error']").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-slot='questionnaire-actions']"));
        Assert.NotNull(cut.Find("button[data-slot='questionnaire-previous']"));
        Assert.NotNull(cut.Find("button[data-slot='questionnaire-skip']"));
        Assert.NotNull(cut.Find("button[data-slot='questionnaire-next']"));
        Assert.NotNull(cut.Find("button[data-slot='questionnaire-submit']"));
    }

    [Fact]
    public void Progress_TracksTheActiveItem()
    {
        var cut = RenderQuestionnaire(
            Group(
                Progress(),
                Item("one", "One", Choices(Choice("a", "A")), required: true),
                Item("two", "Two", Choices(Choice("b", "B"))),
                Item("three", "Three", Choices(Choice("c", "C"))),
                Actions(Previous(), Skip(), NextButton(), Submit())));

        Assert.Equal("Question 1 of 3", cut.Find("[data-slot='questionnaire-progress']").TextContent.Trim());

        cut.Find("input[data-slot='questionnaire-choice-input'][value='a']").Change(true);
        cut.Find("button[data-slot='questionnaire-next']").Click();

        Assert.Equal("Question 2 of 3", cut.Find("[data-slot='questionnaire-progress']").TextContent.Trim());
    }

    [Fact]
    public void Next_ValidatesAndAdvances_ThenPreviousGoesBack()
    {
        var changed = new List<string>();
        var cut = RenderQuestionnaire(
            Group(
                Item("one", "One", Choices(Choice("a", "A")), required: true),
                Item("two", "Two"),
                Actions(Previous(), Skip(), NextButton(), Submit())),
            parameters => parameters.Add(p => p.ItemChanged, name => changed.Add(name ?? string.Empty)));

        cut.Find("input[data-slot='questionnaire-choice-input'][value='a']").Change(true);
        cut.Find("button[data-slot='questionnaire-next']").Click();

        Assert.Equal("Two", ActiveTitle(cut));
        Assert.Single(changed);
        Assert.Equal("two", changed[0]);

        cut.Find("button[data-slot='questionnaire-previous']").Click();

        Assert.Equal("One", ActiveTitle(cut));
        Assert.Equal(2, changed.Count);
        Assert.Equal(new[] { "two", "one" }, changed);
    }

    [Fact]
    public void Next_BlocksAnUnansweredRequiredItemAndShowsTheError()
    {
        var cut = RenderQuestionnaire(
            Group(
                Item("one", "One", Choices(Choice("a", "A")), required: true),
                Item("two", "Two"),
                Actions(Previous(), Skip(), NextButton(), Submit())));

        Assert.Empty(cut.FindAll("[data-slot='questionnaire-error']"));

        cut.Find("button[data-slot='questionnaire-next']").Click();

        Assert.Equal("One", ActiveTitle(cut));
        Assert.Equal("unanswered", cut.FindAll("[data-slot='questionnaire-item']")[0].GetAttribute("data-status"));
        Assert.True(cut.FindAll("[data-slot='questionnaire-item']")[0].HasAttribute("data-invalid"));
        Assert.Equal("Choose an answer to continue.", cut.Find("[data-slot='questionnaire-error']").TextContent.Trim());
    }

    [Fact]
    public void SingleChoice_ReplacesThePreviousSelection()
    {
        var cut = RenderQuestionnaire(
            Group(
                Item("one", "One", Choices(Choice("a", "A"), Choice("b", "B")), required: true),
                Actions(NextButton(), Submit())));

        var first = cut.Find("input[data-slot='questionnaire-choice-input'][value='a']");
        var second = cut.Find("input[data-slot='questionnaire-choice-input'][value='b']");

        first.Change(true);
        Assert.True(cut.Find("input[data-slot='questionnaire-choice-input'][value='a']").HasAttribute("checked"));

        second.Change(true);

        Assert.False(cut.Find("input[data-slot='questionnaire-choice-input'][value='a']").HasAttribute("checked"));
        Assert.True(cut.Find("input[data-slot='questionnaire-choice-input'][value='b']").HasAttribute("checked"));
        Assert.Equal("answered", cut.Find("[data-slot='questionnaire-item']").GetAttribute("data-status"));
        Assert.True(cut.Find("[data-slot='questionnaire-item']").HasAttribute("data-active"));
    }

    [Fact]
    public void MultipleChoice_AppendsEverySelection()
    {
        QuestionnaireAnswers? answers = null;
        var cut = RenderQuestionnaire(
            Group(
                Item("signals", "Signals", Choices(Choice("x", "X"), Choice("y", "Y")), multiple: true, required: true),
                Actions(Submit())),
            parameters => parameters.Add(p => p.AnswersChanged, snapshot => answers = snapshot));

        cut.Find("input[data-slot='questionnaire-choice-input'][value='x']").Change(true);
        cut.Find("input[data-slot='questionnaire-choice-input'][value='y']").Change(true);

        Assert.NotNull(answers);
        var snapshot = answers!;
        Assert.Equal(new[] { "x", "y" }, snapshot.Selected("signals"));
        Assert.True(snapshot.IsAnswered("signals"));
        Assert.True(snapshot.TryGetValue("signals", out var values));
        Assert.Equal(new[] { "x", "y" }, values);
        Assert.True(cut.Find("[data-slot='questionnaire-item']").HasAttribute("data-multiple"));
        Assert.Equal("checkbox", cut.Find("[data-slot='questionnaire-choice']").GetAttribute("data-type"));
    }

    [Fact]
    public void FreeformInput_IsRecordedAsAnAnswer()
    {
        QuestionnaireAnswers? answers = null;
        var cut = RenderQuestionnaire(
            Group(
                Item("approach", "Approach", Choices(Choice("a", "A"), Input()), required: true),
                Actions(Submit())),
            parameters => parameters.Add(p => p.AnswersChanged, snapshot => answers = snapshot));

        cut.Find("input[data-slot='questionnaire-input']").Input("Describe another approach");

        Assert.NotNull(answers);
        Assert.Equal(new[] { "Describe another approach" }, answers!.Selected("approach"));
        Assert.True(cut.Find("[data-slot='questionnaire-input']").HasAttribute("data-filled"));
    }

    [Fact]
    public void Skip_MarksTheOptionalItemSkippedAndAdvances()
    {
        var cut = RenderQuestionnaire(
            Group(
                Item("one", "One", Choices(Choice("a", "A"))),
                Item("two", "Two"),
                Actions(Previous(), Skip(), NextButton(), Submit())));

        cut.Find("button[data-slot='questionnaire-skip']").Click();

        Assert.Equal("skipped", cut.FindAll("[data-slot='questionnaire-item']")[0].GetAttribute("data-status"));
        Assert.Equal("Two", ActiveTitle(cut));
    }

    [Fact]
    public void Submit_RaisesSubmittedWithEveryAnswer()
    {
        QuestionnaireAnswers? submitted = null;
        var cut = RenderQuestionnaire(
            Group(
                Item("only", "Only", Choices(Choice("go", "Go")), required: true),
                Actions(Submit())),
            parameters => parameters.Add(p => p.Submitted, answers => submitted = answers));

        cut.Find("input[data-slot='questionnaire-choice-input'][value='go']").Change(true);
        cut.Find("button[data-slot='questionnaire-submit']").Click();

        Assert.NotNull(submitted);
        var answers = submitted!;
        Assert.Equal(new[] { "go" }, answers.Selected("only"));
        Assert.True(answers.IsAnswered("only"));
        Assert.Equal("answered", cut.Find("[data-slot='questionnaire-item']").GetAttribute("data-status"));
    }

    [Fact]
    public void Shortcut_SelectsTheMatchingChoice()
    {
        QuestionnaireAnswers? answers = null;
        var cut = RenderQuestionnaire(
            Group(
                Item("action", "Action", Choices(Choice("inspect", "Inspect"), Choice("tests", "Tests")), required: true),
                Actions(Submit())),
            parameters => parameters
                .Add(p => p.Shortcuts, (QuestionnaireShortcutMode?)QuestionnaireShortcutMode.Letters)
                .Add(p => p.AnswersChanged, snapshot => answers = snapshot));

        cut.Find("form").TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "b" });

        Assert.True(cut.Find("input[data-slot='questionnaire-choice-input'][value='tests']").HasAttribute("checked"));
        Assert.NotNull(answers);
        Assert.Equal(new[] { "tests" }, answers!.Selected("action"));
        Assert.Equal("B", cut.FindAll("[data-slot='questionnaire-choice']")[1].GetAttribute("data-shortcut"));
    }

    [Fact]
    public void NavigationButtons_RenderAsButtonsWithTheShadcnDefaults()
    {
        var cut = RenderQuestionnaire(
            Group(
                Item("one", "One"),
                Item("two", "Two"),
                Actions(Previous(), Skip(), NextButton(), Submit())));

        var previous = cut.Find("button[data-slot='questionnaire-previous']");
        Assert.Equal("outline", previous.GetAttribute("data-variant"));
        Assert.Equal("default", previous.GetAttribute("data-size"));
        Assert.Contains("cn-button", previous.ClassName);
        Assert.Contains("cn-questionnaire-previous", previous.ClassName);
        Assert.Contains("col-start-1", previous.ClassName);
        Assert.Contains("min-h-11", previous.ClassName);
        Assert.Equal("Previous", previous.TextContent.Trim());

        var skip = cut.Find("button[data-slot='questionnaire-skip']");
        Assert.Equal("outline", skip.GetAttribute("data-variant"));
        Assert.Equal("default", skip.GetAttribute("data-size"));
        Assert.Equal("Skip", skip.TextContent.Trim());

        var next = cut.Find("button[data-slot='questionnaire-next']");
        Assert.Equal("default", next.GetAttribute("data-variant"));
        Assert.Equal("default", next.GetAttribute("data-size"));
        Assert.Contains("cn-questionnaire-next", next.ClassName);
        Assert.Contains("col-start-3", next.ClassName);
        Assert.Equal("Next", next.TextContent.Trim());

        var submit = cut.Find("button[data-slot='questionnaire-submit']");
        Assert.Equal("default", submit.GetAttribute("data-variant"));
        Assert.Equal("default", submit.GetAttribute("data-size"));
        Assert.Contains("cn-questionnaire-submit", submit.ClassName);
        Assert.Equal("Submit", submit.TextContent.Trim());
    }

    [Fact]
    public void Class_IsMergedOnEveryPart()
    {
        var cut = RenderQuestionnaire(
            Group(
                Progress("text-foreground"),
                Item("one", "One", Choices(Choice("a", "A", @class: "min-h-0")), required: true, @class: "p-2"),
                Actions(Previous("w-full"))),
            parameters => parameters.Add(p => p.Class, "max-w-md"));

        var form = cut.Find("form");
        Assert.Contains("cn-questionnaire", form.ClassName);
        Assert.Contains("max-w-md", form.ClassName);

        var item = cut.Find("[data-slot='questionnaire-item']");
        Assert.Contains("cn-questionnaire-item", item.ClassName);
        Assert.Contains("p-2", item.ClassName);
        Assert.DoesNotContain("p-0", item.ClassName);

        var choice = cut.Find("[data-slot='questionnaire-choice']");
        Assert.Contains("cn-questionnaire-choice", choice.ClassName);
        Assert.Contains("min-h-0", choice.ClassName);
        Assert.DoesNotContain("min-h-11", choice.ClassName);

        var progress = cut.Find("[data-slot='questionnaire-progress']");
        Assert.Contains("text-foreground", progress.ClassName);
        Assert.DoesNotContain("text-muted-foreground", progress.ClassName);

        var previous = cut.Find("button[data-slot='questionnaire-previous']");
        Assert.Contains("w-full", previous.ClassName);
        Assert.Contains("cn-button", previous.ClassName);
    }

    [Fact]
    public void Choice_RadioChangeEventSelectsTheChoice()
    {
        var cut = RenderQuestionnaire(
            Group(
                Progress(),
                Item("direction", "Direction", Choices(Choice("a", "A"), Choice("b", "B")), required: true),
                Actions(NextButton())),
            parameters => parameters.Add(p => p.DefaultItem, "direction"));

        // Native radio `change` carries the radio's value string (not a bool); it must still select.
        cut.FindAll("[data-slot='questionnaire-choice-input']")[0].Change("a");

        cut.WaitForAssertion(() =>
        {
            var choice = cut.FindAll("[data-slot='questionnaire-choice']")[0];
            Assert.True(choice.HasAttribute("data-checked"));
            Assert.Equal("answered", cut.Find("[data-slot='questionnaire-item']").GetAttribute("data-status"));
        });
    }
    private IRenderedComponent<Questionnaire> RenderQuestionnaire(
        RenderFragment content,
        Action<ComponentParameterCollectionBuilder<Questionnaire>>? configure = null) =>
        Render<Questionnaire>(parameters =>
        {
            configure?.Invoke(parameters);
            parameters.AddChildContent(content);
        });

    private static string? ActiveTitle(IRenderedComponent<Questionnaire> cut) =>
        cut.Find("[data-slot='questionnaire-item'][data-active] [data-slot='questionnaire-title']").TextContent.Trim();

    private static RenderFragment Group(params RenderFragment[] fragments) => builder =>
    {
        var sequence = 0;
        foreach (var fragment in fragments)
        {
            builder.AddContent(sequence++, fragment);
        }
    };

    private static RenderFragment Text(string? text) => builder => builder.AddContent(0, text);

    private static RenderFragment Title(string text) => builder =>
    {
        builder.OpenComponent<QuestionnaireTitle>(0);
        builder.AddAttribute(1, "ChildContent", Text(text));
        builder.CloseComponent();
    };

    private static RenderFragment Description(string text) => builder =>
    {
        builder.OpenComponent<QuestionnaireDescription>(0);
        builder.AddAttribute(1, "ChildContent", Text(text));
        builder.CloseComponent();
    };

    private static RenderFragment Choice(string value, string label, bool disabled = false, string? @class = null) => builder =>
    {
        builder.OpenComponent<QuestionnaireChoice>(0);
        builder.AddAttribute(1, "Value", value);
        builder.AddAttribute(2, "Disabled", disabled);
        if (@class is not null)
        {
            builder.AddAttribute(3, "Class", @class);
        }

        builder.AddAttribute(4, "ChildContent", Text(label));
        builder.CloseComponent();
    };

    private static RenderFragment Choices(params RenderFragment[] children) => builder =>
    {
        builder.OpenComponent<QuestionnaireChoices>(0);
        builder.AddAttribute(1, "ChildContent", Group(children));
        builder.CloseComponent();
    };

    private static RenderFragment Input(string placeholder = "Another answer") => builder =>
    {
        builder.OpenComponent<QuestionnaireInput>(0);
        builder.AddAttribute(1, "Placeholder", placeholder);
        builder.CloseComponent();
    };

    private static RenderFragment Error() => builder =>
    {
        builder.OpenComponent<QuestionnaireError>(0);
        builder.CloseComponent();
    };

    private static RenderFragment Progress(string? @class = null) => builder =>
    {
        builder.OpenComponent<QuestionnaireProgress>(0);
        if (@class is not null)
        {
            builder.AddAttribute(1, "Class", @class);
        }

        builder.CloseComponent();
    };

    private static RenderFragment Item(
        string name,
        string title,
        RenderFragment? choices = null,
        bool required = false,
        bool multiple = false,
        bool disabled = false,
        bool invalid = false,
        string? @class = null) => builder =>
    {
        builder.OpenComponent<QuestionnaireItem>(0);
        builder.AddAttribute(1, "Name", name);
        builder.AddAttribute(2, "Required", required);
        builder.AddAttribute(3, "Multiple", multiple);
        builder.AddAttribute(4, "Disabled", disabled);
        builder.AddAttribute(5, "Invalid", invalid);
        if (@class is not null)
        {
            builder.AddAttribute(6, "Class", @class);
        }

        builder.AddAttribute(7, "ChildContent", Group(Title(title), Description(title + " description"), choices ?? Empty, Error()));
        builder.CloseComponent();
    };

    private static RenderFragment Actions(params RenderFragment[] buttons) => builder =>
    {
        builder.OpenComponent<QuestionnaireActions>(0);
        builder.AddAttribute(1, "ChildContent", Group(buttons));
        builder.CloseComponent();
    };

    private static RenderFragment Previous(string? @class = null) => Navigation<QuestionnairePrevious>(@class);

    private static RenderFragment Skip(string? @class = null) => Navigation<QuestionnaireSkip>(@class);

    private static RenderFragment NextButton(string? @class = null) => Navigation<QuestionnaireNext>(@class);

    private static RenderFragment Submit(string? @class = null) => Navigation<QuestionnaireSubmit>(@class);

    private static RenderFragment Navigation<TComponent>(string? @class)
        where TComponent : IComponent => builder =>
    {
        builder.OpenComponent<TComponent>(0);
        if (@class is not null)
        {
            builder.AddAttribute(1, "Class", @class);
        }

        builder.CloseComponent();
    };
}
