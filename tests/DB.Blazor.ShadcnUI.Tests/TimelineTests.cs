using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>Timeline</c> contract: the ordered-list markup, one item/marker/connector/content per
/// event, the semantic time element and ISO value, the five states, decorative connectors between
/// (but not after) items, the alternating and horizontal layouts, custom icons/content/templates,
/// the empty list and the pass-through attributes.
/// </summary>
public class TimelineTests : BunitContext
{
    private static readonly DateTimeOffset Noon =
        new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    public TimelineTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static TimelineItem Item(
        string id,
        string title,
        TimelineItemState state = TimelineItemState.Default,
        string? description = null,
        string? meta = null,
        RenderFragment? icon = null,
        RenderFragment? content = null) =>
        new(id, title, description, Noon.AddHours(-1), icon, state, meta, content);

    private static IReadOnlyList<TimelineItem> ThreeItems() =>
    [
        Item("planned", "Planned", TimelineItemState.Completed),
        Item("built", "Built", TimelineItemState.Active),
        Item("shipped", "Shipped", TimelineItemState.Default),
    ];

    private IRenderedComponent<Timeline> RenderTimeline(
        IReadOnlyList<TimelineItem>? items = null,
        Action<ComponentParameterCollectionBuilder<Timeline>>? configure = null) =>
        Render<Timeline>(parameters =>
        {
            parameters.Add(p => p.Items, items ?? ThreeItems());
            configure?.Invoke(parameters);
        });

    [Fact]
    public void Timeline_RendersAnOrderedListWithTheVerticalDefault()
    {
        var cut = RenderTimeline(configure: parameters => parameters.Add(p => p.AriaLabel, "Release history"));

        var root = cut.Find("[data-slot='timeline']");
        Assert.Equal("OL", root.TagName);
        Assert.Equal("list", root.GetAttribute("role"));
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.Equal("Release history", root.GetAttribute("aria-label"));
        Assert.Contains("cn-timeline", root.ClassName);
        Assert.Contains("flex-col", root.ClassName);
    }

    [Fact]
    public void Timeline_RendersOneItemPerEventWithItsStateAndId()
    {
        var cut = RenderTimeline();

        var items = cut.FindAll("[data-slot='timeline-item']");
        Assert.Equal(3, items.Count);
        Assert.Equal("planned", items[0].GetAttribute("data-id"));
        Assert.Equal("0", items[0].GetAttribute("data-index"));
        Assert.Equal("completed", items[0].GetAttribute("data-state"));
        Assert.Equal("active", items[1].GetAttribute("data-state"));
        Assert.Equal("step", items[1].GetAttribute("aria-current"));
        Assert.Null(items[0].GetAttribute("aria-current"));
        Assert.Equal(3, cut.FindAll("[data-slot='timeline-marker']").Count);
        Assert.Equal(3, cut.FindAll("[data-slot='timeline-content']").Count);
    }

    [Fact]
    public void Timeline_RendersTitleDescriptionMetaAndSemanticTime()
    {
        var cut = RenderTimeline(
        [
            new TimelineItem("release", "v0.2.0", "First public release", Noon,
                State: TimelineItemState.Completed, Meta: "by Denis"),
        ]);

        Assert.Equal("v0.2.0", cut.Find("[data-slot='timeline-title']").TextContent.Trim());
        Assert.Equal("First public release", cut.Find("[data-slot='timeline-description']").TextContent.Trim());
        Assert.Equal("by Denis", cut.Find("[data-slot='timeline-meta']").TextContent.Trim());

        var time = cut.Find("time[data-slot='timeline-time']");
        Assert.Equal(Noon.ToString("O"), time.GetAttribute("datetime"));
        Assert.False(string.IsNullOrWhiteSpace(time.TextContent));
    }

    [Theory]
    [InlineData(TimelineItemState.Default, "default")]
    [InlineData(TimelineItemState.Active, "active")]
    [InlineData(TimelineItemState.Completed, "completed")]
    [InlineData(TimelineItemState.Error, "error")]
    [InlineData(TimelineItemState.Muted, "muted")]
    public void Timeline_MapsEveryStateOntoDataState(TimelineItemState state, string expected)
    {
        var cut = RenderTimeline([Item("event", "Event", state)]);

        Assert.Equal(expected, cut.Find("[data-slot='timeline-item']").GetAttribute("data-state"));
        Assert.Equal(expected, cut.Find("[data-slot='timeline-marker']").GetAttribute("data-state"));
    }

    [Fact]
    public void Timeline_DrawsCompletedAndErrorMarkersWithIcons()
    {
        var cut = RenderTimeline(
        [
            Item("done", "Done", TimelineItemState.Completed),
            Item("failed", "Failed", TimelineItemState.Error),
        ]);

        var markers = cut.FindAll("[data-slot='timeline-marker']");
        Assert.Single(markers[0].QuerySelectorAll("svg"));
        Assert.Single(markers[1].QuerySelectorAll("svg"));
        Assert.Contains("bg-primary", markers[0].ClassName);
        Assert.Contains("bg-destructive", markers[1].ClassName);
    }

