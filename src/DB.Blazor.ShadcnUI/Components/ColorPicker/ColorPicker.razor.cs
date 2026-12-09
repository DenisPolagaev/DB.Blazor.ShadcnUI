using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A shadcn-style color picker: a trigger that shows the current swatch and value, and a popover with a
/// saturation/brightness area, hue and alpha sliders, hex/RGB fields, preset swatches and the native
/// EyeDropper when the browser has one.
/// </summary>
/// <remarks>
/// <para>
/// The value is the formatted string in <see cref="Format"/> (<c>hex</c>, <c>rgb</c>, <c>hsl</c> or
/// <c>oklch</c>), not an internal color object, so it can be bound to a normal form field. The color
/// math lives in the public <see cref="ColorValue"/> helper, so a host can convert, parse and format
/// without rendering the component.
/// </para>
/// <para>
/// The saturation/brightness area is the only part that needs JavaScript (pointer dragging and the
/// EyeDropper API); hue, alpha and all fields are ordinary HTML controls, so keyboard interaction and
/// form submission work without the module.
/// </para>
/// </remarks>
public partial class ColorPicker : ShadcnComponent, IAsyncDisposable
{
    /// <summary>The library-relative path of the pointer/eye-dropper module.</summary>
    internal const string ColorPickerModulePath = "./_content/DB.Blazor.ShadcnUI/dp-color-picker.js";

    private static readonly string[] DefaultSwatches =
    [
        "#ef4444", "#f97316", "#eab308", "#22c55e", "#06b6d4", "#3b82f6",
        "#8b5cf6", "#d946ef", "#ec4899", "#0f172a", "#64748b", "#ffffff",
    ];

    private ColorRgb _rgb = new(0, 0, 0, 1);
    private bool _hasColor = true;
    private bool _open;
    private double _hue;
    private double _saturation;
    private double _brightness = 100;
    private string? _lastNotified;
    private string? _lastSeenValue;
    private string? _hexDraft;
    private bool? _eyeDropperSupported;
    private bool _bound;
    private bool _importFailed;
    private ElementReference _area;
    private Popover? _popover;
    private DotNetObjectReference<ColorPicker>? _self;
    private IJSObjectReference? _module;

    /// <summary>JS runtime used by the optional pointer/eye-dropper module.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to report edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>
    /// The value as a string in <see cref="Format"/>; <c>#000000</c> by default, <c>null</c> for no
    /// color (the trigger then shows <see cref="Placeholder"/>).
    /// </summary>
    [Parameter]
    public string? Value { get; set; } = "#000000";

    /// <summary>Value change callback with the formatted string.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>The format written to <see cref="Value"/>: <c>hex</c> (default), <c>rgb</c>, <c>hsl</c> or <c>oklch</c>.</summary>
    [Parameter]
    public string Format { get; set; } = "hex";

    /// <summary>Disables the trigger and every control.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Keeps the picker open, but every control is read-only.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Writes and edits alpha; when false the color is always opaque.</summary>
    [Parameter]
    public bool ShowAlpha { get; set; }

    /// <summary>Shows the hex and RGB fields.</summary>
    [Parameter]
    public bool ShowInput { get; set; } = true;

    /// <summary>Shows the preset swatches.</summary>
    [Parameter]
    public bool ShowSwatches { get; set; } = true;

    /// <summary>Shows the EyeDropper button when the browser supports the API.</summary>
    [Parameter]
    public bool ShowEyeDropper { get; set; } = true;

