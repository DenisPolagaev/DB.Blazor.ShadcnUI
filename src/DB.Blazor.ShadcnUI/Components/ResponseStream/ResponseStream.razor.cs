using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// prompt-kit's <c>ResponseStream</c>: reveals a response character by character with an optional
/// blinking cursor, in a typewriter, fade or slide mode.
/// </summary>
/// <remarks>
/// <para>
/// The reveal is a plain <see cref="Timer"/> on the component, not a JavaScript animation: the timer
/// advances the visible prefix and re-renders while <see cref="Streaming"/> is on. <see cref="Speed"/>
/// follows prompt-kit's 1–100 scale (delay <c>100 / √speed</c> ms, chunk
/// <c>round((speed − 25) / 10)</c> characters), and <see cref="CharsPerTick"/> overrides the chunk
/// size for a host that wants its own pace.
/// </para>
/// <para>
/// Turning <see cref="Streaming"/> off shows the whole value in the same render and raises
/// <see cref="Completed"/> once. A content change restarts the reveal; an append (the next token
/// extends the current value) continues from where it was. Fade and slide use a small inline
/// stylesheet whose keyframes are disabled by <c>prefers-reduced-motion</c>; the cursor and the
/// transitions never run for a reader who asked for reduced motion.
/// </para>
/// </remarks>
public partial class ResponseStream : ShadcnComponent, IDisposable
{
    private const string Css = """
        .cn-response-stream-cursor{background-color:currentColor;animation:cn-response-stream-blink 1s steps(2,start) infinite}
        .cn-response-stream-fade .cn-response-stream-segment{opacity:0;animation:cn-response-stream-fade-in var(--cn-response-stream-duration,450ms) ease-out both}
        .cn-response-stream-slide .cn-response-stream-segment{opacity:0;animation:cn-response-stream-slide-in var(--cn-response-stream-duration,450ms) cubic-bezier(.2,.8,.2,1) both}
        .cn-response-stream-space{white-space:pre}
        @keyframes cn-response-stream-blink{to{visibility:hidden}}
        @keyframes cn-response-stream-fade-in{from{opacity:0}to{opacity:1}}
        @keyframes cn-response-stream-slide-in{from{opacity:0;transform:translateY(.3em)}to{opacity:1;transform:none}}
        @media (prefers-reduced-motion:reduce){
          .cn-response-stream-cursor{animation:none}
          .cn-response-stream-fade .cn-response-stream-segment,
          .cn-response-stream-slide .cn-response-stream-segment{opacity:1;animation:none;transform:none}
        }
        """;

    private string _content = string.Empty;
    private int _revealed;
    private bool _complete = true;
    private bool _completedRaised;
    private bool _lastStreaming;
    private bool _ticking;
    private bool _disposed;
    private Timer? _timer;
    private int _timerInterval;

    /// <summary>The full response text; a changed value restarts the reveal.</summary>
    [Parameter]
    public string? Content { get; set; }

    /// <summary>Reveals the text over time while <c>true</c>; <c>false</c> shows it immediately.</summary>
    [Parameter]
    public bool Streaming { get; set; }

    /// <summary>
    /// Lifecycle of the response: renders <c>data-status</c> and <c>aria-busy="true"</c> while
    /// <see cref="AiPartStatus.Running"/>. <see cref="Streaming"/> implies
    /// <see cref="AiPartStatus.Running"/> when this is <see langword="null"/>.
    /// </summary>
    [Parameter]
    public AiPartStatus? Status { get; set; }

    /// <summary>The reveal style, <see cref="StreamMode.Typing"/> by default.</summary>
    [Parameter]
    public StreamMode Mode { get; set; } = StreamMode.Typing;

    /// <summary>The prompt-kit speed on a 1–100 scale, <c>20</c> by default.</summary>
    [Parameter]
    public int Speed { get; set; } = 20;

    /// <summary>Characters revealed per tick; <c>0</c> (the default) derives it from <see cref="Speed"/>.</summary>
    [Parameter]
    public int CharsPerTick { get; set; }

    /// <summary>Shows a blinking cursor while the text is being revealed, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowCursor { get; set; } = true;

    /// <summary>Renders the revealed prefix with <see cref="Markdown"/> instead of plain text.</summary>
    [Parameter]
    public bool Markdown { get; set; }

    /// <summary>Raised once when the reveal finishes (or when a non-streaming value is rendered).</summary>
    [Parameter]
    public EventCallback Completed { get; set; }

    /// <summary>The <c>aria-live</c> politeness of the text container, <c>polite</c> by default.</summary>
    [Parameter]
    public string AriaLive { get; set; } = "polite";

    /// <summary>Accessible name of the response; omitted by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The visible prefix of <see cref="Content"/>.</summary>
    public string DisplayedContent => _content[..Math.Clamp(_revealed, 0, _content.Length)];

    /// <summary>True while characters are still being revealed.</summary>
    public bool IsStreaming => Streaming && !_complete && _revealed < _content.Length;

    /// <summary>True once the whole value is visible.</summary>
    public bool IsComplete => _complete || _revealed >= _content.Length;

    /// <summary>The number of visible characters.</summary>
    public int RevealedCharacters => _revealed;

    /// <summary>The interval between reveals in milliseconds, derived from <see cref="Speed"/>.</summary>
    public int IntervalMilliseconds => Math.Max(8, (int)Math.Round(100d / Math.Sqrt(NormalizedSpeed)));

    /// <summary>The characters advanced per tick: <see cref="CharsPerTick"/> or the speed-derived chunk.</summary>
    public int EffectiveCharsPerTick
    {
        get
        {
            if (CharsPerTick > 0)
            {
                return CharsPerTick;
            }

            var speed = NormalizedSpeed;
            return speed < 25 ? 1 : Math.Max(1, (int)Math.Round((speed - 25) / 10d));
        }
    }