    [Fact]
    public void Timeline_RendersConnectorsOnlyBetweenItems()
    {
        var cut = RenderTimeline();

        var connectors = cut.FindAll("[data-slot='timeline-connector']");
        Assert.Equal(2, connectors.Count);
        Assert.Equal("completed", connectors[0].GetAttribute("data-state"));
        Assert.Equal("active", connectors[1].GetAttribute("data-state"));
        Assert.Contains("bg-primary", connectors[0].ClassName);
        Assert.Contains("w-px", connectors[0].ClassName);
        Assert.Empty(cut.FindAll("[data-slot='timeline-item']:last-child [data-slot='timeline-connector']"));
    }

    [Fact]
    public void Timeline_RendersACustomMarkerIcon()
    {
        var cut = RenderTimeline(
        [
            new TimelineItem("custom", "Custom", Icon: builder =>
                builder.AddMarkupContent(0, "<span class='custom-marker'>*</span>")),
        ]);

        Assert.Single(cut.FindAll(".custom-marker"));
        Assert.Empty(cut.FindAll("[data-slot='timeline-marker'] svg"));
    }

    [Fact]
    public void Timeline_RendersItemContent()
    {
        var cut = RenderTimeline(
        [
            new TimelineItem("note", "Note", Content: builder =>
                builder.AddMarkupContent(0, "<button class='note-action'>Open</button>")),
        ]);

        Assert.Single(cut.FindAll("[data-slot='timeline-body'] .note-action"));
    }

    [Fact]
    public void Timeline_ItemTemplateReplacesTheDefaultBody()
    {
        var cut = RenderTimeline(configure: parameters => parameters
            .Add(p => p.ItemTemplate, item => builder =>
                builder.AddMarkupContent(0, $"<span class='custom-item'>{item.Title}</span>")));

        Assert.Equal(3, cut.FindAll(".custom-item").Count);
        Assert.Empty(cut.FindAll("[data-slot='timeline-title']"));
        Assert.Contains("Built", cut.Markup);
    }

    [Fact]
    public void Timeline_AlternatingAlternatesTheContentSides()
    {
        var cut = RenderTimeline(configure: parameters => parameters.Add(p => p.Alternating, true));

        var root = cut.Find("[data-slot='timeline']");
        Assert.Equal("true", root.GetAttribute("data-alternating"));

        var items = cut.FindAll("[data-slot='timeline-item']");
        Assert.Equal("start", items[0].GetAttribute("data-side"));
        Assert.Equal("end", items[1].GetAttribute("data-side"));
        Assert.Equal("start", items[2].GetAttribute("data-side"));
        Assert.Contains("grid", items[0].ClassName);

        var contents = cut.FindAll("[data-slot='timeline-content']");
        Assert.Contains("col-start-1", contents[0].ClassName);
        Assert.Contains("text-right", contents[0].ClassName);
        Assert.Contains("col-start-3", contents[1].ClassName);
    }

    [Fact]
    public void Timeline_HorizontalUsesColumnsAndHorizontalConnectors()
    {
        var cut = RenderTimeline(configure: parameters =>
            parameters.Add(p => p.Orientation, ShadcnOrientation.Horizontal));

        var root = cut.Find("[data-slot='timeline']");
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Contains("flex-row", root.ClassName);

        var items = cut.FindAll("[data-slot='timeline-item']");
        Assert.Contains("flex-1", items[0].ClassName);
        Assert.Contains("flex-col", items[0].ClassName);

        var connector = cut.Find("[data-slot='timeline-connector']");
        Assert.Contains("h-px", connector.ClassName);
        Assert.Contains("left-5", connector.ClassName);
    }

    [Fact]
    public void Timeline_EmptyListRendersTheRootOnly()
    {
        var cut = RenderTimeline([]);

        Assert.Single(cut.FindAll("[data-slot='timeline']"));
        Assert.Empty(cut.FindAll("[data-slot='timeline-item']"));
        Assert.Empty(cut.FindAll("[data-slot='timeline-marker']"));
        Assert.Empty(cut.FindAll("[data-slot='timeline-connector']"));
    }

    [Fact]
    public void Timeline_OmitsTheTimeWhenTheEventHasNone()
    {
        var cut = RenderTimeline([new TimelineItem("undated", "Undated")]);

        Assert.Empty(cut.FindAll("[data-slot='timeline-time']"));
        Assert.Empty(cut.FindAll("[data-slot='timeline-description']"));
        Assert.Empty(cut.FindAll("[data-slot='timeline-meta']"));
    }

    [Fact]
    public void Timeline_ForwardsAdditionalAttributesAndMergesClass()
    {
        var cut = RenderTimeline(configure: parameters => parameters
            .Add(p => p.Class, "max-w-xl")
            .AddUnmatched("data-testid", "history"));

        var root = cut.Find("[data-slot='timeline']");
        Assert.Contains("max-w-xl", root.ClassName);
        Assert.Equal("history", root.GetAttribute("data-testid"));
        Assert.Null(root.GetAttribute("aria-label"));
    }
}
