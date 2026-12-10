using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the localizer contract and the shipped Russian UI: English stays the default even on a
/// Russian machine, the resx pairs translate every component label, and the fallback is the key.
/// </summary>
[CollectionDefinition("Localization", DisableParallelization = true)]
public sealed class LocalizationCollectionDefinition
{
}

/// <summary>Exercises <see cref="ShadcnLocalizer"/> and the localized component labels.</summary>
[Collection("Localization")]
public class LocalizationTests : BunitContext
{
    public LocalizationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    protected override void Dispose(bool disposing)
    {
        ShadcnLocalizer.UseEnglish();
        base.Dispose(disposing);
    }

    [Fact]
    public void English_IsTheDefault_EvenWhenTheAmbientUiCultureIsRussian()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");

            ShadcnLocalizer.UseEnglish();

            Assert.Equal("Close", ShadcnLocalizer.Get("Close"));
            Assert.Equal("Next slide", ShadcnLocalizer.Get("NextSlide"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void RussianCulture_ReturnsTheRussianTranslation()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        Assert.Equal("Закрыть", ShadcnLocalizer.Get("Close"));
        Assert.Equal("Следующий слайд", ShadcnLocalizer.Get("NextSlide"));
    }

    [Fact]
    public void UseEnglish_RestoresTheEnglishDefault()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");
        Assert.Equal("Закрыть", ShadcnLocalizer.Get("Close"));

        ShadcnLocalizer.UseEnglish();

        Assert.Equal("Close", ShadcnLocalizer.Get("Close"));
        Assert.Null(ShadcnLocalizer.Culture);
    }

    [Fact]
    public void ThreadUiCulture_LocalizesWhenNoExplicitCultureWasAssigned()
    {
        // A Blazor WebAssembly host cannot rely on an ambient value surviving a render dispatch,
        // so the app-wide culture it already sets for its own resources must be enough.
        var previous = CultureInfo.DefaultThreadCurrentUICulture;
        try
        {
            ShadcnLocalizer.UseEnglish();
            CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("ru");

            Assert.Equal("Закрыть", ShadcnLocalizer.Get("Close"));
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentUICulture = previous;
        }
    }

