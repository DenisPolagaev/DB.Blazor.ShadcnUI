using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// An ARIA live announcer (Radzen <c>RadzenLiveRegion</c>): a permanently mounted region whose text
/// is read by assistive technology when it changes, without moving focus.
/// </summary>
/// <remarks>
/// <para>
/// The region renders on the first render even when <see cref="Message"/> is empty, because a live
/// region that is inserted together with its first message is frequently not announced (WCAG 4.1.3
/// Status Messages). Assigning a new <see cref="Message"/> announces it; the imperative
/// <see cref="Announce(string)"/>/<see cref="AnnounceAsync(string)"/> methods do the same from an
/// event handler or a service. Text is rendered as a plain string, so no JS and no extra markup are
/// involved.
/// </para>
/// <para>
/// <see cref="Politeness"/> selects the announcement queue (<c>polite</c> waits for a pause,
/// <c>assertive</c> interrupts, <c>off</c> suppresses announcements while keeping the region
/// registered). <see cref="Role"/> overrides the role derived from politeness
/// (<c>status</c> for polite, <c>alert</c> for assertive). <see cref="ClearAfter"/> empties the
/// region after a delay so a repeated message can be announced again; the internal timer is
/// disposed with the component. When <see cref="Visible"/> is <c>false</c> (the default) the root
/// carries <c>sr-only</c>.
/// </para>
/// </remarks>
public partial class LiveRegion : ShadcnComponent, IDisposable
{
    private Timer? _clearTimer;
    private int _clearVersion;
    private string? _currentMessage;
    private string? _lastMessage;
    private TimeSpan? _lastClearAfter;
    private bool _hasMessage;
    private bool _hasClearAfter;
    private bool _rendered;

    /// <summary>
    /// The message to announce. When the value changes between renders it becomes the current
    /// announced text; an empty value clears the region.
    /// </summary>
    [Parameter]
    public string? Message { get; set; }

    /// <summary>
    /// The announcement queue: <see cref="LiveRegionPoliteness.Polite"/> (default, waits for a
    /// pause), <see cref="LiveRegionPoliteness.Assertive"/> (interrupts) or
    /// <see cref="LiveRegionPoliteness.Off"/> (registered but not announced).
    /// </summary>
    [Parameter]
    public LiveRegionPoliteness Politeness { get; set; } = LiveRegionPoliteness.Polite;

    /// <summary>
    /// Which DOM changes trigger an announcement: <c>additions text</c> (default), <c>additions</c>,
    /// <c>text</c> or <c>all</c>.
    /// </summary>
    [Parameter]
    public LiveRegionRelevant Relevant { get; set; } = LiveRegionRelevant.AdditionsText;

    /// <summary>
    /// Reads the whole region instead of only the changed node (<c>aria-atomic</c>). Off by default,
    /// which is what a single changing text node needs.
    /// </summary>
    [Parameter]
    public bool Atomic { get; set; }

    /// <summary>
    /// The ARIA role: <c>status</c>, <c>alert</c> or <c>log</c>. When not set it is derived from
    /// <see cref="Politeness"/> (<c>status</c> for polite, <c>alert</c> for assertive; no role when
    /// announcements are off).
    /// </summary>
    [Parameter]
    public string? Role { get; set; }

    /// <summary>
    /// Renders the region instead of the default <c>sr-only</c> (visually hidden). Set to
    /// <c>true</c> for a demo or an inline status line.
    /// </summary>
    [Parameter]
    public bool Visible { get; set; }

    /// <summary>
    /// Empties the region after the delay so the same message can be announced again. A non-positive
    /// value disables auto-clearing. The timer is disposed with the component.
    /// </summary>
    [Parameter]
    public TimeSpan? ClearAfter { get; set; }

    /// <summary>An optional accessible name for the region (<c>aria-label</c>).</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Optional static content rendered before the announced text (for example an icon that is
    /// hidden from assistive technology).
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The text currently in the region: the last parameter or <c>Announce</c> value.</summary>
    public string? CurrentMessage => _currentMessage;

    /// <summary>True when a <see cref="ClearAfter"/> timer is pending (used by the tests).</summary>
    internal bool HasScheduledClear => _clearTimer is not null;

    private string? ResolvedRole => !string.IsNullOrWhiteSpace(Role)
        ? Role
        : Politeness switch
        {
            LiveRegionPoliteness.Assertive => "alert",
            LiveRegionPoliteness.Polite => "status",
            _ => null,
        };

    private string AtomicValue => Atomic ? "true" : "false";

    private string? Classes => Visible ? MergeClass(null) : MergeClass("sr-only");

    /// <summary>Announces <paramref name="message"/> on the current renderer.</summary>
    /// <param name="message">The text to announce; an empty value clears the region.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is <c>null</c>.</exception>
    public void Announce(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        SetCurrentMessage(message);
        if (_rendered)
        {
            StateHasChanged();
        }
    }

    /// <summary>Announces <paramref name="message"/> through the renderer's dispatcher.</summary>
    /// <param name="message">The text to announce; an empty value clears the region.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is <c>null</c>.</exception>
    public Task AnnounceAsync(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return InvokeAsync(() =>
        {
            SetCurrentMessage(message);
            if (_rendered)
            {
                StateHasChanged();
            }
        });
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var messageChanged = !_hasMessage || !string.Equals(Message, _lastMessage, StringComparison.Ordinal);
        if (messageChanged)
        {
            _hasMessage = true;
            _lastMessage = Message;
            _currentMessage = Normalize(Message);
        }

        if (messageChanged || !_hasClearAfter || ClearAfter != _lastClearAfter)
        {
            _hasClearAfter = true;
            _lastClearAfter = ClearAfter;
            ScheduleClear();
        }
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
    {
        _rendered = true;
    }

    /// <summary>Stops the pending <see cref="ClearAfter"/> timer.</summary>
    public void Dispose()
    {
        _clearVersion++;
        _clearTimer?.Dispose();
        _clearTimer = null;
    }

    private void SetCurrentMessage(string? message)
    {
        _currentMessage = Normalize(message);
        ScheduleClear();
    }

    private static string? Normalize(string? message) => string.IsNullOrEmpty(message) ? null : message;

    private void ScheduleClear()
    {
        var version = ++_clearVersion;
        _clearTimer?.Dispose();
        _clearTimer = null;

        if (_currentMessage is null || ClearAfter is not { } delay || delay <= TimeSpan.Zero)
        {
            return;
        }

        _clearTimer = new Timer(_ => _ = ClearAsync(version), null, delay, Timeout.InfiniteTimeSpan);
    }

    private async Task ClearAsync(int version)
    {
        try
        {
            await InvokeAsync(() =>
            {
                if (version != _clearVersion)
                {
                    return;
                }

                _clearTimer?.Dispose();
                _clearTimer = null;
                _currentMessage = null;
                if (_rendered)
                {
                    StateHasChanged();
                }
            });
        }
        catch (ObjectDisposedException)
        {
            // The component was disposed between the timer firing and the dispatcher running.
        }
    }
}
