using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="LiveRegion"/> contract: the always-mounted ARIA attributes, the politeness /
/// relevance mapping, the derived and overridden role, the visual modes, the imperative announcement
/// API, auto-clearing and disposal.
/// </summary>
public class LiveRegionTests : BunitContext
{
    [Fact]
    public void LiveRegion_RendersThePoliteStatusDefaults()
    {
        var region = RenderLiveRegion();

        var root = region.Find("[data-slot='live-region']");
        Assert.Equal("polite", root.GetAttribute("aria-live"));
        Assert.Equal("status", root.GetAttribute("role"));
        Assert.Equal("false", root.GetAttribute("aria-atomic"));
        Assert.Equal("additions text", root.GetAttribute("aria-relevant"));
        Assert.Contains("sr-only", root.GetAttribute("class"));
        Assert.Null(root.GetAttribute("aria-label"));
        Assert.Equal(string.Empty, root.TextContent);
    }

    [Fact]
    public void LiveRegion_AssertiveUsesTheAlertRole()
    {
        var region = RenderLiveRegion(parameters => parameters.Add(p => p.Politeness, LiveRegionPoliteness.Assertive));

        var root = region.Find("[data-slot='live-region']");
        Assert.Equal("assertive", root.GetAttribute("aria-live"));
        Assert.Equal("alert", root.GetAttribute("role"));
    }

    [Fact]
    public void LiveRegion_OffStaysMountedWithoutARole()
    {
        var region = RenderLiveRegion(parameters => parameters.Add(p => p.Politeness, LiveRegionPoliteness.Off));

        var root = region.Find("[data-slot='live-region']");
        Assert.Equal("off", root.GetAttribute("aria-live"));
        Assert.Null(root.GetAttribute("role"));
        Assert.NotNull(root.GetAttribute("aria-atomic"));
        Assert.NotNull(root.GetAttribute("aria-relevant"));
    }

    [Theory]
    [InlineData(LiveRegionRelevant.AdditionsText, "additions text")]
    [InlineData(LiveRegionRelevant.Additions, "additions")]
    [InlineData(LiveRegionRelevant.Text, "text")]
    [InlineData(LiveRegionRelevant.All, "all")]
    public void LiveRegion_MapsTheRelevantTokens(LiveRegionRelevant relevant, string expected)
    {
        var region = RenderLiveRegion(parameters => parameters.Add(p => p.Relevant, relevant));

        Assert.Equal(expected, region.Find("[data-slot='live-region']").GetAttribute("aria-relevant"));
    }

    [Fact]
    public void LiveRegion_AtomicRendersTheAriaAtomicFlag()
    {
        var region = RenderLiveRegion(parameters => parameters.Add(p => p.Atomic, true));

        Assert.Equal("true", region.Find("[data-slot='live-region']").GetAttribute("aria-atomic"));
    }

    [Fact]
    public void LiveRegion_RoleOverrideWinsOverPoliteness()
    {
        var region = RenderLiveRegion(parameters => parameters
            .Add(p => p.Politeness, LiveRegionPoliteness.Assertive)
            .Add(p => p.Role, "log"));

        var root = region.Find("[data-slot='live-region']");
        Assert.Equal("log", root.GetAttribute("role"));
        Assert.Equal("assertive", root.GetAttribute("aria-live"));
    }

    [Fact]
    public void LiveRegion_VisibleDropsTheScreenReaderOnlyClass()
    {
        var visible = RenderLiveRegion(parameters => parameters.Add(p => p.Visible, true));

        Assert.Null(visible.Find("[data-slot='live-region']").GetAttribute("class"));
    }

    [Fact]
    public void LiveRegion_MergeClassKeepsTheConsumerClassWhenVisible()
    {
        var region = RenderLiveRegion(parameters => parameters
            .Add(p => p.Visible, true)
            .Add(p => p.Class, "rounded border p-2"));

        Assert.Equal("rounded border p-2", region.Find("[data-slot='live-region']").GetAttribute("class"));
    }

    [Fact]
    public void LiveRegion_RendersTheMessageParameter()
    {
        var region = RenderLiveRegion(parameters => parameters.Add(p => p.Message, "Saved successfully"));

        Assert.Equal("Saved successfully", region.Find("[data-slot='live-region']").TextContent);
        Assert.Equal("Saved successfully", region.Instance.CurrentMessage);
    }

    [Fact]
    public void LiveRegion_MessageParameterChangeUpdatesTheRegion()
    {
        var region = RenderLiveRegion(parameters => parameters.Add(p => p.Message, "First"));

        region.Render(parameters => parameters.Add(p => p.Message, "Second"));

        Assert.Equal("Second", region.Find("[data-slot='live-region']").TextContent);
        Assert.Equal("Second", region.Instance.CurrentMessage);
    }

    [Fact]
    public void LiveRegion_AnnounceUpdatesTheText()
    {
        var region = RenderLiveRegion();

        region.InvokeAsync(() => region.Instance.Announce("Item moved"));

        Assert.Equal("Item moved", region.Find("[data-slot='live-region']").TextContent);
        Assert.Equal("Item moved", region.Instance.CurrentMessage);
    }