    /// <summary>True while the reveal timer is scheduled; the tests use it to prove disposal stops it.</summary>
    internal bool IsTimerActive => _timer is not null;

    /// <inheritdoc />
    protected override string SlotName => "response-stream";

    private int NormalizedSpeed => Math.Clamp(Speed, 1, 100);

    private int FadeDuration => Math.Max(10, (int)Math.Round(1000d / Math.Sqrt(NormalizedSpeed)));

    private int SegmentDelay => Math.Max(1, (int)Math.Round(100d / Math.Sqrt(NormalizedSpeed)));

    private string ModeName => Mode switch
    {
        StreamMode.Fade => "fade",
        StreamMode.Slide => "slide",
        _ => "typing",
    };

    private AiPartStatus? EffectiveStatus => Status ?? (Streaming ? AiPartStatus.Running : null);

    private string? StatusName => EffectiveStatus?.ToDataValue();

    private string? Classes => MergeClass(Cn.Join(
        "cn-response-stream min-w-0 text-sm leading-relaxed text-foreground",
        Mode == StreamMode.Fade ? "cn-response-stream-fade" : null,
        Mode == StreamMode.Slide ? "cn-response-stream-slide" : null));

    private string? RootStyle => StyleWith($"--cn-response-stream-duration:{FadeDuration}ms", "min-height:1.5rem");

    private IReadOnlyList<StreamSegment> VisibleSegments => SplitSegments(DisplayedContent);

    private string CursorStyle => $"width:0.55em;height:1.05em;margin-left:0.1em;vertical-align:-0.15em;";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var next = Content ?? string.Empty;

        if (!string.Equals(next, _content, StringComparison.Ordinal))
        {
            var appended = next.Length > _content.Length && next.StartsWith(_content, StringComparison.Ordinal);
            _content = next;

            if (!appended)
            {
                _revealed = 0;
                _complete = false;
                _completedRaised = false;
                StopTimer();
            }
            else if (_revealed < _content.Length)
            {
                _complete = false;
                _completedRaised = false;
            }
        }

        if (!Streaming)
        {
            _revealed = _content.Length;
            _complete = true;
            StopTimer();
        }
        else if (_content.Length == 0)
        {
            _revealed = 0;
            _complete = true;
            StopTimer();
        }
        else if (_revealed >= _content.Length)
        {
            if (!_lastStreaming)
            {
                // Streaming switched back on for a value that was already finished: replay it.
                _revealed = 0;
                _complete = false;
                _completedRaised = false;
            }
            else
            {
                _complete = true;
                StopTimer();
            }
        }

        _lastStreaming = Streaming;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (!Streaming)
        {
            StopTimer();
            await RaiseCompletedAsync();
            return;
        }

        if (IsStreaming)
        {
            StartTimer();
        }
        else
        {
            StopTimer();
            await RaiseCompletedAsync();
        }
    }

    /// <summary>Advances the reveal immediately; returns <c>true</c> when the text is complete.</summary>
    /// <remarks>Used by the tests and by hosts that drive the stream from their own clock.</remarks>
    public async Task<bool> AdvanceAsync()
    {
        var completed = false;
        var completion = Task.CompletedTask;

        await InvokeAsync(() =>
        {
            completed = AdvanceCore();
            if (completed)
            {
                completion = RaiseCompletedAsync();
            }

            StateHasChanged();
        });

        await completion;
        return completed;
    }

    private bool AdvanceCore()
    {
        if (_revealed >= _content.Length)
        {
            _complete = true;
            StopTimer();
            return true;
        }

        var chunk = Math.Max(1, EffectiveCharsPerTick);
        _revealed = Math.Min(_content.Length, _revealed + chunk);

        if (_revealed >= _content.Length)
        {
            _complete = true;
            StopTimer();
            return true;
        }

        return false;
    }

    private Task RaiseCompletedAsync()
    {
        if (_completedRaised || _content.Length == 0)
        {
            return Task.CompletedTask;
        }

        _completedRaised = true;
        return Completed.InvokeAsync();
    }

    private void StartTimer()
    {
        var interval = IntervalMilliseconds;
        if (_timer is not null && _timerInterval == interval)
        {
            return;
        }

        StopTimer();
        _timerInterval = interval;
        _timer = new Timer(_ => _ = InvokeAsync(TickAsync), null, interval, interval);
    }

    private void StopTimer()
    {
        _timer?.Dispose();
        _timer = null;
        _timerInterval = 0;
    }

    private async Task TickAsync()
    {
        if (_disposed || _ticking)
        {
            return;
        }

        _ticking = true;
        try
        {
            var completed = AdvanceCore();
            if (completed)
            {
                await RaiseCompletedAsync();
            }

            if (!_disposed)
            {
                await InvokeAsync(StateHasChanged);
            }
        }
        finally
        {
            _ticking = false;
        }
    }

    private IReadOnlyList<StreamSegment> SplitSegments(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return [];
        }

        var segments = new List<StreamSegment>();
        var index = 0;
        var start = 0;
        var whitespace = char.IsWhiteSpace(value[0]);

        for (var position = 1; position <= value.Length; position++)
        {
            var isWhitespace = position < value.Length && char.IsWhiteSpace(value[position]);
            if (position == value.Length || isWhitespace != whitespace)
            {
                segments.Add(new StreamSegment(value[start..position], index++, whitespace));
                start = position;
                whitespace = isWhitespace;
            }
        }

        return segments;
    }

    private sealed record StreamSegment(string Text, int Index, bool Whitespace);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopTimer();
        GC.SuppressFinalize(this);
    }
}