    /// <summary>Trigger text while <see cref="Value"/> is <c>null</c> or empty.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Accessible label of the trigger button.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Native form field name; a hidden input submits the formatted value.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Explicit id of the trigger button; needed by a <c>FieldLabel For</c>.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Marks the trigger <c>aria-required</c> and the hidden form value required.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>Expression for validation messages when the picker is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>The preset swatches; a small Tailwind palette when not set.</summary>
    [Parameter]
    public IReadOnlyList<string>? Swatches { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "color-picker";

    private string TriggerId => Id ?? $"{ElementId}-trigger";

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes => FormAttributeSplat.Root(AdditionalAttributes);

    private IReadOnlyList<string> EffectiveSwatches => Swatches ?? DefaultSwatches;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.L("ColorPicker");

    private bool Invalid =>
        ValueExpression is not null &&
        CurrentEditContext is not null &&
        CurrentEditContext.GetValidationMessages(FieldIdentifier.Create(ValueExpression)).Any();

    private string? CurrentText => _hasColor ? ColorValue.Format(_rgb, Format) : null;

    private string HexText => _hasColor ? ColorValue.RgbToHex(_rgb) : string.Empty;

    private string RedText => ((int)Math.Round(_rgb.R)).ToString(CultureInfo.InvariantCulture);

    private string GreenText => ((int)Math.Round(_rgb.G)).ToString(CultureInfo.InvariantCulture);

    private string BlueText => ((int)Math.Round(_rgb.B)).ToString(CultureInfo.InvariantCulture);

    private string HueText => ((int)Math.Round(_hue)).ToString(CultureInfo.InvariantCulture);

    private string BrightnessText => ((int)Math.Round(_brightness)).ToString(CultureInfo.InvariantCulture);

    private string AlphaText => ((int)Math.Round(_rgb.A * 100)).ToString(CultureInfo.InvariantCulture);

    private string AreaValueText => ShadcnLocalizer.Format(
        "SaturationBrightness",
        (int)Math.Round(_saturation),
        (int)Math.Round(_brightness));

    private string? Classes => MergeClass("cn-color-picker relative inline-flex w-fit flex-col gap-2 data-disabled:opacity-50");

    private string? TriggerClasses => Cn.Merge(
        ButtonVariants.Get(ButtonVariant.Outline, ButtonSize.Default),
        "cn-color-picker-trigger w-[220px] justify-start gap-2 font-normal");

    private static string SwatchClasses =>
        "cn-color-picker-swatch size-4 shrink-0 rounded-[4px] border border-black/10 forced-color-adjust-none";

    private static string AreaClasses =>
        "cn-color-picker-area relative h-40 w-full cursor-crosshair touch-none overflow-hidden rounded-md outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50 data-disabled:cursor-not-allowed";

    private string AreaStyle
    {
        get
        {
            var hue = ColorValue.HsvToRgb(_hue, 100, 100);
            return $"background-color: rgb({(int)Math.Round(hue.R)}, {(int)Math.Round(hue.G)}, {(int)Math.Round(hue.B)})";
        }
    }

    private string ThumbStyle
    {
        get
        {
            var left = _saturation.ToString("0.##", CultureInfo.InvariantCulture);
            var top = (100 - _brightness).ToString("0.##", CultureInfo.InvariantCulture);
            return $"left: {left}%; top: {top}%";
        }
    }

    private string HueThumbStyle =>
        $"left: {(_hue / 360 * 100).ToString("0.##", CultureInfo.InvariantCulture)}%";

    private string AlphaThumbStyle =>
        $"left: {(_rgb.A * 100).ToString("0.##", CultureInfo.InvariantCulture)}%";

    private string AlphaTrackStyle
    {
        get
        {
            var solid = $"rgb({(int)Math.Round(_rgb.R)}, {(int)Math.Round(_rgb.G)}, {(int)Math.Round(_rgb.B)})";
            return "background: linear-gradient(to right, transparent, " + solid + "), "
                + "repeating-conic-gradient(#ccc 0% 25%, #fff 0% 50%) 0% 50% / 8px 8px";
        }
    }

    private string SwatchStyle
    {
        get
        {
            if (!_hasColor)
            {
                return "background: linear-gradient(to top right, transparent calc(50% - 1px), #ef4444 calc(50% - 1px) calc(50% + 1px), transparent calc(50% + 1px))";
            }

            var rgba = $"rgba({(int)Math.Round(_rgb.R)}, {(int)Math.Round(_rgb.G)}, {(int)Math.Round(_rgb.B)}, {_rgb.A.ToString("0.##", CultureInfo.InvariantCulture)})";
            return _rgb.A < 1
                ? $"background: linear-gradient({rgba}, {rgba}), repeating-conic-gradient(#ccc 0% 25%, #fff 0% 50%) 0% 50% / 8px 8px"
                : $"background-color: {rgba}";
        }
    }

    private static string SwatchBackground(string swatch) =>
        ColorValue.TryParse(swatch, out var color) ? ColorValue.Format(color, "rgb") : "#000000";

    /// <inheritdoc />
    protected override void OnInitialized() => Adopt(Value);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!string.Equals(Value, _lastSeenValue, StringComparison.Ordinal))
        {
            if (!string.Equals(Value, _lastNotified, StringComparison.Ordinal))
            {
                Adopt(Value);
            }
            else
            {
                _lastSeenValue = Value;
            }
        }