    [Fact]
    public async Task LiveRegion_AnnounceAsyncUpdatesTheText()
    {
        var region = RenderLiveRegion();

        await region.Instance.AnnounceAsync("Async announcement");

        Assert.Equal("Async announcement", region.Find("[data-slot='live-region']").TextContent);
    }

    [Fact]
    public async Task LiveRegion_RepeatedIdenticalMessageStillRenders()
    {
        var region = RenderLiveRegion();

        await region.InvokeAsync(() => region.Instance.Announce("Saved"));
        await region.InvokeAsync(() => region.Instance.Announce("Saved"));

        Assert.Equal("Saved", region.Find("[data-slot='live-region']").TextContent);
        Assert.Equal("Saved", region.Instance.CurrentMessage);
    }

    [Fact]
    public void LiveRegion_EmptyMessageClearsTheRegion()
    {
        var region = RenderLiveRegion(parameters => parameters.Add(p => p.Message, "Temporary"));

        region.Render(parameters => parameters.Add(p => p.Message, string.Empty));

        Assert.Equal(string.Empty, region.Find("[data-slot='live-region']").TextContent);
        Assert.Null(region.Instance.CurrentMessage);
    }

    [Fact]
    public void LiveRegion_ClearAfterEmptiesTheText()
    {
        var region = RenderLiveRegion(parameters => parameters
            .Add(p => p.Message, "Saved")
            .Add(p => p.ClearAfter, TimeSpan.FromMilliseconds(40)));

        Assert.True(region.Instance.HasScheduledClear);

        region.WaitForAssertion(
            () => Assert.Equal(string.Empty, region.Find("[data-slot='live-region']").TextContent),
            TimeSpan.FromSeconds(3));
        Assert.Null(region.Instance.CurrentMessage);
        Assert.False(region.Instance.HasScheduledClear);
    }

    [Fact]
    public void LiveRegion_NonPositiveClearAfterDoesNotScheduleATimer()
    {
        var region = RenderLiveRegion(parameters => parameters
            .Add(p => p.Message, "Sticky")
            .Add(p => p.ClearAfter, TimeSpan.Zero));

        Assert.False(region.Instance.HasScheduledClear);
        Assert.Equal("Sticky", region.Find("[data-slot='live-region']").TextContent);
    }

    [Fact]
    public async Task LiveRegion_DisposeStopsThePendingClear()
    {
        var region = RenderLiveRegion(parameters => parameters
            .Add(p => p.Message, "Bye")
            .Add(p => p.ClearAfter, TimeSpan.FromMilliseconds(40)));

        Assert.True(region.Instance.HasScheduledClear);

        region.Instance.Dispose();

        Assert.False(region.Instance.HasScheduledClear);
        await Task.Delay(120, Xunit.TestContext.Current.CancellationToken);
        Assert.False(region.Instance.HasScheduledClear);
    }

    [Fact]
    public void LiveRegion_WorksInsideAnEditFormWithoutAValueExpression()
    {
        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.Model, new TestModel())
            .Add(p => p.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<LiveRegion>(0);
                builder.AddAttribute(1, nameof(LiveRegion.Message), "Validation summary");
                builder.AddAttribute(2, nameof(LiveRegion.Politeness), LiveRegionPoliteness.Assertive);
                builder.CloseComponent();
            })));

        var root = cut.Find("[data-slot='live-region']");
        Assert.Equal("Validation summary", root.TextContent);
        Assert.Equal("alert", root.GetAttribute("role"));
        Assert.Null(root.GetAttribute("aria-invalid"));
    }

    [Fact]
    public void LiveRegion_ExposesTheAccessibleNameAndStaysMounted()
    {
        var region = RenderLiveRegion(parameters => parameters
            .Add(p => p.AriaLabel, "Notifications")
            .Add(p => p.Politeness, LiveRegionPoliteness.Off));

        var root = region.Find("[data-slot='live-region']");
        Assert.Equal("Notifications", root.GetAttribute("aria-label"));
        Assert.Single(region.FindAll("[data-slot='live-region']"));
        Assert.NotNull(root.GetAttribute("aria-live"));
    }

    [Fact]
    public void LiveRegion_RendersChildContentBeforeTheAnnouncedText()
    {
        var region = RenderLiveRegion(
            parameters => parameters.Add(p => p.Message, "Done"),
            builder => builder.AddMarkupContent(0, "<span data-slot='icon' aria-hidden='true'>✓</span>"));

        var root = region.Find("[data-slot='live-region']");
        Assert.Equal("✓Done", root.TextContent.Trim());
        Assert.NotNull(root.QuerySelector("[data-slot='icon']"));
    }

    private IRenderedComponent<LiveRegion> RenderLiveRegion(
        Action<ComponentParameterCollectionBuilder<LiveRegion>>? configure = null,
        Microsoft.AspNetCore.Components.RenderFragment? child = null) =>
        Render<LiveRegion>(parameters =>
        {
            if (child is not null)
            {
                parameters.Add(p => p.ChildContent, child);
            }

            configure?.Invoke(parameters);
        });

    private sealed class TestModel
    {
        public string Name { get; set; } = string.Empty;
    }
}
