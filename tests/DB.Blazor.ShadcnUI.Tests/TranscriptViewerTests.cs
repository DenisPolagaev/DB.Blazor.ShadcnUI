using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins ElevenLabs' <c>TranscriptViewer</c> contract: the segment rows, the timestamp format, the
/// playback-driven highlight, the seek callback, the pinning of the follow mode and the scroll calls
/// the Message Scroller module receives. The module itself is browser behaviour; bUnit records the
/// interop.
/// </summary>
public class TranscriptViewerTests : BunitContext
{
    private const string ScrollerModule = "./_content/DB.Blazor.ShadcnUI/dp-message-scroller.js";

    private static IReadOnlyList<TranscriptSegment> Segments() =>
    [
        new(0, 10, "Welcome to the product tour.", "Host", 0.98),
        new(10, 22, "We will start with the dashboard.", "Host", 0.91),
        new(22, 35, "Then we move on to reports.", "Guest", 0.87),
    ];

    public TranscriptViewerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule()
    {
        var module = JSInterop.SetupModule(ScrollerModule);
        module.SetupVoid("bindMessageScroller");
        module.SetupVoid("unbindMessageScroller");
        module.SetupVoid("scrollMessageScrollerToMessage");
        return module;
    }

    private IRenderedComponent<TranscriptViewer> RenderViewer(
        Action<ComponentParameterCollectionBuilder<TranscriptViewer>>? configure = null,
        IReadOnlyList<TranscriptSegment>? segments = null)
    {
        return Render<TranscriptViewer>(parameters =>
        {
            parameters.Add(viewer => viewer.Segments, segments ?? Segments());
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void TranscriptViewer_RendersOneRowPerSegment()
    {
        var cut = RenderViewer();

        var root = cut.Find("[data-slot='transcript-viewer']");
        Assert.Equal("region", root.GetAttribute("role"));
        Assert.Equal("Transcript", root.GetAttribute("aria-label"));

        var rows = cut.FindAll("[data-slot='transcript-segment']");
        Assert.Equal(3, rows.Count);
        Assert.Contains("Welcome to the product tour.", rows[0].TextContent);
        Assert.Equal("Host", rows[0].QuerySelector("[data-slot='transcript-segment-speaker']")!.TextContent);
        Assert.Equal("Guest", rows[2].QuerySelector("[data-slot='transcript-segment-speaker']")!.TextContent);
    }

    [Fact]
    public void TranscriptViewer_FormatsTimestampsInMinutesAndHours()
    {
        var cut = RenderViewer(segments: new TranscriptSegment[]
        {
            new(5, 65, "Short"),
            new(3725, 3730, "Long"),
        });

        var times = cut.FindAll("[data-slot='transcript-segment-time']");
        Assert.Equal("0:05 – 1:05", times[0].TextContent.Trim());
        Assert.Equal("1:02:05 – 1:02:10", times[1].TextContent.Trim());
    }

    [Fact]
    public void TranscriptViewer_HighlightsTheSegmentContainingCurrentTime()
    {
        var cut = RenderViewer(parameters => parameters.Add(viewer => viewer.CurrentTime, 12.5));

        Assert.Equal(1, cut.Instance.ActiveSegmentIndex);
        Assert.Equal("1", cut.Find("[data-slot='transcript-viewer']").GetAttribute("data-active-index"));
        Assert.Equal("true", cut.FindAll("[data-slot='transcript-segment']")[1].GetAttribute("data-active"));
        Assert.Null(cut.FindAll("[data-slot='transcript-segment']")[0].GetAttribute("data-active"));
    }

    [Fact]
    public void TranscriptViewer_ReportsNoActiveSegmentBeforeTheFirstOne()
    {
        var cut = RenderViewer(
            parameters => parameters.Add(viewer => viewer.CurrentTime, 1),
            segments: new TranscriptSegment[] { new(5, 9, "Later") });

        Assert.Equal(-1, cut.Instance.ActiveSegmentIndex);
        Assert.Equal("-1", cut.Find("[data-slot='transcript-viewer']").GetAttribute("data-active-index"));
    }

    [Fact]
    public void TranscriptViewer_MarksTheActiveSegmentForAssistiveTechnology()
    {
        var cut = RenderViewer(parameters => parameters.Add(viewer => viewer.CurrentTime, 25));

        var active = cut.FindAll("[data-slot='transcript-segment']")[2];
        Assert.Equal("true", active.GetAttribute("aria-current"));
        Assert.Equal("true", active.GetAttribute("data-active"));
        Assert.Contains("border-primary", active.ClassName);
    }

    [Fact]
    public void TranscriptViewer_ClickingARowRaisesTheSeekCallback()
    {
        var received = -1d;
        var cut = RenderViewer(parameters => parameters
            .Add(viewer => viewer.CurrentTimeChanged, (double value) => received = value));

        cut.FindAll("[data-slot='transcript-segment']")[1].TriggerEvent("onclick", new MouseEventArgs());

        cut.WaitForAssertion(() => Assert.Equal(10d, received));
        Assert.Equal(10d, cut.Instance.CurrentTimeValue);
        Assert.Equal(1, cut.Instance.ActiveSegmentIndex);
    }

    [Fact]
    public void TranscriptViewer_SeekableRowsExposeButtonSemanticsAndALabel()
    {
        var cut = RenderViewer();
        var row = cut.FindAll("[data-slot='transcript-segment']")[0];

        Assert.Equal("button", row.GetAttribute("role"));
        Assert.Equal("0", row.GetAttribute("tabindex"));
        Assert.Equal("Seek to 0:00", row.GetAttribute("aria-label"));
        Assert.Equal("true", cut.Find("[data-slot='transcript-viewer']").GetAttribute("data-seekable"));
    }

    [Fact]
    public void TranscriptViewer_ReadOnlyRowsHaveNoButtonSemanticsAndDoNotSeek()
    {
        var calls = 0;
        var cut = RenderViewer(parameters => parameters
            .Add(viewer => viewer.Seekable, false)
            .Add(viewer => viewer.CurrentTimeChanged, (double _) => calls++));

        var row = cut.FindAll("[data-slot='transcript-segment']")[1];
        Assert.Null(row.GetAttribute("role"));
        Assert.Null(row.GetAttribute("tabindex"));
        Assert.Null(row.GetAttribute("aria-label"));

        row.TriggerEvent("onclick", new MouseEventArgs());
        Assert.Equal(0, calls);
        Assert.Equal("false", cut.Find("[data-slot='transcript-viewer']").GetAttribute("data-seekable"));
    }

    [Fact]
    public void TranscriptViewer_EnterAndSpaceSeekFromTheKeyboard()
    {
        var received = new List<double>();
        var cut = RenderViewer(parameters => parameters
            .Add(viewer => viewer.CurrentTimeChanged, (double value) => received.Add(value)));

        var row = cut.FindAll("[data-slot='transcript-segment']")[2];
        row.TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter" });
        cut.FindAll("[data-slot='transcript-segment']")[2]
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = " " });

        cut.WaitForAssertion(() => Assert.Equal(new[] { 22d, 22d }, received));
    }

    [Fact]
    public void TranscriptViewer_FollowOffPinsTheActivatedRow()
    {
        var cut = RenderViewer(parameters => parameters
            .Add(viewer => viewer.Follow, false)
            .Add(viewer => viewer.AutoScroll, false));

        cut.FindAll("[data-slot='transcript-segment']")[2].TriggerEvent("onclick", new MouseEventArgs());
        cut.WaitForAssertion(() => Assert.Equal(2, cut.Instance.ActiveSegmentIndex));

        cut.Render(parameters => parameters
            .Add(viewer => viewer.CurrentTime, 1d)
            .Add(viewer => viewer.Follow, false)
            .Add(viewer => viewer.AutoScroll, false));

        Assert.Equal(2, cut.Instance.ActiveSegmentIndex);
        Assert.Equal("false", cut.Find("[data-slot='transcript-viewer']").GetAttribute("data-follow"));
    }

    [Fact]
    public void TranscriptViewer_FollowOnTracksTheParameter()
    {
        var cut = RenderViewer(parameters => parameters.Add(viewer => viewer.CurrentTime, 1d));

        cut.Render(parameters => parameters.Add(viewer => viewer.CurrentTime, 23d));

        Assert.Equal(2, cut.Instance.ActiveSegmentIndex);
        Assert.Equal("true", cut.FindAll("[data-slot='transcript-segment']")[2].GetAttribute("data-active"));
    }

    [Fact]
    public void TranscriptViewer_AutoScrollAsksTheScrollerToRevealTheActiveRow()
    {
        var module = SetupModule();
        var cut = RenderViewer(parameters => parameters.Add(viewer => viewer.CurrentTime, 12d));

        cut.WaitForAssertion(() => Assert.Contains(module.Invocations["scrollMessageScrollerToMessage"],
            invocation => invocation.Arguments[2] as string == "transcript-segment-1"));
    }

    [Fact]
    public void TranscriptViewer_AutoScrollOffDoesNotCallTheScroller()
    {
        var module = SetupModule();
        var cut = RenderViewer(parameters => parameters
            .Add(viewer => viewer.CurrentTime, 12d)
            .Add(viewer => viewer.AutoScroll, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindMessageScroller"]));
        Assert.DoesNotContain(module.Invocations["scrollMessageScrollerToMessage"],
            invocation => invocation.Arguments[2] as string == "transcript-segment-1");
    }

    [Fact]
    public async Task TranscriptViewer_FollowAsyncScrollsToTheActiveRow()
    {
        var module = SetupModule();
        var cut = RenderViewer(parameters => parameters
            .Add(viewer => viewer.CurrentTime, 1d)
            .Add(viewer => viewer.AutoScroll, false));

        cut.Render(parameters => parameters
            .Add(viewer => viewer.CurrentTime, 25d)
            .Add(viewer => viewer.AutoScroll, false));
        await cut.InvokeAsync(() => cut.Instance.FollowAsync());

        Assert.Contains(module.Invocations["scrollMessageScrollerToMessage"],
            invocation => invocation.Arguments[2] as string == "transcript-segment-2");
    }

    [Fact]
    public void TranscriptViewer_ShowsConfidenceAsAPercentage()
    {
        var cut = RenderViewer();
        var rows = cut.FindAll("[data-slot='transcript-segment']");

        Assert.Equal("0.98", rows[0].GetAttribute("data-confidence"));
        Assert.Equal("98%", rows[0].QuerySelector("[data-slot='transcript-segment-confidence']")!.TextContent.Trim());

        var hidden = RenderViewer(parameters => parameters.Add(viewer => viewer.ShowConfidence, false));
        Assert.Empty(hidden.FindAll("[data-slot='transcript-segment-confidence']"));
    }

    [Fact]
    public void TranscriptViewer_RendersAnEmptyState()
    {
        var cut = RenderViewer(segments: Array.Empty<TranscriptSegment>());

        Assert.Equal("No transcript segments", cut.Find("[data-slot='transcript-empty']").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-slot='transcript-segment']"));
        Assert.Equal("-1", cut.Find("[data-slot='transcript-viewer']").GetAttribute("data-active-index"));
    }

    [Fact]
    public void TranscriptViewer_AppliesTheAriaLabelAndHeight()
    {
        var cut = RenderViewer(parameters => parameters
            .Add(viewer => viewer.AriaLabel, "Interview")
            .Add(viewer => viewer.Height, "18rem")
            .Add(viewer => viewer.Class, "custom-transcript"));

        var root = cut.Find("[data-slot='transcript-viewer']");
        Assert.Equal("Interview", root.GetAttribute("aria-label"));
        Assert.Contains("height:18rem", root.GetAttribute("style"));
        Assert.Contains("custom-transcript", root.ClassName);
        Assert.Equal("Interview", cut.Find("[data-slot='message-scroller-viewport']").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task TranscriptViewer_SeekToAcceptsAnAbsolutePosition()
    {
        var received = new List<double>();
        var cut = RenderViewer(parameters => parameters
            .Add(viewer => viewer.CurrentTimeChanged, (double value) => received.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.SeekToAsync(24));
        await cut.InvokeAsync(() => cut.Instance.SeekToAsync(-4));

        Assert.Equal(new[] { 24d, 0d }, received);
        Assert.Equal(0, cut.Instance.ActiveSegmentIndex);
    }
}
