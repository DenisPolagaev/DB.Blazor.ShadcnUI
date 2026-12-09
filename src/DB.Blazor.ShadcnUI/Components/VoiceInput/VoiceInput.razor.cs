using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// ElevenLabs <c>VoiceButton</c> + <c>MicSelector</c> + <c>SpeechInput</c> combined into one
/// dictation field.
/// </summary>
/// <remarks>
/// <para>
/// <c>dp-voice.js</c> wraps the Web Speech API (<c>SpeechRecognition</c>, with the
/// <c>webkit</c>-prefixed constructor) and reports final and interim transcripts. Final text is
/// appended to <see cref="Value"/>; interim text only drives the live preview, so a bound form
/// value never receives a half-recognized word.
/// </para>
/// <para>
/// A browser without the recognition API is handled as a state, not an exception:
/// <see cref="IsSupported"/> becomes <c>false</c>, the root carries
/// <c>data-unsupported="true"</c> and <see cref="StartAsync"/> reports through <see cref="Error"/>.
/// Microphone labels stay empty until the browser grants the microphone permission; the device list
/// still refreshes (with generic labels) through <c>enumerateDevices</c>.
/// </para>
/// </remarks>
public partial class VoiceInput : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-voice.js";

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<VoiceInput>? _self;
    private string? _boundSignature;
    private IReadOnlyList<VoiceInputDevice> _devices = [];
    private string? _selectedDevice;
    private string? _interim;
    private string? _error;
    private bool? _isSupported;
    private bool _isListening;
    private bool _lastListeningParameter;
    private bool _bound;
    private bool _probed;
    private bool _disposed;

    /// <summary>Injected JS runtime used by <c>dp-voice.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The committed transcript.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Raised when the committed transcript changes.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Whether recognition is currently listening; bind it to mirror <see cref="ListeningChanged"/>.</summary>
    [Parameter]
    public bool Listening { get; set; }

    /// <summary>Raised when recognition starts or stops.</summary>
    [Parameter]
    public EventCallback<bool> ListeningChanged { get; set; }

    /// <summary>The BCP-47 recognition language, for example <c>en-US</c>; the browser default when omitted.</summary>
    [Parameter]
    public string? Language { get; set; }

    /// <summary>Keeps recognizing after the first phrase.</summary>
    [Parameter]
    public bool Continuous { get; set; }

    /// <summary>Reports interim hypotheses to <see cref="TranscriptChanged"/>.</summary>
    [Parameter]
    public bool InterimResults { get; set; }

    /// <summary>Shows the microphone device selector, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowMicSelector { get; set; } = true;

    /// <summary>Accessible name of the control; localizes to "Voice input" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Disables the microphone button and the device selector.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Keeps the transcript visible but prevents starting recognition.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Native form field name; a hidden input submits the committed transcript.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Explicit id of the root element; needed by a <c>FieldLabel For</c>.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Marks the microphone button <c>aria-required</c> and the hidden form value required.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>Starts speech recognition.</summary>
    public async Task StartAsync()
    {
        if (_disposed || IsLocked)
        {
            return;
        }

        await BindAsync();

        if (!_bound || _module is null)
        {
            return;
        }

        try
        {
            var started = await _module.InvokeAsync<bool>("startVoiceInput", _root);
            if (started)
            {
                await SetListeningAsync(true);
            }
            else
            {
                _error ??= ShadcnLocalizer.Get("Speech recognition is not supported in this browser");
                await InvokeAsync(StateHasChanged);
            }
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    /// <summary>Stops speech recognition.</summary>
    public async Task StopAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "stopVoiceInput", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await SetListeningAsync(false);
    }

    /// <summary>Raised with the final or interim transcript (bound to <see cref="TranscriptChanged"/>).</summary>
    [Parameter]
    public EventCallback<string?> TranscriptChanged { get; set; }

    /// <summary>Raised with the reason when recognition cannot start or fails.</summary>
    [Parameter]
    public EventCallback<Exception> Error { get; set; }

    /// <summary>The microphones reported by <c>enumerateDevices</c>.</summary>
    public IReadOnlyList<VoiceInputDevice> Devices => _devices;

    /// <summary>The selected microphone device id, or <c>null</c> for the browser default.</summary>
    public string? SelectedDevice => _selectedDevice;

    /// <summary>The interim (not yet committed) transcript.</summary>
    public string? InterimTranscript => _interim;

    /// <summary>The committed and interim text shown by the transcript slot.</summary>
    public string Transcript => string.Join(
        " ",
        new[] { Value, _interim }.Where(part => !string.IsNullOrWhiteSpace(part))).Trim();

    /// <summary>Whether recognition is currently listening.</summary>
    public bool IsListening => _isListening;

    /// <summary>Whether the browser exposes the Web Speech recognition API; <c>null</c> until probed.</summary>
    public bool? IsSupported => _isSupported;

    /// <summary>The last recognition error, if any.</summary>
    public string? ErrorMessage => _error;

    /// <inheritdoc />
    protected override string SlotName => "voice-input";

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Start listening");

    private string? Classes => MergeClass(
        "cn-voice-input flex w-full flex-col gap-1 rounded-md border border-input bg-background p-2");

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> and <c>Id</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes
    {
        get
        {
            var attributes = FormAttributeSplat.Root(AdditionalAttributes);
            return Id is null ? attributes : FormAttributeSplat.Without(attributes, "id");
        }
    }

    private bool IsLocked => Disabled || ReadOnly;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _isListening = Listening;
        _lastListeningParameter = Listening;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Listening != _lastListeningParameter)
        {
            _lastListeningParameter = Listening;
            _isListening = Listening;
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

        if (!_probed && _bound && _module is not null)
        {
            _probed = true;
            await ProbeAsync();
        }
    }

    private async Task BindAsync()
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
            await ShadcnJs.InvokeVoidAsync(_module, "bindVoiceInput", _root, _self, new
            {
                language = Language,
                continuous = Continuous,
                interimResults = InterimResults,
                deviceId = _selectedDevice,
            });
            _bound = true;
            _boundSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    private async Task ProbeAsync()
    {
        if (_module is null)
        {
            return;
        }

        try
        {
            var support = await _module.InvokeAsync<VoiceSupport?>("getVoiceSupport");
            _isSupported = support?.SpeechRecognition ?? false;
            if (_isSupported == false)
            {
                _error = ShadcnLocalizer.Get("Speech recognition is not supported in this browser");
            }

            if (ShowMicSelector && support?.MediaDevices != false)
            {
                var devices = await _module.InvokeAsync<VoiceInputDevice[]?>("listMicrophones");
                _devices = devices ?? [];
            }
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task HandleButtonClickAsync()
    {
        if (_isListening)
        {
            await StopAsync();
        }
        else
        {
            await StartAsync();
        }
    }

    private async Task HandleDeviceChangeAsync(ChangeEventArgs args)
    {
        _selectedDevice = args.Value?.ToString();
        if (string.IsNullOrWhiteSpace(_selectedDevice))
        {
            _selectedDevice = null;
        }

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "setVoiceInputDevice", _root, _selectedDevice);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task SetListeningAsync(bool listening)
    {
        if (_isListening == listening)
        {
            return;
        }

        _isListening = listening;
        await ListeningChanged.InvokeAsync(listening);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's transcript report.</summary>
    /// <param name="text">The recognized text chunk, or <c>null</c> to clear the interim text.</param>
    /// <param name="isFinal">Whether the chunk is final and belongs in <see cref="Value"/>.</param>
    [JSInvokable]
    public async Task OnTranscript(string? text, bool isFinal)
    {
        if (_disposed)
        {
            return;
        }

        if (isFinal)
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                Value = string.Join(
                    " ",
                    new[] { Value, text }.Where(part => !string.IsNullOrWhiteSpace(part))).Trim();
                _interim = null;
                await ValueChanged.InvokeAsync(Value);
            }
        }
        else
        {
            _interim = string.IsNullOrWhiteSpace(text) ? null : text;
        }

        await TranscriptChanged.InvokeAsync(Transcript);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's listening-state report.</summary>
    /// <param name="listening">Whether recognition is running.</param>
    [JSInvokable]
    public Task OnListening(bool listening) => SetListeningAsync(listening);

    /// <summary>The module's recognition error report.</summary>
    /// <param name="message">A human-readable reason.</param>
    [JSInvokable]
    public async Task OnError(string? message)
    {
        if (_disposed)
        {
            return;
        }

        _error = string.IsNullOrWhiteSpace(message)
            ? ShadcnLocalizer.Get("Speech recognition failed")
            : message;
        var wasListening = _isListening;
        _isListening = false;
        await Error.InvokeAsync(new InvalidOperationException(_error));
        if (wasListening)
        {
            await ListeningChanged.InvokeAsync(false);
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's support probe.</summary>
    /// <param name="support">The APIs available in the browser.</param>
    [JSInvokable]
    public async Task OnSupport(VoiceSupport? support)
    {
        if (_disposed)
        {
            return;
        }

        _isSupported = support?.SpeechRecognition ?? false;
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's microphone enumeration result.</summary>
    /// <param name="devices">The available audio input devices.</param>
    [JSInvokable]
    public async Task OnDevices(VoiceInputDevice[]? devices)
    {
        if (_disposed)
        {
            return;
        }

        _devices = devices ?? [];
        await InvokeAsync(StateHasChanged);
    }

    private string BuildSignature() => string.Concat(
        Language ?? string.Empty,
        "|", Continuous ? '1' : '0',
        InterimResults ? '1' : '0',
        "|", _selectedDevice ?? string.Empty);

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
                await ShadcnJs.InvokeVoidAsync(_module, "stopVoiceInput", _root);
                await ShadcnJs.InvokeVoidAsync(_module, "unbindVoiceInput", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }
}
