using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>MediaPlayer</c> (DiceUI): a native <c>&lt;audio&gt;</c>/<c>&lt;video&gt;</c>
/// element with custom transport controls.
/// </summary>
/// <remarks>
/// <para>
/// The browser owns decoding and playback; <c>dp-media.js</c> only forwards play/pause, seeking,
/// volume, playback rate and fullscreen to the element and reports the transport events back.
/// No third-party player runtime is shipped with the library.
/// </para>
/// <para>
/// <see cref="ProgressChanged"/> receives the progress as a fraction in <c>[0, 1]</c>; the
/// <c>timeupdate</c> event naturally limits it to a few reports per second, so it never becomes a
/// per-frame interop loop.
/// </para>
/// </remarks>
public partial class MediaPlayer : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-media.js";

    private static readonly double[] PlaybackRates = [0.5, 0.75, 1, 1.25, 1.5, 1.75, 2];

    private readonly string _mediaId = ShadcnId.New("media-player");

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<MediaPlayer>? _self;
    private string? _boundSignature;
    private int _trackIndex;
    private int _lastTrackIndexParameter;
    private bool _lastMutedParameter;
    private double _lastVolumeParameter = 1;
    private double _volume = 1;
    private double _progress;
    private double _currentTime;
    private double _duration;
    private double _playbackRate = 1;
    private bool _isPlaying;
    private bool _muted;
    private bool _fullscreen;
    private bool _bound;
    private bool _disposed;
    private string? _error;

    /// <summary>Injected JS runtime used by <c>dp-media.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The audio or video URL (a data URL is accepted).</summary>
    [Parameter]
    public string? Src { get; set; }

    /// <summary>Whether the player renders an <c>&lt;audio&gt;</c> or a <c>&lt;video&gt;</c> element.</summary>
    [Parameter]
    public MediaPlayerKind Kind { get; set; } = MediaPlayerKind.Audio;

    /// <summary>Poster image of a video player, shown before the first frame.</summary>
    [Parameter]
    public string? Poster { get; set; }

    /// <summary>The track title; falls back to the selected <see cref="MediaTrack.Title"/>.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>The artist or subtitle; falls back to the selected <see cref="MediaTrack.Artist"/>.</summary>
    [Parameter]
    public string? Artist { get; set; }

    /// <summary>The playlist; when it has entries the player can switch between them.</summary>
    [Parameter]
    public IReadOnlyList<MediaTrack>? Tracks { get; set; }

    /// <summary>The initial playlist index, <c>0</c> by default.</summary>
    [Parameter]
    public int TrackIndex { get; set; }

    /// <summary>Starts playback as soon as the media is ready (the browser may still block it).</summary>
    [Parameter]
    public bool AutoPlay { get; set; }

    /// <summary>Repeats the current track when it ends.</summary>
    [Parameter]
    public bool Loop { get; set; }

    /// <summary>Shows the playlist below the controls when <see cref="Tracks"/> is not empty.</summary>
    [Parameter]
    public bool ShowPlaylist { get; set; }

    /// <summary>Shows the volume slider and the mute button, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowVolume { get; set; } = true;

    /// <summary>The initial playback rate, <c>1</c> by default.</summary>
    [Parameter]
    public double PlaybackRate { get; set; } = 1;

    /// <summary>
    /// Whether the media starts muted, <c>false</c> by default. The value is written to the
    /// <c>&lt;audio&gt;</c>/<c>&lt;video&gt;</c> element and reflected after the mute button is
    /// pressed; changing the parameter later updates the element again.
    /// </summary>
    [Parameter]
    public bool Muted { get; set; }

    /// <summary>
    /// Initial volume as a fraction in <c>[0, 1]</c>, <c>1</c> by default. The value is clamped and
    /// written to the media element; changing the parameter later updates it again. A positive
    /// volume un-mutes the player unless <see cref="Muted"/> is set.
    /// </summary>
    [Parameter]
    public double Volume { get; set; } = 1;

    /// <summary>
    /// Renders the custom transport controls, <c>true</c> by default. When <c>false</c> the whole
    /// controls block (transport, seek, volume, rate and fullscreen buttons) is omitted; the
    /// <c>&lt;audio&gt;</c>/<c>&lt;video&gt;</c> element itself is unchanged.
    /// </summary>
    [Parameter]
    public bool ShowControls { get; set; } = true;

    /// <summary>
    /// Renders the current-time and duration labels inside the controls, <c>true</c> by default.
    /// </summary>
    [Parameter]
    public bool ShowTime { get; set; } = true;

    /// <summary>Raised when the user selects another playlist track.</summary>
    [Parameter]
    public EventCallback<MediaTrack> TrackChanged { get; set; }

    /// <summary>Raised with the playback progress as a fraction in <c>[0, 1]</c>.</summary>
    [Parameter]
    public EventCallback<double> ProgressChanged { get; set; }

    /// <summary>Raised when the current track reaches its end (unless it loops).</summary>
    [Parameter]
    public EventCallback Completed { get; set; }

    /// <summary>Accessible name of the player; localizes to "Media player" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The selected playlist track, or <c>null</c> when there is no playlist.</summary>
    public MediaTrack? CurrentTrack =>
        Tracks is { Count: > 0 } tracks && CurrentTrackIndex < tracks.Count ? tracks[CurrentTrackIndex] : null;

    /// <summary>The effective playlist index, clamped into the playlist bounds.</summary>
    public int CurrentTrackIndex => Tracks is { Count: > 0 } tracks
        ? Math.Clamp(_trackIndex, 0, tracks.Count - 1)
        : 0;

    /// <summary>Whether the element is currently playing.</summary>
    public bool IsPlaying => _isPlaying;

    /// <summary>The last reported progress as a fraction in <c>[0, 1]</c>.</summary>
    public double Progress => _progress;

    /// <summary>Whether the media is muted.</summary>
    public bool IsMuted => _muted;

    /// <summary>Whether the player is in fullscreen mode.</summary>
    public bool IsFullscreen => _fullscreen;

    /// <summary>The last playback error reported by the module, if any.</summary>
    public string? ErrorMessage => _error;

    /// <inheritdoc />
    protected override string SlotName => "media-player";

    /// <summary>The source the element plays: the selected track first, then <see cref="Src"/>.</summary>
    public string? EffectiveSrc => CurrentTrack?.Src ?? Src;

    /// <summary>The title rendered above the controls.</summary>
    public string? EffectiveTitle => Title ?? CurrentTrack?.Title;

    /// <summary>The artist rendered under the title.</summary>
    public string? EffectiveArtist => Artist ?? CurrentTrack?.Artist;

    /// <summary>The poster of a video player.</summary>
    public string? EffectivePoster => CurrentTrack?.Poster ?? Poster;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Media player");

    private string EffectivePlaybackRate =>
        (_playbackRate > 0 ? _playbackRate : 1).ToString("0.###", CultureInfo.InvariantCulture);

    private string CurrentTimeLabel => FormatTime(_currentTime);

    private string DurationLabel => FormatTime(_duration);

    private string ProgressValue => (_progress * 1000d).ToString("0", CultureInfo.InvariantCulture);

    private string VolumeValue => (_volume * 100d).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>The HTML <c>muted</c> attribute: present only while muted.</summary>
    private string? MutedAttribute => _muted ? "true" : null;

    /// <summary>The HTML <c>volume</c> attribute as a fraction in <c>[0, 1]</c>.</summary>
    private string VolumeAttribute => _volume.ToString("0.###", CultureInfo.InvariantCulture);

    private string RateLabel => string.Concat(EffectivePlaybackRate, "×");

    private string? DataState => _error is not null
        ? "error"
        : _isPlaying
            ? "playing"
            : _currentTime > 0d
                ? "paused"
                : "idle";

    private string? Classes => MergeClass(
        "cn-media-player group relative flex w-full flex-col gap-2 overflow-hidden rounded-lg border border-border bg-card p-2 text-card-foreground");

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _trackIndex = TrackIndex;
        _lastTrackIndexParameter = TrackIndex;
        _playbackRate = NormalizeRate(PlaybackRate);
        _muted = Muted;
        _lastMutedParameter = Muted;
        _volume = NormalizeVolume(Volume);
        _lastVolumeParameter = Volume;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (TrackIndex != _lastTrackIndexParameter)
        {
            _lastTrackIndexParameter = TrackIndex;
            _trackIndex = TrackIndex;
        }

        if (Muted != _lastMutedParameter)
        {
            _lastMutedParameter = Muted;
            _muted = Muted;
        }

        if (!Volume.Equals(_lastVolumeParameter))
        {
            _lastVolumeParameter = Volume;
            _volume = NormalizeVolume(Volume);
            if (_volume > 0d && !Muted)
            {
                _muted = false;
            }
        }

        _trackIndex = CurrentTrackIndex;
        _playbackRate = NormalizeRate(PlaybackRate);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindMediaPlayer", _root, _self, new
            {
                src = EffectiveSrc,
                kind = Kind.ToDataValue(),
                autoPlay = AutoPlay,
                loop = Loop,
                volume = _volume,
                muted = _muted,
                playbackRate = _playbackRate,
            });
            _bound = true;
            _boundSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    /// <summary>Starts playback.</summary>
    public async Task PlayAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (await InvokeMediaAsync("playMedia"))
        {
            return;
        }

        _isPlaying = true;
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Pauses playback.</summary>
    public async Task PauseAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (await InvokeMediaAsync("pauseMedia"))
        {
            return;
        }

        _isPlaying = false;
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Toggles between play and pause.</summary>
    public async Task TogglePlayAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (_bound && _module is not null)
        {
            try
            {
                _isPlaying = await _module.InvokeAsync<bool>("toggleMedia", _root);
                await InvokeAsync(StateHasChanged);
                return;
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _isPlaying = !_isPlaying;
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Seeks to an absolute position in seconds.</summary>
    /// <param name="seconds">The target position; clamped to the known duration when it is available.</param>
    public async Task SeekAsync(double seconds)
    {
        if (_disposed || !double.IsFinite(seconds))
        {
            return;
        }

        var target = Math.Max(0d, seconds);
        if (_duration > 0d)
        {
            target = Math.Min(target, _duration);
        }

        _currentTime = target;
        _progress = _duration > 0d ? Math.Clamp(target / _duration, 0d, 1d) : 0d;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "seekMedia", _root, target);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Sets the volume.</summary>
    /// <param name="volume">A value in <c>[0, 1]</c>.</param>
    public async Task SetVolumeAsync(double volume)
    {
        if (_disposed || !double.IsFinite(volume))
        {
            return;
        }

        _volume = Math.Clamp(volume, 0d, 1d);
        if (_volume > 0d)
        {
            _muted = false;
        }

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "setMediaVolume", _root, _volume);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Toggles the mute state.</summary>
    public async Task ToggleMutedAsync()
    {
        if (_disposed)
        {
            return;
        }

        _muted = !_muted;
        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "setMediaMuted", _root, _muted);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Enters or exits fullscreen (video only).</summary>
    public async Task ToggleFullscreenAsync()
    {
        if (_disposed || Kind != MediaPlayerKind.Video)
        {
            return;
        }

        if (_bound && _module is not null)
        {
            try
            {
                _fullscreen = await _module.InvokeAsync<bool>("toggleMediaFullscreen", _root);
                await InvokeAsync(StateHasChanged);
                return;
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _fullscreen = !_fullscreen;
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Sets the playback rate.</summary>
    /// <param name="rate">A positive multiplier, for example <c>1.5</c>.</param>
    public async Task SetPlaybackRateAsync(double rate)
    {
        if (_disposed || !double.IsFinite(rate))
        {
            return;
        }

        _playbackRate = NormalizeRate(rate);
        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "setPlaybackRate", _root, _playbackRate);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Selects a playlist track and raises <see cref="TrackChanged"/>.</summary>
    /// <param name="index">The zero-based playlist index.</param>
    public async Task SelectTrackAsync(int index)
    {
        if (_disposed || Tracks is not { Count: > 0 } tracks || index < 0 || index >= tracks.Count)
        {
            return;
        }

        _trackIndex = index;
        _progress = 0d;
        _currentTime = 0d;
        _duration = 0d;
        _error = null;

        await TrackChanged.InvokeAsync(tracks[index]);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's progress report: one call per browser <c>timeupdate</c>.</summary>
    /// <param name="fraction">Progress in <c>[0, 1]</c>.</param>
    /// <param name="currentTime">Current position in seconds.</param>
    /// <param name="duration">Duration in seconds, or <c>0</c> when unknown.</param>
    [JSInvokable]
    public async Task OnProgress(double fraction, double currentTime, double duration)
    {
        if (_disposed)
        {
            return;
        }

        _currentTime = double.IsFinite(currentTime) ? Math.Max(0d, currentTime) : 0d;
        _duration = double.IsFinite(duration) ? Math.Max(0d, duration) : 0d;
        _progress = double.IsFinite(fraction) ? Math.Clamp(fraction, 0d, 1d) : 0d;

        await ProgressChanged.InvokeAsync(_progress);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's play/pause report.</summary>
    /// <param name="playing">Whether the element is playing.</param>
    [JSInvokable]
    public async Task OnPlayState(bool playing)
    {
        if (_disposed)
        {
            return;
        }

        _isPlaying = playing;
        _error = null;
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's end-of-media report.</summary>
    [JSInvokable]
    public async Task OnEnded()
    {
        if (_disposed)
        {
            return;
        }

        _isPlaying = false;
        _progress = 1d;
        await Completed.InvokeAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's playback-error report.</summary>
    /// <param name="message">A human-readable error message.</param>
    [JSInvokable]
    public async Task OnError(string? message)
    {
        if (_disposed)
        {
            return;
        }

        _isPlaying = false;
        _error = string.IsNullOrWhiteSpace(message) ? ShadcnLocalizer.Get("Playback error") : message;
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's fullscreen report.</summary>
    /// <param name="fullscreen">Whether the player is fullscreen.</param>
    [JSInvokable]
    public async Task OnFullscreen(bool fullscreen)
    {
        if (_disposed)
        {
            return;
        }

        _fullscreen = fullscreen;
        await InvokeAsync(StateHasChanged);
    }

    private Task HandleSeekInputAsync(ChangeEventArgs args)
    {
        if (!double.TryParse(args.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return Task.CompletedTask;
        }

        var seconds = _duration > 0d ? _duration * Math.Clamp(value, 0d, 1000d) / 1000d : 0d;
        return SeekAsync(seconds);
    }

    private Task HandleVolumeInputAsync(ChangeEventArgs args)
    {
        if (!double.TryParse(args.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return Task.CompletedTask;
        }

        return SetVolumeAsync(value / 100d);
    }

    private Task HandleRateClickAsync()
    {
        var index = Array.FindIndex(PlaybackRates, rate => Math.Abs(rate - _playbackRate) < 0.001d);
        var next = PlaybackRates[(index + 1 + PlaybackRates.Length) % PlaybackRates.Length];
        return SetPlaybackRateAsync(next);
    }

    private async Task<bool> InvokeMediaAsync(string identifier)
    {
        if (!_bound || _module is null)
        {
            return false;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, identifier, _root);
            return true;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            return false;
        }
    }

    private string BuildSignature() => string.Concat(
        Kind.ToDataValue(),
        "|", EffectiveSrc ?? string.Empty,
        "|", AutoPlay ? '1' : '0',
        Loop ? '1' : '0',
        "|", _volume.ToString("0.###", CultureInfo.InvariantCulture),
        "|", _muted ? '1' : '0',
        "|", EffectivePlaybackRate);

    private static double NormalizeRate(double rate) =>
        double.IsFinite(rate) && rate > 0d ? Math.Clamp(rate, 0.25d, 4d) : 1d;

    private static double NormalizeVolume(double volume) =>
        double.IsFinite(volume) ? Math.Clamp(volume, 0d, 1d) : 1d;

    private static string FormatTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0d)
        {
            return "0:00";
        }

        var total = (int)Math.Floor(seconds);
        return string.Concat(
            (total / 60).ToString(CultureInfo.InvariantCulture),
            ":",
            (total % 60).ToString("00", CultureInfo.InvariantCulture));
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindMediaPlayer", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }
}
