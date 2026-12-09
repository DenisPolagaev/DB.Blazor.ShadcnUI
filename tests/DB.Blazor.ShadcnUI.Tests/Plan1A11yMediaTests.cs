using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Plan 1 accessibility additions: the <c>AriaLabel</c>/<c>Role</c> parameters of the
/// display components, the labelled Carousel/Resizable/Calendar regions and the MediaPlayer
/// <c>Muted</c>/<c>Volume</c>/<c>ShowControls</c>/<c>ShowTime</c> surface.
/// </summary>
public class Plan1A11yMediaTests : BunitContext
{
    public Plan1A11yMediaTests()
    {
        // Components import their JS modules in OnAfterRender; loose mode keeps the markup tests
        // deterministic without a browser.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Breadcrumb_DefaultsToANamedNavigationLandmark()
    {
        var cut = Render<Breadcrumb>(parameters => parameters.AddChildContent("Home"));

        var nav = cut.Find("nav[data-slot='breadcrumb']");
        Assert.Equal("navigation", nav.GetAttribute("role"));
        Assert.Equal("breadcrumb", nav.GetAttribute("aria-label"));
    }

    [Fact]
    public void Breadcrumb_AriaLabelAndRoleAreOverridable()
    {
        var cut = Render<Breadcrumb>(parameters => parameters
            .Add(p => p.AriaLabel, "You are here")
            .Add(p => p.Role, "region")
            .AddChildContent("Home"));

        var nav = cut.Find("nav[data-slot='breadcrumb']");
        Assert.Equal("region", nav.GetAttribute("role"));
        Assert.Equal("You are here", nav.GetAttribute("aria-label"));
    }

    [Fact]
    public void Pagination_DefaultsToANamedNavigationLandmark()
    {
        var cut = Render<Pagination>(parameters => parameters.AddChildContent("1 2 3"));

        var nav = cut.Find("nav[data-slot='pagination']");
        Assert.Equal("navigation", nav.GetAttribute("role"));
        Assert.Equal("pagination", nav.GetAttribute("aria-label"));
    }

    [Fact]
    public void Pagination_AriaLabelAndRoleAreOverridable()
    {
        var cut = Render<Pagination>(parameters => parameters
            .Add(p => p.AriaLabel, "Search results pages")
            .Add(p => p.Role, "region")
            .AddChildContent("1 2 3"));

        var nav = cut.Find("nav[data-slot='pagination']");
        Assert.Equal("region", nav.GetAttribute("role"));
        Assert.Equal("Search results pages", nav.GetAttribute("aria-label"));
    }

    [Fact]
    public void Spinner_DefaultsToAStatusWithALoadingLabel()
    {
        var cut = Render<Spinner>();

        var svg = cut.Find("svg[data-slot='spinner']");
        Assert.Equal("status", svg.GetAttribute("role"));
        Assert.Equal("Loading", svg.GetAttribute("aria-label"));
    }

    [Fact]
    public void Spinner_AriaLabelAndRoleAreOverridable()
    {
        var cut = Render<Spinner>(parameters => parameters
            .Add(p => p.AriaLabel, "Saving")
            .Add(p => p.Role, "progressbar"));

        var svg = cut.Find("svg[data-slot='spinner']");
        Assert.Equal("progressbar", svg.GetAttribute("role"));
        Assert.Equal("Saving", svg.GetAttribute("aria-label"));
    }

    [Fact]
    public void Progress_AddsADefaultLabelAndKeepsTheValueContract()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Value, 40d)
            .Add(p => p.Max, 200d));

        var root = cut.Find("[data-slot='progress']");
        Assert.Equal("Progress", root.GetAttribute("aria-label"));
        Assert.Equal("0", root.GetAttribute("aria-valuemin"));
        Assert.Equal("200", root.GetAttribute("aria-valuemax"));
        Assert.Equal("40", root.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Progress_AriaLabelIsOverridable()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.AriaLabel, "Upload progress")
            .Add(p => p.Value, 25d));

        Assert.Equal("Upload progress", cut.Find("[data-slot='progress']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Alert_KeepsTheAlertRoleAndAcceptsALabelAndRoleOverride()
    {
        var plain = Render<Alert>(parameters => parameters.AddChildContent("Heads up"));
        var alert = plain.Find("[data-slot='alert']");
        Assert.Equal("alert", alert.GetAttribute("role"));
        Assert.Null(alert.GetAttribute("aria-label"));

        var status = Render<Alert>(parameters => parameters
            .Add(p => p.Variant, AlertVariant.Default)
            .Add(p => p.Role, "status")
            .Add(p => p.AriaLabel, "Saved")
            .AddChildContent("Saved"));
        var statusAlert = status.Find("[data-slot='alert']");
        Assert.Equal("status", statusAlert.GetAttribute("role"));
        Assert.Equal("Saved", statusAlert.GetAttribute("aria-label"));
    }

    [Fact]
    public void Alert_DismissibleBannerKeepsItsDismissBehaviour()
    {
        var dismissed = false;
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Variant, AlertVariant.Banner)
            .Add(p => p.Dismissible, true)
            .Add(p => p.OnDismiss, () => dismissed = true)
            .AddChildContent("Update available"));

        cut.Find("button[data-slot='alert-dismiss']").Click();

        Assert.True(dismissed);
        Assert.Empty(cut.FindAll("[data-slot='alert']"));
    }

    [Fact]
    public void Carousel_LabelsTheRootRegionAndTheArrowControls()
    {
        var cut = Render<Carousel>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Featured products");
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<CarouselPrevious>(0);
                builder.AddAttribute(1, nameof(CarouselPrevious.AriaLabel), "Previous featured product");
                builder.CloseComponent();

                builder.OpenComponent<CarouselNext>(2);
                builder.AddAttribute(3, nameof(CarouselNext.AriaLabel), "Next featured product");
                builder.CloseComponent();
            });
        });

        var root = cut.Find("[data-slot='carousel']");
        Assert.Equal("region", root.GetAttribute("role"));
        Assert.Equal("Featured products", root.GetAttribute("aria-label"));
        Assert.Equal("Previous featured product",
            cut.Find("button[data-slot='carousel-previous']").GetAttribute("aria-label"));
        Assert.Equal("Next featured product",
            cut.Find("button[data-slot='carousel-next']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Resizable_GroupAndSeparatorExposeTheirAriaContract()
    {
        var cut = RenderResizable(parameters => parameters.Add(p => p.AriaLabel, "Editor layout"));

        var group = cut.Find("div[data-slot='resizable-panel-group']");
        Assert.Equal("group", group.GetAttribute("role"));
        Assert.Equal("Editor layout", group.GetAttribute("aria-label"));
        Assert.Equal("horizontal", group.GetAttribute("aria-orientation"));

        var handle = cut.Find("div[data-slot='resizable-handle']");
        Assert.Equal("separator", handle.GetAttribute("role"));
        Assert.Equal("vertical", handle.GetAttribute("aria-orientation"));
        Assert.Equal("Resize 1", handle.GetAttribute("aria-label"));
        Assert.Equal("0", handle.GetAttribute("tabindex"));
    }

    [Fact]
    public void Resizable_SeparatorLabelIsOverridable()
    {
        var cut = RenderResizable(handleAriaLabel: "Resize the editor and preview");

        var handle = cut.Find("div[data-slot='resizable-handle']");
        Assert.Equal("Resize the editor and preview", handle.GetAttribute("aria-label"));
    }

    [Fact]
    public void Resizable_KeyboardStillMovesTheSeparator()
    {
        var cut = RenderResizable();

        var handle = cut.Find("div[data-slot='resizable-handle']");
        Assert.Equal("50", handle.GetAttribute("aria-valuenow"));

        handle.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        handle = cut.Find("div[data-slot='resizable-handle']");
        Assert.Equal("51", handle.GetAttribute("aria-valuenow"));
        Assert.Contains("flex-grow: 51", cut.FindAll("div[data-slot='resizable-panel']")[0].GetAttribute("style"));
    }

    [Fact]
    public void ScrollArea_ViewportIsANamedRegionAndBothPartsAreOverridable()
    {
        var cut = Render<ScrollArea>(parameters => parameters.AddChildContent("Scrollable body"));

        var viewport = cut.Find("[data-slot='scroll-area-viewport']");
        Assert.Equal("region", viewport.GetAttribute("role"));
        Assert.Equal("Scroll area", viewport.GetAttribute("aria-label"));

        var custom = Render<ScrollArea>(parameters => parameters
            .Add(p => p.AriaLabel, "Message history")
            .Add(p => p.Role, "log")
            .AddChildContent("Messages"));

        var customViewport = custom.Find("[data-slot='scroll-area-viewport']");
        Assert.Equal("log", customViewport.GetAttribute("role"));
        Assert.Equal("Message history", customViewport.GetAttribute("aria-label"));
    }

    [Fact]
    public void Sidebar_IsANamedNavigationLandmark()
    {
        var cut = Render<Sidebar>(parameters => parameters.AddChildContent("Sidebar body"));

        var inner = cut.Find("[data-sidebar='sidebar']");
        Assert.Equal("navigation", inner.GetAttribute("role"));
        Assert.Equal("Sidebar", inner.GetAttribute("aria-label"));

        var custom = Render<Sidebar>(parameters => parameters
            .Add(p => p.AriaLabel, "Project navigation")
            .Add(p => p.Role, "complementary")
            .AddChildContent("Sidebar body"));

        var customInner = custom.Find("[data-sidebar='sidebar']");
        Assert.Equal("complementary", customInner.GetAttribute("role"));
        Assert.Equal("Project navigation", customInner.GetAttribute("aria-label"));
    }

    [Fact]
    public void Stepper_LabelsTheListAndTheStepTriggers()
    {
        var cut = Render<Stepper>(parameters => parameters
            .Add(p => p.AriaLabel, "Checkout steps")
            .Add(p => p.StepCount, 2)
            .AddChildContent(builder =>
            {
                Step(builder, 0, 0, "Address");
                Step(builder, 10, 1, "Payment", ariaLabel: "Payment step");
            }));

        var list = cut.Find("[data-slot='stepper']");
        Assert.Equal("tablist", list.GetAttribute("role"));
        Assert.Equal("Checkout steps", list.GetAttribute("aria-label"));

        var triggers = cut.FindAll("button[data-slot='stepper-trigger']");
        Assert.EndsWith("Address", triggers[0].TextContent.Trim());
        Assert.Null(triggers[0].GetAttribute("aria-label"));
        Assert.Equal("Payment step", triggers[1].GetAttribute("aria-label"));
    }

    [Fact]
    public void Calendar_GridCarriesTheDefaultRoleAndTheOptionalLabel()
    {
        var cut = Render<Calendar>(parameters => parameters.Add(p => p.AriaLabel, "Appointment day"));

        var grid = cut.Find("table[role='grid']");
        Assert.Equal("grid", grid.GetAttribute("role"));
        Assert.Equal("Appointment day", grid.GetAttribute("aria-label"));
        Assert.NotEmpty(cut.FindAll("td[role='gridcell']"));
    }

    [Fact]
    public void Calendar_RoleIsOverridable()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(p => p.Role, "application")
            .Add(p => p.AriaLabel, "Scheduling calendar"));

        var table = cut.Find("table[role='application']");
        Assert.Equal("Scheduling calendar", table.GetAttribute("aria-label"));
        Assert.NotEmpty(cut.FindAll("td[role='gridcell']"));
    }

    [Fact]
    public void MediaPlayer_DefaultFlagsKeepTheControlsAndWriteTheVolume()
    {
        var cut = RenderPlayer();

        Assert.NotNull(cut.Find("[data-slot='media-player-controls']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-current-time']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-duration']"));

        var audio = cut.Find("[data-slot='media-player-audio']");
        Assert.Null(audio.GetAttribute("muted"));
        Assert.Equal("1", audio.GetAttribute("volume"));
    }

    [Fact]
    public void MediaPlayer_MutedAndVolumeReachTheElement()
    {
        var cut = RenderPlayer(parameters => parameters
            .Add(p => p.Muted, true)
            .Add(p => p.Volume, 0.5d));

        var audio = cut.Find("[data-slot='media-player-audio']");
        Assert.Equal("true", audio.GetAttribute("muted"));
        Assert.Equal("0.5", audio.GetAttribute("volume"));

        // The custom mute button reflects the internal state and toggles the element attribute.
        cut.Find("[data-slot='media-player-mute']").Click();

        cut.WaitForAssertion(() =>
        {
            audio = cut.Find("[data-slot='media-player-audio']");
            Assert.Null(audio.GetAttribute("muted"));
        });
    }

    [Fact]
    public void MediaPlayer_ParameterChangesAreReflectedAfterTheFirstRender()
    {
        var cut = RenderPlayer();

        cut.Render(parameters =>
        {
            parameters.Add(p => p.Src, "https://example.test/tone.wav");
            parameters.Add(p => p.Muted, true);
            parameters.Add(p => p.Volume, 0.25d);
        });

        var audio = cut.Find("[data-slot='media-player-audio']");
        Assert.Equal("true", audio.GetAttribute("muted"));
        Assert.Equal("0.25", audio.GetAttribute("volume"));
    }

    [Fact]
    public void MediaPlayer_ShowControlsFalseHidesTheCustomControls()
    {
        var cut = RenderPlayer(parameters => parameters.Add(p => p.ShowControls, false));

        Assert.Empty(cut.FindAll("[data-slot='media-player-controls']"));
        Assert.Empty(cut.FindAll("[data-slot='media-player-play']"));
        Assert.Empty(cut.FindAll("[data-slot='media-player-progress']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-audio']"));
    }

    [Fact]
    public void MediaPlayer_ShowTimeFalseHidesOnlyTheTimeLabels()
    {
        var cut = RenderPlayer(parameters => parameters.Add(p => p.ShowTime, false));

        Assert.Empty(cut.FindAll("[data-slot='media-player-current-time']"));
        Assert.Empty(cut.FindAll("[data-slot='media-player-duration']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-controls']"));
        Assert.NotNull(cut.Find("[data-slot='media-player-progress']"));
    }

    private IRenderedComponent<MediaPlayer> RenderPlayer(
        Action<ComponentParameterCollectionBuilder<MediaPlayer>>? configure = null)
    {
        return Render<MediaPlayer>(parameters =>
        {
            parameters.Add(p => p.Src, "https://example.test/tone.wav");
            configure?.Invoke(parameters);
        });
    }

    private IRenderedComponent<ResizablePanelGroup> RenderResizable(
        Action<ComponentParameterCollectionBuilder<ResizablePanelGroup>>? configure = null,
        string? handleAriaLabel = null)
    {
        return Render<ResizablePanelGroup>(parameters =>
        {
            configure?.Invoke(parameters);
            parameters.AddChildContent(builder =>
            {
                ResizablePanelNode(builder, 0, "One");
                builder.OpenComponent<ResizableHandle>(10);
                builder.AddAttribute(11, nameof(ResizableHandle.WithHandle), true);
                if (handleAriaLabel is not null)
                {
                    builder.AddAttribute(12, nameof(ResizableHandle.AriaLabel), handleAriaLabel);
                }

                builder.CloseComponent();
                ResizablePanelNode(builder, 20, "Two");
            });
        });
    }

    private static void ResizablePanelNode(RenderTreeBuilder builder, int sequence, string text)
    {
        builder.OpenComponent<ResizablePanel>(sequence);
        builder.AddAttribute(sequence + 1, nameof(ResizablePanel.DefaultSize), 50d);
        builder.AddAttribute(sequence + 2, nameof(ResizablePanel.MinSize), 10d);
        builder.AddAttribute(sequence + 3, nameof(ResizablePanel.ChildContent),
            (RenderFragment)(content => content.AddContent(0, text)));
        builder.CloseComponent();
    }

    private static void Step(
        RenderTreeBuilder builder,
        int sequence,
        int index,
        string title,
        string? ariaLabel = null)
    {
        builder.OpenComponent<StepperItem>(sequence);
        builder.AddAttribute(sequence + 1, nameof(StepperItem.Index), index);
        builder.AddAttribute(sequence + 2, nameof(StepperItem.Title), title);
        if (ariaLabel is not null)
        {
            builder.AddAttribute(sequence + 3, nameof(StepperItem.AriaLabel), ariaLabel);
        }

        builder.CloseComponent();
    }
}
