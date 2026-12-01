using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// ElevenLabs <c>LiveWaveform</c>: a microphone-driven bar visualizer with an optional record
/// button.
/// </summary>
/// <remarks>
/// <para>
/// <c>dp-live-waveform.js</c> owns <c>getUserMedia</c>, the Web Audio <c>AnalyserNode</c> and the
/// canvas. The browser paints every frame locally; levels cross the interop boundary at about
/// 10 Hz and only when <see cref="LevelsChanged"/> has a subscriber. Stopping the component stops
/// every media track and closes the audio context, so the microphone indicator disappears.
/// </para>
/// <para>
/// A browser without <c>getUserMedia</c> (or a user who denies the prompt) is a supported state:
/// the root reports <c>data-supported="false"</c> or <c>data-state="denied"</c> and
/// <see cref="ErrorMessage"/> explains what happened instead of throwing.
/// </para>
/// </remarks>
public partial class LiveWaveform : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-live-waveform.js";

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<LiveWaveform>? _self;
    private string? _boundSignature;
    private bool _lastActiveParameter;
    private bool _lastRecordingParameter;
    private bool _desiredActive;
    private bool _starting;
    private bool _started;
    private bool _isRecording;
    private bool? _isSupported;
    private bool _bound;
    private bool _disposed;
    private string? _error;

    /// <summary>Injected JS runtime used by <c>dp-live-waveform.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Starts microphone capture while <c>true</c>.</summary>
    [Parameter]
    public bool Active { get; set; }

    /// <summary>The current recording state; bind it to mirror <see cref="RecordingChanged"/>.</summary>
    [Parameter]
    public bool IsRecording { get; set; }

    /// <summary>Raised when capture starts or stops.</summary>
    [Parameter]
    public EventCallback<bool> RecordingChanged { get; set; }

    /// <summary>Any CSS color for the bars; the computed text color is used when omitted.</summary>
    [Parameter]
    public string? Color { get; set; }

    /// <summary>Bar width in CSS pixels, <c>3</c> by default.</summary>
    [Parameter]
    public double BarWidth { get; set; } = 3;

    /// <summary>Gap between bars in CSS pixels, <c>1</c> by default.</summary>
    [Parameter]
    public double BarGap { get; set; } = 1;

    /// <summary>The minimum bar height in CSS pixels, <c>4</c> by default.</summary>
    [Parameter]
    public double BarHeight { get; set; } = 4;

    /// <summary>Fixed number of bars; <c>0</c> (the default) fits as many as the width allows.</summary>
    [Parameter]
    public int BarCount { get; set; }

    /// <summary>Shows the microphone toggle button, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowMicrophone { get; set; } = true;

    /// <summary>Raised with the current bar levels (each in <c>[0, 1]</c>) at about 10 Hz.</summary>
    [Parameter]
    public EventCallback<double[]> LevelsChanged { get; set; }

    /// <summary>Accessible name of the visualizer; localizes to "Live audio waveform" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The levels of the last report; empty before the first frame.</summary>
    public IReadOnlyList<double> Levels { get; private set; } = [];

    /// <summary>Whether microphone capture is active.</summary>
    public bool IsActive => _isRecording;

    /// <summary>
    /// Whether the browser exposes <c>getUserMedia</c>; <c>null</c> until the module has probed the
    /// environment.
    /// </summary>
    public bool? IsSupported => _isSupported;

    /// <summary>The last permission or device error, if any.</summary>
    public string? ErrorMessage => _error;

    /// <inheritdoc />
    protected override string SlotName => "live-waveform";

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Live audio waveform");

    private string? DataState => _isSupported == false
        ? "unsupported"
        : _error is not null
            ? "error"
            : _isRecording
                ? "recording"
                : "idle";

    private string? Classes => MergeClass(
        "cn-live-waveform relative flex w-full items-center gap-2 overflow-hidden rounded-md border border-border bg-muted/40 p-2");

    private string? RootStyle => StyleWith("min-height: 64px");

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _lastActiveParameter = Active;
        _desiredActive = Active || IsRecording;
        _isRecording = IsRecording;
        _lastRecordingParameter = IsRecording;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Active != _lastActiveParameter)
        {
            _lastActiveParameter = Active;
            _desiredActive = Active;
        }

        if (IsRecording != _lastRecordingParameter)
        {
            _lastRecordingParameter = IsRecording;
            _isRecording = IsRecording;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        await BindAsync();

        if (_desiredActive)
        {
            await EnsureStartedAsync();
        }
        else if (_started)
        {
            await EnsureStoppedAsync();
        }
    }

    /// <summary>Starts microphone capture.</summary>
    public async Task StartAsync()
    {
        if (_disposed)
        {
            return;
        }

        _desiredActive = true;
        _lastActiveParameter = Active;
        await InvokeAsync(StateHasChanged);
        await EnsureStartedAsync();
    }

    /// <summary>Stops microphone capture and releases the device.</summary>
    public async Task StopAsync()
    {
        if (_disposed)
        {
            return;
        }

        _desiredActive = false;
        await EnsureStoppedAsync();
        await InvokeAsync(StateHasChanged);
    }

    private async Task BindAsync()
    {
        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindLiveWaveform", _root, _self, new
            {
                color = Color,
                barWidth = BarWidth,
                barGap = BarGap,
                barHeight = BarHeight,
                barCount = BarCount,
                reportLevels = LevelsChanged.HasDelegate,
            });
            _bound = true;
            _boundSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    private async Task EnsureStartedAsync()
    {
        if (_started || _starting || _disposed)
        {
            return;
        }

        if (!_bound || _module is null)
        {
            return;
        }

        _starting = true;
        try
        {
            var started = await _module.InvokeAsync<bool>("startLiveWaveform", _root);
            if (started)
            {
                _started = true;
                _isRecording = true;
                await RecordingChanged.InvokeAsync(true);
            }
            else
            {
                _desiredActive = false;
                _error ??= ShadcnLocalizer.Get("Microphone is not available");
            }
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _desiredActive = false;
        }
        finally
        {
            _starting = false;
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task EnsureStoppedAsync()
    {
        if (!_started && !_isRecording)
        {
            return;
        }

        _started = false;
        var changed = _isRecording;
        _isRecording = false;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "stopLiveWaveform", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        if (changed)
        {
            await RecordingChanged.InvokeAsync(false);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task HandleMicrophoneClickAsync()
    {
        if (_isRecording)
        {
            await StopAsync();
        }
        else
        {
            await StartAsync();
        }
    }

    /// <summary>The module's support probe, sent once when it binds.</summary>
    /// <param name="supported">Whether <c>getUserMedia</c> and <c>AudioContext</c> are available.</param>
    [JSInvokable]
    public async Task OnSupport(bool supported)
    {
        if (_disposed)
        {
            return;
        }

        _isSupported = supported;
        if (!supported)
        {
            _error = ShadcnLocalizer.Get("Live waveform is not supported in this browser");
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's capture state report.</summary>
    /// <param name="recording">Whether the microphone stream is active.</param>
    [JSInvokable]
    public async Task OnRecording(bool recording)
    {
        if (_disposed)
        {
            return;
        }

        var changed = _isRecording != recording;
        _isRecording = recording;
        _started = recording;
        if (recording)
        {
            _desiredActive = true;
            _error = null;
        }
        else
        {
            _desiredActive = false;
        }

        if (changed)
        {
            await RecordingChanged.InvokeAsync(recording);
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's level report (about 10 Hz, only when subscribed).</summary>
    /// <param name="levels">One value in <c>[0, 1]</c> per bar.</param>
    [JSInvokable]
    public async Task OnLevels(double[]? levels)
    {
        if (_disposed)
        {
            return;
        }

        var values = levels ?? [];
        Levels = values;
        await LevelsChanged.InvokeAsync(values);
    }

    /// <summary>The module's permission or device error report.</summary>
    /// <param name="message">A human-readable message.</param>
    [JSInvokable]
    public async Task OnError(string? message)
    {
        if (_disposed)
        {
            return;
        }

        _error = string.IsNullOrWhiteSpace(message)
            ? ShadcnLocalizer.Get("Microphone is not available")
            : message;
        _isRecording = false;
        _desiredActive = false;
        _started = false;
        await InvokeAsync(StateHasChanged);
    }

    private string BuildSignature() => string.Concat(
        Color ?? string.Empty,
        "|", BarWidth.ToString("0.###", CultureInfo.InvariantCulture),
        "|", BarGap.ToString("0.###", CultureInfo.InvariantCulture),
        "|", BarHeight.ToString("0.###", CultureInfo.InvariantCulture),
        "|", BarCount.ToString(CultureInfo.InvariantCulture),
        "|", LevelsChanged.HasDelegate ? '1' : '0');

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
                await ShadcnJs.InvokeVoidAsync(_module, "stopLiveWaveform", _root);
                await ShadcnJs.InvokeVoidAsync(_module, "unbindLiveWaveform", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }
}