    [Fact]
    public void MissingKey_FallsBackToTheKey()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        Assert.Equal("A key that does not exist", ShadcnLocalizer.Get("A key that does not exist"));
    }

    [Fact]
    public void Format_UsesTheCurrentCulture()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        Assert.Equal("Вопрос 2 из 5", ShadcnLocalizer.Format("QuestionOf", 2, 5));
    }

    [Fact]
    public void Format_UsesAnExplicitCulture()
    {
        var russian = ShadcnLocalizer.Format(new CultureInfo("ru"), "QuestionOf", 3, 4);
        var english = ShadcnLocalizer.Format(new CultureInfo("en"), "QuestionOf", 3, 4);

        Assert.Equal("Вопрос 3 из 4", russian);
        Assert.Equal("Question 3 of 4", english);
    }

    [Fact]
    public void IsRightToLeft_FollowsTheCurrentCulture()
    {
        ShadcnLocalizer.UseEnglish();
        Assert.False(ShadcnLocalizer.IsRightToLeft);

        ShadcnLocalizer.Culture = new CultureInfo("ru");
        Assert.False(ShadcnLocalizer.IsRightToLeft);

        ShadcnLocalizer.Culture = new CultureInfo("ar");
        Assert.True(ShadcnLocalizer.IsRightToLeft);
    }

    [Fact]
    public void Dialog_RendersTheRussianCloseLabel()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<Dialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DialogContent>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        var close = cut.Find("[data-slot='dialog-close']");
        Assert.Equal("Закрыть", close.QuerySelector("span.sr-only")!.TextContent.Trim());
    }

    [Fact]
    public void Calendar_RendersRussianAccessibleLabels()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<DB.Blazor.ShadcnUI.Components.Calendar>(parameters => parameters
            .Add(calendar => calendar.Month, new DateOnly(2025, 1, 1))
            .Add(calendar => calendar.Culture, new CultureInfo("ru-RU"))
            .Add(calendar => calendar.CaptionLayout, CalendarCaptionLayout.Dropdown));

        Assert.Equal("Перейти к предыдущему месяцу", cut.Find("nav button").GetAttribute("aria-label"));
        Assert.Equal("Перейти к следующему месяцу", cut.FindAll("nav button")[1].GetAttribute("aria-label"));
        Assert.Equal("Выбрать месяц", cut.FindAll("select")[0].GetAttribute("aria-label"));
        Assert.Equal("Выбрать год", cut.FindAll("select")[1].GetAttribute("aria-label"));
        Assert.Equal(
            new DateOnly(2025, 1, 1).ToString("D", new CultureInfo("ru-RU")),
            cut.Find("button[data-date='2025-01-01']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Pagination_RendersRussianNavigationLabels()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<PaginationNext>();

        var link = cut.Find("[data-slot='pagination-link']");
        Assert.Equal("Перейти на следующую страницу", link.GetAttribute("aria-label"));
        Assert.Contains("Далее", link.TextContent);
    }

    [Fact]
    public void Carousel_RendersRussianRegionAndSlideLabels()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<Carousel>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<CarouselContent>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<CarouselItem>(0);
                content.AddAttribute(1, "ChildContent", (RenderFragment)(item => item.AddContent(0, "Slide")));
                content.CloseComponent();
            }));
            builder.CloseComponent();

            builder.OpenComponent<CarouselNext>(10);
            builder.CloseComponent();
        }));

        Assert.Equal("карусель", cut.Find("[data-slot='carousel']").GetAttribute("aria-roledescription"));
        Assert.Equal("слайд", cut.Find("[data-slot='carousel-item']").GetAttribute("aria-roledescription"));
        Assert.Equal("Следующий слайд", cut.Find("[data-slot='carousel-next'] span.sr-only").TextContent.Trim());
    }

    [Fact]
    public void CodeBlockCopyButton_RendersTheRussianCopyLabel()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<CodeBlockCopyButton>(parameters => parameters.Add(p => p.Value, "dotnet build"));

        Assert.Equal("Копировать", cut.Find("[data-slot='code-block-copy-button']").GetAttribute("aria-label"));
    }

    [Fact]
    public void QuestionnaireProgress_RendersTheRussianQuestionCounter()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<Questionnaire>(parameters => parameters
            .Add(p => p.DefaultItem, "one")
            .Add(p => p.Items, new QuestionnaireItemDefinition[]
            {
                new() { Name = "one" },
                new() { Name = "two" },
            })
            .AddChildContent<QuestionnaireProgress>());

        var progress = cut.Find("[data-slot='questionnaire-progress']");
        Assert.Equal("Прогресс опроса", progress.GetAttribute("aria-label"));
        Assert.Equal("Вопрос 1 из 2", progress.TextContent.Trim());
    }

    [Fact]
    public void QuestionnaireNavigation_RendersRussianDefaultLabels()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var next = Render<QuestionnaireNext>();
        var skip = Render<QuestionnaireSkip>();
        var submit = Render<QuestionnaireSubmit>();

        Assert.Contains("Далее", next.Markup);
        Assert.Contains("Пропустить", skip.Markup);
        Assert.Contains("Отправить", submit.Markup);
    }

    [Fact]
    public void MessageScrollerButton_RendersTheRussianScrollLabel()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<MessageScrollerButton>();

        Assert.Equal("Прокрутить в конец", cut.Find("span.sr-only").TextContent.Trim());
    }

    [Fact]
    public void SidebarTrigger_RendersTheRussianToggleLabel()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<SidebarTrigger>();

        Assert.Equal("Переключить боковую панель", cut.Find("span.sr-only").TextContent.Trim());
    }

    [Fact]
    public void Alert_RendersTheRussianDismissLabel()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Dismissible, true)
            .AddChildContent("Body"));

        Assert.Equal("Закрыть", cut.Find("[data-slot='alert-dismiss']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Spinner_RendersTheRussianLoadingLabel()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<Spinner>();

        Assert.Equal("Загрузка", cut.Find("[data-slot='spinner']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Breadcrumb_RendersTheRussianNavigationLabel()
    {
        ShadcnLocalizer.Culture = new CultureInfo("ru");

        var cut = Render<Breadcrumb>();

        Assert.Equal("навигационная цепочка", cut.Find("[data-slot='breadcrumb']").GetAttribute("aria-label"));
    }
}
