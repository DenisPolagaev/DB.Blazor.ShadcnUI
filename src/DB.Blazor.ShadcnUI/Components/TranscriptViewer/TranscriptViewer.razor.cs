using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// ElevenLabs' <c>TranscriptViewer</c>: a scrollable, timestamped transcript whose active row
/// follows the playback position and whose rows seek when clicked.
/// </summary>
/// <remarks>
/// <para>
/// The component is a controlled view over <see cref="CurrentTime"/>: it highlights the segment that
/// contains the time, formats every row as <c>m:ss</c> (or <c>h:mm:ss</c>), and raises
/// <see cref="CurrentTimeChanged"/> when a seekable row is activated. A host that binds the parameter
/// keeps the transcript in sync with its audio element; a host that leaves it unbound still gets the
/// local seek behaviour.
/// </para>
/// <para>
/// Scrolling reuses <see cref="MessageScroller"/> and its module, so the active row is brought into
/// view with the platform's smooth behaviour and automatically falls back to an instant jump when
/// the reader prefers reduced motion. <see cref="AutoScroll"/> only issues a jump when the active
/// row actually changes, and <see cref="Follow"/> can be turned off to pin the highlight to the row
/// the reader picked.
/// </para>
/// </remarks>
public partial class TranscriptViewer : ShadcnComponent
{
    private const double Epsilon = 0.0001d;

    private MessageScroller? _scroller;
    private double _currentTime;
    private double _lastCurrentTimeParameter;
    private int _pinnedIndex = -1;
    private int _activeIndex = -1;
    private int _lastScrolledIndex = int.MinValue;

    /// <summary>The timed segments, in playback order.</summary>
    [Parameter]
    public IReadOnlyList<TranscriptSegment> Segments { get; set; } = [];

    /// <summary>The playback position in seconds; bind it to keep the highlight in sync.</summary>
    [Parameter]
    public double CurrentTime { get; set; }

    /// <summary>Raised with the new position in seconds when a row is activated.</summary>
    [Parameter]
    public EventCallback<double> CurrentTimeChanged { get; set; }

    /// <summary>Scrolls the active row into view when the position moves, <c>true</c> by default.</summary>
    [Parameter]
    public bool AutoScroll { get; set; } = true;

    /// <summary>Makes rows actionable: a click (or Enter/Space) seeks, <c>true</c> by default.</summary>
    [Parameter]
    public bool Seekable { get; set; } = true;

    /// <summary>
    /// Lets the highlight follow <see cref="CurrentTime"/>, <c>true</c> by default. When it is off the
    /// highlight stays on the row the reader activated.
    /// </summary>
    [Parameter]
    public bool Follow { get; set; } = true;

    /// <summary>Shows the recognizer confidence as a percentage, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowConfidence { get; set; } = true;

    /// <summary>The CSS height of the scroll area, <c>22rem</c> by default.</summary>
    [Parameter]
    public string Height { get; set; } = "22rem";

    /// <summary>Accessible name of the transcript; "Transcript" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The row that contains the current position, or <c>-1</c> before the first segment.</summary>
    public int ActiveSegmentIndex => _activeIndex;

    /// <summary>The effective playback position, including a local seek before the host catches up.</summary>
    public double CurrentTimeValue => _currentTime;

    /// <inheritdoc />
    protected override string SlotName => "transcript-viewer";

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Transcript");

    private string? Classes => MergeClass(
        "cn-transcript-viewer relative flex w-full min-w-0 flex-col overflow-hidden rounded-lg border border-border bg-card text-card-foreground");

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _currentTime = NormalizeTime(CurrentTime);
        _lastCurrentTimeParameter = CurrentTime;
        RefreshActive();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!NearlyEqual(CurrentTime, _lastCurrentTimeParameter))
        {
            _lastCurrentTimeParameter = CurrentTime;
            _currentTime = NormalizeTime(CurrentTime);
        }

        if (_pinnedIndex >= Segments.Count)
        {
            _pinnedIndex = Segments.Count - 1;
        }

        RefreshActive();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!AutoScroll || _scroller is null)
        {
            return;
        }

        var active = ActiveSegmentIndex;
        if (active < 0 || active == _lastScrolledIndex)
        {
            return;
        }

        _lastScrolledIndex = active;
        await _scroller.ScrollToMessageAsync(
            SegmentId(active),
            new MessageScrollerScrollOptions(MessageScrollerScrollAlign.Center));
    }

    /// <summary>Seeks to the segment at <paramref name="index"/> and raises <see cref="CurrentTimeChanged"/>.</summary>
    /// <param name="index">The zero-based segment index.</param>
    public Task SeekAsync(int index)
    {
        if (index < 0 || index >= Segments.Count)
        {
            return Task.CompletedTask;
        }

        _pinnedIndex = index;
        return SeekToAsync(Segments[index].Start);
    }

    /// <summary>Seeks to an absolute position and raises <see cref="CurrentTimeChanged"/>.</summary>
    /// <param name="seconds">The target position; negative values are clamped to zero.</param>
    public async Task SeekToAsync(double seconds)
    {
        if (!double.IsFinite(seconds))
        {
            return;
        }

        _currentTime = NormalizeTime(seconds);
        RefreshActive();
        await CurrentTimeChanged.InvokeAsync(_currentTime);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Scrolls the viewer to the current active row, if there is one.</summary>
    public async Task FollowAsync()
    {
        var active = ActiveSegmentIndex;
        if (_scroller is null || active < 0)
        {
            return;
        }

        _lastScrolledIndex = active;
        await _scroller.ScrollToMessageAsync(
            SegmentId(active),
            new MessageScrollerScrollOptions(MessageScrollerScrollAlign.Center));
    }

    private void RefreshActive() =>
        _activeIndex = Follow || _pinnedIndex < 0
            ? FindActive(_currentTime)
            : Math.Clamp(_pinnedIndex, -1, Segments.Count - 1);

    private int FindActive(double time)
    {
        if (Segments.Count == 0)
        {
            return -1;
        }

        var started = -1;
        for (var index = 0; index < Segments.Count; index++)
        {
            var segment = Segments[index];
            if (time + Epsilon >= segment.Start && time < segment.End)
            {
                return index;
            }

            if (time + Epsilon >= segment.Start)
            {
                started = index;
            }
        }

        return started;
    }

    private Task HandleActivateAsync(int index) => Seekable ? SeekAsync(index) : Task.CompletedTask;

    private Task HandleKeyDownAsync(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs args, int index)
    {
        if (!Seekable)
        {
            return Task.CompletedTask;
        }

        if (args.Key is "Enter" or " " or "Spacebar")
        {
            return SeekAsync(index);
        }

        return Task.CompletedTask;
    }

    private static string SegmentId(int index) => $"transcript-segment-{index}";

    private static double NormalizeTime(double seconds) =>
        double.IsFinite(seconds) && seconds > 0d ? seconds : 0d;

    private static bool NearlyEqual(double left, double right) => Math.Abs(left - right) < Epsilon;

    private static string FormatTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0d)
        {
            return "0:00";
        }

        var total = (int)Math.Floor(seconds);
        var hours = total / 3600;
        var minutes = total % 3600 / 60;
        var rest = total % 60;

        return hours > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", hours, minutes, rest)
            : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", minutes, rest);
    }

    private string SegmentLabel(TranscriptSegment segment) =>
        ShadcnLocalizer.Format("Seek to {0}", FormatTime(segment.Start));

    private string ConfidenceLabel(double confidence) =>
        (Math.Clamp(confidence, 0d, 1d) * 100d).ToString("0", ShadcnLocalizer.CurrentCulture);
}
