using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>SignaturePad</c> (ReUI): a pointer-drawn signature field whose bound value is the
/// exported PNG data URL.
/// </summary>
/// <remarks>
/// <para>
/// <c>dp-signature.js</c> owns the canvas: device-pixel-ratio sizing, pointer capture, smoothed
/// strokes, the undo stack and the <c>toDataURL</c> export. The module reports one value per
/// finished stroke (and on clear/undo) through <see cref="OnChanged"/>; it never reports the
/// intermediate pointer samples. <see cref="Value"/> is therefore an ordinary form value that can
/// be posted with the rest of the model.
/// </para>
/// <para>
/// <see cref="Disabled"/> skips the module entirely (no import on a locked field); an existing
/// value is rendered as an image instead. <see cref="ReadOnly"/> still paints the value through the
/// module but rejects every gesture.
/// </para>
/// </remarks>
public partial class SignaturePad : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-signature.js";

    private readonly EditContextValidationWatcher _validationWatcher;
    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<SignaturePad>? _self;
    private string? _boundSignature;
    private string? _lastSeenValue;
    private string? _lastNotified;
    private string? _pendingValue;
    private bool _hasPendingValue;
    private bool _bound;
    private bool _disposed;

    /// <summary>Creates the pad and its validation-state watcher.</summary>
    public SignaturePad()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>Injected JS runtime used by <c>dp-signature.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to report edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The signature as a data URL; <c>null</c> (or empty) means "not signed".</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Value change callback with the exported data URL, or <c>null</c> after a clear.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages when the pad is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Any CSS color for the ink; <c>#000</c> by default.</summary>
    [Parameter]
    public string StrokeColor { get; set; } = "#000";

    /// <summary>Ink width in CSS pixels; <c>2</c> by default.</summary>
    [Parameter]
    public double StrokeWidth { get; set; } = 2;

    /// <summary>The canvas background, <c>transparent</c> by default. It is also baked into exports.</summary>
    [Parameter]
    public string BackgroundColor { get; set; } = "transparent";

    /// <summary>Disables drawing and both buttons, and skips the JS module.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Paints the existing signature but blocks drawing and the commands.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Shows the clear button (a data-slot <c>signature-clear</c> button).</summary>
    [Parameter]
    public bool ShowClear { get; set; } = true;

    /// <summary>Shows the undo button (a data-slot <c>signature-undo</c> button).</summary>
    [Parameter]
    public bool ShowUndo { get; set; } = true;

    /// <summary>Accessible name of the drawing surface; localizes to "Signature pad" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Native form field name; a hidden input submits the exported data URL.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Explicit id of the drawing canvas; needed by a <c>FieldLabel For</c>.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Marks the canvas <c>aria-required</c> and the hidden form value required.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>The pad height in CSS pixels; <c>160</c> by default.</summary>
    [Parameter]
    public int Height { get; set; } = 160;

    /// <inheritdoc />
    protected override string SlotName => "signature-pad";

    private bool IsEmpty => string.IsNullOrEmpty(Value);

    private bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    private bool ControlsDisabled => Disabled || ReadOnly;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Signature pad");

    private string DescriptionId => $"{ElementId}-status";

    private string StatusText => IsEmpty
        ? ShadcnLocalizer.Get("Empty")
        : ReadOnly
            ? ShadcnLocalizer.Get("Signed, read only")
            : ShadcnLocalizer.Get("Signed");

    private string? Classes => MergeClass(
        "cn-signature-pad relative w-full overflow-hidden rounded-md border border-input bg-background data-disabled:opacity-60 data-readonly:cursor-default");

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes => FormAttributeSplat.Root(AdditionalAttributes);

    private string? RootStyle => StyleWith($"height: {Height.ToString(CultureInfo.InvariantCulture)}px");

    private string CanvasStyle =>
        $"background-color: {EffectiveBackgroundColor}; cursor: {Cursor}";

    private string EffectiveBackgroundColor =>
        string.IsNullOrWhiteSpace(BackgroundColor) ? "transparent" : BackgroundColor;

    private double EffectiveStrokeWidth =>
        double.IsFinite(StrokeWidth) && StrokeWidth > 0 ? StrokeWidth : 2;

    private string EffectiveStrokeColor =>
        string.IsNullOrWhiteSpace(StrokeColor) ? "#000" : StrokeColor;

    private string Cursor => ControlsDisabled ? "default" : "crosshair";

    /// <inheritdoc />
    protected override void OnInitialized() => _lastSeenValue = Value;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);

        if (!string.Equals(Value, _lastSeenValue, StringComparison.Ordinal))
        {
            _lastSeenValue = Value;
            if (!string.Equals(Value, _lastNotified, StringComparison.Ordinal))
            {
                _pendingValue = Value;
                _hasPendingValue = true;
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (Disabled)
        {
            await DetachAsync();
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            await ApplyPendingValueAsync();
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindSignaturePad", _root, _self, new
            {
                value = Value,
                strokeColor = EffectiveStrokeColor,
                strokeWidth = EffectiveStrokeWidth,
                backgroundColor = EffectiveBackgroundColor,
                disabled = Disabled,
                readOnly = ReadOnly,
            });
            _bound = true;
            _boundSignature = signature;
            _hasPendingValue = false;
            _pendingValue = null;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    /// <summary>Clears the ink, the history and the bound value.</summary>
    public async Task ClearAsync()
    {
        if (_disposed || Disabled || ReadOnly)
        {
            return;
        }

        var changed = !IsEmpty;
        Value = null;
        _lastSeenValue = null;
        _lastNotified = null;
        _pendingValue = null;
        _hasPendingValue = false;

        if (changed)
        {
            await ValueChanged.InvokeAsync(null);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        }

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "clearSignature", _root, false);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Removes the last stroke (or the loaded baseline image) and reports the new value.</summary>
    public async Task UndoAsync()
    {
        if (_disposed || Disabled || ReadOnly)
        {
            return;
        }

        string? value = null;
        var handled = false;

        if (_bound && _module is not null)
        {
            try
            {
                value = await _module.InvokeAsync<string?>("undoSignature", _root, false);
                handled = true;
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        if (!handled)
        {
            return;
        }

        await ApplyValueAsync(value);
    }

    /// <summary>Exports the current ink (or the loaded baseline) as a data URL.</summary>
    /// <param name="type">The MIME type, <c>image/png</c> by default.</param>
    /// <returns>The data URL, or <c>null</c> when the pad is empty or the export is unavailable.</returns>
    public async Task<string?> ToDataUrlAsync(string type = "image/png")
    {
        if (_disposed)
        {
            return null;
        }

        var mime = string.IsNullOrWhiteSpace(type) ? "image/png" : type;

        if (_bound && _module is not null)
        {
            try
            {
                var exported = await _module.InvokeAsync<string?>("exportSignatureData", _root, mime);
                return string.IsNullOrEmpty(exported) ? null : exported;
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
                return null;
            }
        }

        return mime == "image/png" && !string.IsNullOrEmpty(Value) ? Value : null;
    }

    /// <summary>Replaces the signature (and the undo history) from a data URL or <c>null</c>.</summary>
    /// <param name="value">A data URL to display, or <c>null</c>/empty to clear the pad.</param>
    public async Task SetValueAsync(string? value)
    {
        if (_disposed)
        {
            return;
        }

        var changed = !string.Equals(Value, value, StringComparison.Ordinal);
        Value = value;
        _lastSeenValue = value;
        _lastNotified = value;
        _pendingValue = null;
        _hasPendingValue = false;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "setSignatureValue", _root, value);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        if (changed)
        {
            await ValueChanged.InvokeAsync(value);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The module's value entry point: one call per finished stroke, clear or undo.</summary>
    /// <param name="value">The exported PNG data URL, or <c>null</c> for an empty pad.</param>
    [JSInvokable]
    public Task OnChanged(string? value) => ApplyValueAsync(value);

    private Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return Task.CompletedTask;
        }

        if ((args.CtrlKey || args.MetaKey) && string.Equals(args.Key, "z", StringComparison.OrdinalIgnoreCase))
        {
            return UndoAsync();
        }

        return args.Key is "Delete" or "Backspace" ? ClearAsync() : Task.CompletedTask;
    }

    private async Task ApplyPendingValueAsync()
    {
        if (!_hasPendingValue || _module is null)
        {
            return;
        }

        var value = _pendingValue;
        _hasPendingValue = false;
        _pendingValue = null;

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "setSignatureValue", _root, value);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private async Task ApplyValueAsync(string? value)
    {
        if (_disposed)
        {
            return;
        }

        var changed = !string.Equals(Value, value, StringComparison.Ordinal);
        Value = value;
        _lastSeenValue = value;
        _lastNotified = value;
        _pendingValue = null;
        _hasPendingValue = false;

        if (changed)
        {
            await ValueChanged.InvokeAsync(value);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        }

        await InvokeAsync(StateHasChanged);
    }

    private string BuildSignature() =>
        string.Concat(
            EffectiveStrokeColor,
            "|", EffectiveStrokeWidth.ToString("0.###", CultureInfo.InvariantCulture),
            "|", EffectiveBackgroundColor,
            "|", Disabled ? '1' : '0',
            ReadOnly ? '1' : '0');

    private async Task DetachAsync()
    {
        if (!_bound || _module is null)
        {
            return;
        }

        _bound = false;
        _boundSignature = null;
        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindSignaturePad", _root);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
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
        await DetachAsync();
        _self?.Dispose();
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