        if (!ShowAlpha && _rgb.A < 1)
        {
            _rgb = _rgb with { A = 1 };
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_open || Disabled || ReadOnly)
        {
            _importFailed = false;
            if (_bound)
            {
                await DetachAsync();
            }

            return;
        }

        if (_bound || _importFailed)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ColorPickerModulePath);
            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindColorPicker", _area, _self);
            _bound = true;

            if (ShowEyeDropper && _eyeDropperSupported is null)
            {
                _eyeDropperSupported = await _module.InvokeAsync<bool>("isEyeDropperSupported");
                if (_eyeDropperSupported == true)
                {
                    StateHasChanged();
                }
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            _importFailed = true;
        }
    }

    private void Adopt(string? value)
    {
        _lastSeenValue = value;
        _hasColor = ColorValue.TryParse(value, out var color);
        _rgb = _hasColor ? (ShowAlpha ? color : color with { A = 1 }) : new ColorRgb(0, 0, 0, 1);
        _hexDraft = ColorValue.RgbToHex(_rgb);

        if (_hasColor)
        {
            var hsv = ColorValue.RgbToHsv(_rgb);
            _hue = hsv.H;
            _saturation = hsv.S;
            _brightness = Math.Max(hsv.V, 0.0001);
        }
        else
        {
            _hue = 0;
            _saturation = 0;
            _brightness = 100;
        }
    }

    private async Task ToggleAsync()
    {
        if (Disabled || _popover is null)
        {
            return;
        }

        _popover.SetAnchorId(TriggerId);
        if (_open)
        {
            await _popover.CloseAsync();
        }
        else
        {
            await _popover.ShowAsync();
        }
    }

    private async Task EmitAsync(ColorRgb color)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        color = ColorValue.Clamp(ShowAlpha ? color : color with { A = 1 });
        var next = ColorValue.Format(color, Format);
        _rgb = color;
        _hasColor = true;
        _hexDraft = ColorValue.RgbToHex(color);

        var hsv = ColorValue.RgbToHsv(color);
        // Achromatic colours (white, grey, black) have no hue. Keep the hue the user picked so the
        // hue slider does not snap back to 0 as soon as saturation reaches zero.
        if (hsv.S > 0)
        {
            _hue = hsv.H;
        }

        _saturation = hsv.S;
        _brightness = Math.Max(hsv.V, 0.0001);

        if (!string.Equals(next, _lastNotified, StringComparison.Ordinal))
        {
            _lastNotified = next;
            _lastSeenValue = next;
            Value = next;
            await ValueChanged.InvokeAsync(next);
            NotifyFieldChanged();
        }

        await InvokeAsync(StateHasChanged);
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    private async Task CommitHexAsync(ChangeEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var raw = args.Value?.ToString();
        if (!ColorValue.TryParse(raw, out var parsed))
        {
            // Put the previous valid value back in the field.
            _hexDraft = HexText;
            await InvokeAsync(StateHasChanged);
            return;
        }

        if (ShowAlpha && parsed.A >= 1 && _hasColor)
        {
            parsed = parsed with { A = _rgb.A };
        }

        await EmitAsync(parsed);
    }

    private void HandleHexInput(ChangeEventArgs args) => _hexDraft = args.Value?.ToString();

    private async Task HandleHexKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Escape" && _popover is not null)
        {
            await _popover.CloseAsync();
            return;
        }

        if (args.Key == "Enter")
        {
            await CommitHexAsync(new ChangeEventArgs { Value = _hexDraft ?? HexText });
        }
    }

    private async Task CommitChannelAsync(char channel, ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return;
        }

        var clamped = Math.Clamp(value, 0, 255);
        var next = channel switch
        {
            'r' => _rgb with { R = clamped },
            'g' => _rgb with { G = clamped },
            _ => _rgb with { B = clamped },
        };

        await EmitAsync(next);
    }

    private async Task CommitAlphaInputAsync(ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return;
        }

        await EmitAsync(_rgb with { A = Math.Clamp(value, 0, 100) / 100d });
    }

    private async Task HandleHueInputAsync(ChangeEventArgs args)
    {
        if (Disabled || ReadOnly ||
            !double.TryParse(args.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var hue))
        {
            return;
        }

        _hue = Math.Clamp(hue, 0, 360);
        await EmitAsync(ColorValue.HsvToRgb(_hue, _saturation, _brightness, _rgb.A));
    }

    private async Task HandleAlphaInputAsync(ChangeEventArgs args)
    {
        if (Disabled || ReadOnly ||
            !double.TryParse(args.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var alpha))
        {
            return;
        }

        await EmitAsync(_rgb with { A = Math.Clamp(alpha, 0, 100) / 100d });
    }

    private async Task HandleAreaKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var step = args.ShiftKey ? 5 : 1;
        var saturation = _saturation;
        var brightness = _brightness;

        switch (args.Key)
        {
            case "ArrowLeft":
                saturation -= step;
                break;
            case "ArrowRight":
                saturation += step;
                break;
            case "ArrowUp":
                brightness += step;
                break;
            case "ArrowDown":
                brightness -= step;
                break;
            case "Home":
                saturation = 0;
                break;
            case "End":
                saturation = 100;
                break;
            default:
                return;
        }

        _saturation = Math.Clamp(saturation, 0, 100);
        _brightness = Math.Clamp(brightness, 0, 100);
        await EmitAsync(ColorValue.HsvToRgb(_hue, _saturation, _brightness, _rgb.A));
    }

    private async Task SelectSwatchAsync(string swatch)
    {
        if (!ColorValue.TryParse(swatch, out var parsed))
        {
            return;
        }

        if (ShowAlpha && parsed.A >= 1 && _hasColor)
        {
            parsed = parsed with { A = _rgb.A };
        }

        await EmitAsync(parsed);
    }

    private async Task PickFromScreenAsync()
    {
        if (Disabled || ReadOnly || _module is null)
        {
            return;
        }

        try
        {
            var hex = await _module.InvokeAsync<string?>("openEyeDropper");
            if (ColorValue.TryParse(hex, out var picked))
            {
                await EmitAsync(picked with { A = _rgb.A });
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // The user cancelled the native picker or the permission was denied.
        }
    }

    /// <summary>The browser pointer drag reports a point in the area.</summary>
    [JSInvokable]
    public async Task OnColorAreaChanged(double saturation, double brightness)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _saturation = Math.Clamp(saturation, 0, 100);
        _brightness = Math.Clamp(brightness, 0, 100);
        await EmitAsync(ColorValue.HsvToRgb(_hue, _saturation, _brightness, _rgb.A));
    }

    private async Task DetachAsync()
    {
        _bound = false;
        if (_module is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindColorPicker", _area);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await DetachAsync();
        _self?.Dispose();

        GC.SuppressFinalize(this);
    }
}
