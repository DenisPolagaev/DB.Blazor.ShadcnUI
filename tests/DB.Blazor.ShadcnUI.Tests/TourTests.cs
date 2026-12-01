using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Tour"/> contract: the card/overlay/arrow markup, step navigation, completion
/// and skip events, progress and custom labels, placements, keyboard shortcuts, missing targets,
/// custom content, the clamp on a controlled index and the JS bind/unbind lifecycle.
/// </summary>
public class TourTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-tour.js";

    public TourTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private static IReadOnlyList<TourStep> TwoSteps() =>
    [
        new TourStep
        {
            Id = "save",
            TargetSelector = "#save",
            Title = "Save your work",
            Description = "The save button commits the draft.",
            Placement = TourPlacement.Bottom,
        },
        new TourStep
        {
            Id = "search",
            TargetId = "search",
            Title = "Find anything",
            Description = "Search by name or owner.",
            Placement = TourPlacement.Top,
        },
    ];

    private IRenderedComponent<Tour> RenderTour(
        bool open = true,
        IReadOnlyList<TourStep>? steps = null,
        Action<ComponentParameterCollectionBuilder<Tour>>? configure = null) =>
        Render<Tour>(parameters =>
        {
            parameters.Add(tour => tour.Open, open);
            parameters.Add(tour => tour.Steps, steps ?? TwoSteps());
            configure?.Invoke(parameters);
        });

    [Fact]
    public void Tour_RendersTheOverlayCardArrowAndFirstStep()
    {
        var cut = RenderTour(configure: parameters => parameters
            .Add(tour => tour.AriaLabel, "Editor tour")
            .Add(tour => tour.Placement, TourPlacement.Bottom));

        var root = cut.Find("[data-slot='tour']");
        Assert.Equal("Editor tour", root.GetAttribute("aria-label"));
        Assert.Equal("0", root.GetAttribute("data-current-step"));

        var card = cut.Find("[data-slot='tour-card']");
        Assert.Equal("dialog", card.GetAttribute("role"));
        Assert.Equal("true", card.GetAttribute("aria-modal"));
        Assert.Equal("bottom", card.GetAttribute("data-placement"));
        Assert.Contains("position: fixed", card.GetAttribute("style"));
        Assert.NotNull(cut.Find("[data-slot='tour-arrow']"));
        Assert.NotNull(cut.Find("[data-slot='tour-overlay']"));

        Assert.Equal("Save your work", cut.Find("[data-slot='tour-title']").TextContent.Trim());
        Assert.Equal("The save button commits the draft.", cut.Find("[data-slot='tour-description']").TextContent.Trim());
        Assert.Equal("Step 1 of 2", cut.Find("[data-slot='tour-progress']").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll("[data-slot='tour-close']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='tour-next']"));
        Assert.Empty(cut.FindAll("[data-slot='tour-previous']"));
    }

    [Fact]
    public void Tour_NavigatesForwardAndBackwardAndRaisesStepChanged()
    {
        TourStep? changed = null;
        var cut = RenderTour(configure: parameters => parameters
            .Add(tour => tour.StepChanged, step => changed = step));

        cut.Find("[data-slot='tour-next']").Click();

        Assert.Equal("Find anything", cut.Find("[data-slot='tour-title']").TextContent.Trim());
        Assert.Equal("Step 2 of 2", cut.Find("[data-slot='tour-progress']").TextContent.Trim());
        Assert.Equal("1", cut.Find("[data-slot='tour']").GetAttribute("data-current-step"));
        Assert.NotNull(changed);
        Assert.Equal("search", changed!.Id);

        cut.Find("[data-slot='tour-previous']").Click();

        Assert.Equal("Save your work", cut.Find("[data-slot='tour-title']").TextContent.Trim());
        Assert.Equal("save", cut.Find("[data-slot='tour-card']").GetAttribute("data-step-id"));
    }

    [Fact]
    public void Tour_CompletesOnTheLastNextAndCloses()
    {
        var completed = 0;
        var skipped = 0;
        var cut = RenderTour(configure: parameters => parameters
            .Add(tour => tour.Completed, () => completed++)
            .Add(tour => tour.Skipped, () => skipped++));

        cut.Find("[data-slot='tour-next']").Click();
        cut.Find("[data-slot='tour-next']").Click();

        Assert.Equal(1, completed);
        Assert.Equal(0, skipped);
        Assert.Empty(cut.FindAll("[data-slot='tour']"));
    }

    [Fact]
    public void Tour_SkipsFromTheSkipButtonAndTheCloseButton()
    {
        var skipped = 0;
        var completed = 0;
        var cut = RenderTour(configure: parameters => parameters
            .Add(tour => tour.Skipped, () => skipped++)
            .Add(tour => tour.Completed, () => completed++));

        cut.Find("[data-slot='tour-skip']").Click();

        Assert.Equal(1, skipped);
        Assert.Equal(0, completed);
        Assert.Empty(cut.FindAll("[data-slot='tour']"));

        var second = RenderTour(configure: parameters => parameters
            .Add(tour => tour.Skipped, () => skipped++));

        second.Find("[data-slot='tour-close']").Click();
        Assert.Equal(2, skipped);
    }

    [Fact]
    public async Task Tour_HandlesArrowAndEscapeShortcuts()
    {
        var skipped = 0;
        var cut = RenderTour(configure: parameters => parameters
            .Add(tour => tour.Skipped, () => skipped++));

        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("ArrowRight"));
        Assert.Equal("Find anything", cut.Find("[data-slot='tour-title']").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("ArrowLeft"));
        Assert.Equal("Save your work", cut.Find("[data-slot='tour-title']").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("Escape"));
        Assert.Equal(1, skipped);
        Assert.Empty(cut.FindAll("[data-slot='tour']"));
    }

    [Fact]
    public void Tour_UsesTheStepPlacementAndTheTourFallback()
    {
        var cut = RenderTour(steps:
        [
            new TourStep
            {
                TargetSelector = "#one",
                Title = "One",
                Placement = TourPlacement.Left,
            },
            new TourStep
            {
                TargetSelector = "#two",
                Title = "Two",
            },
        ], configure: parameters => parameters.Add(tour => tour.Placement, TourPlacement.Right));

        Assert.Equal("left", cut.Find("[data-slot='tour-card']").GetAttribute("data-placement"));

        cut.Find("[data-slot='tour-next']").Click();
        Assert.Equal("right", cut.Find("[data-slot='tour-card']").GetAttribute("data-placement"));
    }

    [Fact]
    public void Tour_HidesProgressAndCustomizesTheButtonLabels()
    {
        var cut = RenderTour(configure: parameters => parameters
            .Add(tour => tour.ShowProgress, false)
            .Add(tour => tour.NextText, "Continue")
            .Add(tour => tour.PreviousText, "Back")
            .Add(tour => tour.SkipText, "Later")
            .Add(tour => tour.DoneText, "Publish"));

        Assert.Empty(cut.FindAll("[data-slot='tour-progress']"));
        Assert.Equal("Continue", cut.Find("[data-slot='tour-next']").TextContent.Trim());
        Assert.Equal("Later", cut.Find("[data-slot='tour-skip']").TextContent.Trim());

        cut.Find("[data-slot='tour-next']").Click();
        Assert.Equal("Publish", cut.Find("[data-slot='tour-next']").TextContent.Trim());
        Assert.Equal("Back", cut.Find("[data-slot='tour-previous']").TextContent.Trim());
    }

    [Fact]
    public async Task Tour_ExposesAMissingTarget()
    {
        var cut = RenderTour();

        Assert.Null(cut.Find("[data-slot='tour']").GetAttribute("data-target-missing"));

        await cut.InvokeAsync(() => cut.Instance.OnTargetMissingAsync("#missing"));

        Assert.Equal("true", cut.Find("[data-slot='tour']").GetAttribute("data-target-missing"));
        Assert.Equal("#missing", cut.Instance.MissingSelector);
    }

    [Fact]
    public void Tour_CanHideTheOverlay()
    {
        var cut = RenderTour(configure: parameters => parameters.Add(tour => tour.ShowOverlay, false));

        Assert.Empty(cut.FindAll("[data-slot='tour-overlay']"));
        Assert.NotEmpty(cut.FindAll("[data-slot='tour-card']"));
    }

    [Fact]
    public void Tour_RendersCustomStepContent()
    {
        var cut = RenderTour(steps:
        [
            new TourStep
            {
                TargetSelector = "#custom",
                Title = "Custom",
                Content = builder => builder.AddMarkupContent(0, "<ul class='custom-tour-list'><li>One</li><li>Two</li></ul>"),
            },
        ]);

        Assert.Equal(2, cut.FindAll(".custom-tour-list li").Count);
        Assert.Empty(cut.FindAll("[data-slot='tour-description']"));
    }

    [Fact]
    public void Tour_EmptyStepsRendersNothing()
    {
        var cut = RenderTour(steps: []);

        Assert.Empty(cut.FindAll("[data-slot='tour']"));
        Assert.Empty(cut.FindAll("[data-slot='tour-card']"));
    }

    [Fact]
    public void Tour_ClampsAnOutOfRangeStepIndex()
    {
        var cut = RenderTour(configure: parameters => parameters.Add(tour => tour.StepIndex, 9));

        Assert.Equal("Find anything", cut.Find("[data-slot='tour-title']").TextContent.Trim());
        Assert.Equal(1, cut.Instance.CurrentIndex);
    }

    [Fact]
    public void Tour_NotDismissibleHidesTheCloseAndSkipButtons()
    {
        var cut = RenderTour(configure: parameters => parameters.Add(tour => tour.Dismissible, false));

        Assert.Empty(cut.FindAll("[data-slot='tour-close']"));
        Assert.Empty(cut.FindAll("[data-slot='tour-skip']"));
    }

    [Fact]
    public void Tour_ForwardsClassAndAdditionalAttributes()
    {
        var cut = RenderTour(configure: parameters => parameters
            .Add(tour => tour.Class, "max-w-md")
            .AddUnmatched("data-testid", "onboarding"));

        Assert.Contains("max-w-md", cut.Find("[data-slot='tour']").ClassName);
        Assert.Equal("onboarding", cut.Find("[data-slot='tour']").GetAttribute("data-testid"));
    }

    [Fact]
    public void Tour_BindsTheModuleWithTheStepOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindTour");
        module.SetupVoid("unbindTour");

        var cut = RenderTour(configure: parameters => parameters
            .Add(tour => tour.StepIndex, 1));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindTour"]));

        var bind = Assert.Single(module.Invocations["bindTour"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<Tour>>(bind.Arguments[2]);

        var options = bind.Arguments[3]!;
        var type = options.GetType();
        Assert.Equal(1, type.GetProperty("index")!.GetValue(options));
        Assert.True((bool)type.GetProperty("dismissible")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("overlay")!.GetValue(options)!);

        var steps = Assert.IsAssignableFrom<Array>(type.GetProperty("steps")!.GetValue(options));
        Assert.Equal(2, steps.Length);
        var first = steps.GetValue(0)!;
        Assert.Equal("#save", first.GetType().GetProperty("selector")!.GetValue(first));
        Assert.Equal("bottom", first.GetType().GetProperty("placement")!.GetValue(first));
    }

    [Fact]
    public async Task Tour_UnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindTour");
        module.SetupVoid("unbindTour");

        var cut = RenderTour();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindTour"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindTour"]);
    }

    [Fact]
    public void Tour_DocsPageCompilesAndRenders()
    {
        var cut = Render<P1TourDocs>(parameters => parameters.Add(docs => docs.Slug, "tour"));

        Assert.Equal("Tour", cut.Find("h1").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll("#tour-basic-save"));
        Assert.NotEmpty(cut.FindAll("#tour-preview-save"));
    }
}
