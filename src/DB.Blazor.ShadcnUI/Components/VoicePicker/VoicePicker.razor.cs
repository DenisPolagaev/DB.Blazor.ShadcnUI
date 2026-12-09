using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// ElevenLabs <c>VoicePicker</c>: a listbox of speech-synthesis voices with an optional spoken
/// preview.
/// </summary>
/// <remarks>
/// <para>
/// When <see cref="Voices"/> is omitted the list comes from
/// <c>speechSynthesis.getVoices()</c> through <c>dp-voice.js</c>; the module also subscribes to
/// <c>voiceschanged</c>, because Chromium populates the list asynchronously after the first call.
/// </para>
/// <para>
/// <see cref="PreviewAsync"/> speaks a short sample with the selected voice. Browsers without the
/// Speech Synthesis API leave the list usable and report the missing preview through
/// <see cref="PreviewStatus"/> instead of throwing.
/// </para>
/// </remarks>
public partial class VoicePicker : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-voice.js";

    private readonly string _listId = ShadcnId.New("voice-picker-list");

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<VoicePicker>? _self;
    private IReadOnlyList<VoiceOption> _loadedVoices = [];
    private bool _open;
    private bool _bound;
    private bool _loaded;
    private bool _previewing;
    private bool _disposed;
    private string? _previewStatus;

    /// <summary>Injected JS runtime used by <c>dp-voice.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The selected voice id (or name), or <c>null</c> when nothing is selected.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Raised with the selected voice id.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>
    /// The voices to offer. When omitted (or <c>null</c>) the component loads the browser voices
    /// from <c>speechSynthesis.getVoices()</c>.
    /// </summary>
    [Parameter]
    public IReadOnlyList<VoiceOption>? Voices { get; set; }

    /// <summary>Shows a preview button on every item, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowPreview { get; set; } = true;

    /// <summary>The text spoken by <see cref="PreviewAsync"/>; a short built-in sample when omitted.</summary>
    [Parameter]
    public string? PreviewText { get; set; }

    /// <summary>Accessible name of the picker; localizes to "Voice picker" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Disables the trigger, selection and preview.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Keeps the list browsable but rejects a new selection.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Native form field name; a hidden input submits the selected voice id.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Explicit id of the trigger button; needed by a <c>FieldLabel For</c>.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Marks the trigger <c>aria-required</c> and the hidden form value required.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>The voices currently offered: <see cref="Voices"/> or the browser list.</summary>
    public IReadOnlyList<VoiceOption> EffectiveVoices => Voices ?? _loadedVoices;

    /// <summary>The voice matching <see cref="Value"/>, or <c>null</c> when nothing matches.</summary>
    public VoiceOption? SelectedVoice => EffectiveVoices.FirstOrDefault(voice =>
        string.Equals(voice.Id, Value, StringComparison.Ordinal)
        || string.Equals(voice.Name, Value, StringComparison.Ordinal));

    /// <summary>Whether the list is open.</summary>
    public bool IsOpen => _open;

    /// <summary>The last preview result or limitation, if any.</summary>
    public string? PreviewStatus => _previewStatus;

    /// <inheritdoc />
    protected override string SlotName => "voice-picker";

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Voice picker");

    private string TriggerLabel => SelectedVoice?.Name ?? ShadcnLocalizer.Get("Select a voice…");

    private string? Classes => MergeClass("cn-voice-picker relative flex w-full flex-col gap-1");

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes => FormAttributeSplat.Root(AdditionalAttributes);

    private const string TriggerClasses =
        "cn-voice-picker-trigger flex h-9 w-full items-center justify-between gap-2 rounded-md border border-input bg-background px-3 text-sm shadow-xs outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50";

    private string? ItemClasses(VoiceOption voice) => Cx(
        "cn-voice-picker-item flex w-full cursor-pointer items-center gap-2 rounded-sm px-2 py-1.5 text-sm outline-none",
        string.Equals(voice.Id, SelectedVoice?.Id, StringComparison.Ordinal)
            ? "bg-accent text-accent-foreground"
            : "hover:bg-muted focus-visible:bg-muted");

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (!_bound)
        {
            try
            {
                _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
                _self ??= DotNetObjectReference.Create(this);
                await ShadcnJs.InvokeVoidAsync(_module, "bindVoicePicker", _root, _self);
                _bound = true;
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        if (!_loaded && Voices is null)
        {
            _loaded = true;
            await RefreshAsync();
        }
    }

    /// <summary>Reloads the browser voice list.</summary>
    public async Task RefreshAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            var voices = await _module.InvokeAsync<VoiceOption[]?>("listSpeechVoices");
            _loadedVoices = voices ?? [];
            _previewStatus = _loadedVoices.Count == 0
                ? ShadcnLocalizer.Get("No voices available")
                : null;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Speaks a sample with <paramref name="voice"/>.</summary>
    /// <param name="voice">The voice to preview.</param>
    public async Task PreviewAsync(VoiceOption voice)
    {
        if (_disposed || Disabled || voice is null)
        {
            return;
        }

        _previewing = true;
        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            var spoken = await _module.InvokeAsync<bool>(
                "speakVoicePreview",
                voice.Name,
                PreviewText,
                voice.Lang);
            _previewStatus = spoken ? null : ShadcnLocalizer.Get("Preview is not supported in this browser");
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _previewStatus = ShadcnLocalizer.Get("Preview is not supported in this browser");
        }
        finally
        {
            _previewing = false;
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's <c>voiceschanged</c> notification.</summary>
    [JSInvokable]
    public async Task OnVoicesChanged()
    {
        if (_disposed || Voices is not null)
        {
            return;
        }

        await RefreshAsync();
    }

    private async Task ToggleOpenAsync()
    {
        if (Disabled)
        {
            return;
        }

        _open = !_open;
        if (_open && Voices is null && !_loaded)
        {
            _loaded = true;
            await RefreshAsync();
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task SelectVoiceAsync(VoiceOption voice)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        Value = voice.Id;
        _open = false;
        await ValueChanged.InvokeAsync(voice.Id);
        await InvokeAsync(StateHasChanged);
    }

    private async Task HandlePreviewClickAsync(VoiceOption voice)
    {
        await PreviewAsync(voice);
    }

    private Task HandleItemKeyDownAsync(VoiceOption voice, KeyboardEventArgs args) =>
        args.Key is "Enter" or " " or "Spacebar" ? SelectVoiceAsync(voice) : Task.CompletedTask;

    private Task HandleTriggerKeyDownAsync(KeyboardEventArgs args) =>
        args.Key == "Escape" && _open ? CloseAsync() : Task.CompletedTask;

    private async Task CloseAsync()
    {
        _open = false;
        await InvokeAsync(StateHasChanged);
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
                await ShadcnJs.InvokeVoidAsync(_module, "unbindVoicePicker", _root);
                await ShadcnJs.InvokeVoidAsync(_module, "stopVoicePreview");
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }
}
