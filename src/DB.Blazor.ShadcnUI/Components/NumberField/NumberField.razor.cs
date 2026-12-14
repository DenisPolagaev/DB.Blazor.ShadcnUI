using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// ReUI/diceui <c>NumberField</c>: a locale-aware numeric input with <c>Min</c>/<c>Max</c>/<c>Step</c>,
/// optional fixed decimals, an optional currency, external steppers, an optional scrub grip and
/// wheel stepping, tolerant parsing and <c>EditForm</c> integration.
/// </summary>
/// <remarks>
/// <para>
/// ReUI wraps Base UI's <c>NumberField</c> (a React controlled input). The port keeps the same
/// behavioural contract — a value in, a value out, increment/decrement buttons, keyboard stepping
/// and optional scrub — but implements the arithmetic and the formatting in C#: the browser renders
/// a plain <c>type="text"</c> input with <c>inputmode="decimal"</c> and the component parses it, so
/// <c>"1 234,56"</c>, <c>"1.234,56"</c>, <c>"1,234.56"</c> and a formatted currency string all
/// commit to the same decimal. The field shows a plain culture number while it is focused, so a
/// currency or percent format stays editable, and formats on blur/Enter.
/// </para>
/// <para>
/// <see cref="Scrub"/> and <see cref="Wheel"/> add diceui's two pointer affordances. Neither one is
/// an overlay: the scrub grip is a narrow sibling of the input at the inline start of the group, and
/// the wheel listener sits on the input itself. Both call the same <c>StepAsync</c> path as the
/// steppers and the arrow keys, so rounding, clamping and validation behave identically however the
/// value changed. The grip's pointer handling lives in <c>dp-number-field.js</c>; the component only
/// receives a signed step count, which keeps the event-per-pixel churn out of the render loop.
/// </para>
/// <para>
/// Deliberate differences from ReUI: there is no <c>ScrubArea</c> label composition (the grip has a
/// localized <c>aria-label</c> instead), <c>Name</c> posts the raw numeric value rather than a
/// locale-formatted string, and <see cref="Currency"/> formats with the .NET culture data rather than
/// <c>Intl.NumberFormat</c>. The value is not clamped while typing (that would fight the user); it
/// clamps on blur/Enter and on every step, like the upstream field's commit path.
/// </para>
/// </remarks>
public partial class NumberField : ShadcnTextInputBase<decimal?>, IAsyncDisposable
{
    private const string ScrubModulePath = "./_content/DB.Blazor.ShadcnUI/dp-number-field.js";

    /// <summary>
    /// ISO 4217 code → symbol, read from the framework's region data once per process. The scan is the
    /// only way .NET exposes a symbol for a currency a culture does not use; it is cached because a
    /// field re-renders far more often than a currency changes.
    /// </summary>
    private static readonly Lazy<IReadOnlyDictionary<string, string>> CurrencySymbols = new(
        static () =>
        {
            var symbols = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures).OrderBy(
                         static culture => culture.Name,
                         StringComparer.Ordinal))
            {
                try
                {
                    var region = new RegionInfo(culture.Name);
                    symbols.TryAdd(region.ISOCurrencySymbol, region.CurrencySymbol);
                }
                catch (Exception exception) when (exception is ArgumentException or PlatformNotSupportedException)
                {
                    // A culture without a region (or an app in invariant globalization mode) cannot
                    // name a currency; it contributes nothing to the table.
                }
            }

            return symbols;
        });

    private string? _text;
    private bool _editing;
    private ElementReference _scrub;
    private IJSObjectReference? _scrubModule;
    private DotNetObjectReference<NumberField>? _scrubSelf;
    private bool _scrubBound;
    private bool _disposed;
    private string? _displayCultureKey;
    private CultureInfo? _displayCulture;

    /// <summary>The JS runtime that owns the optional scrub binding.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to notify <c>EditForm</c> and read validity.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Lower bound; <c>null</c> means unbounded.</summary>
    [Parameter]
    public decimal? Min { get; set; }

    /// <summary>Upper bound; <c>null</c> means unbounded.</summary>
    [Parameter]
    public decimal? Max { get; set; }

    /// <summary>Step of the steppers and of the arrow keys, <c>1</c> by default.</summary>
    [Parameter]
    public decimal Step { get; set; } = 1m;

    /// <summary>
    /// Fixed number of fraction digits. When set, committed values are rounded to it and the
    /// default display format uses it. <c>null</c> derives the display precision from
    /// <see cref="Step"/> and from the value's own scale, so <c>2.5</c> is not rounded by step 1; a
    /// <see cref="Currency"/> additionally floors it at the culture's currency digits.
    /// </summary>
    [Parameter]
    public int? Decimals { get; set; }

    /// <summary>
    /// Standard or custom numeric format string (for example <c>N2</c> or <c>C2</c>), applied with
    /// <see cref="Culture"/>. <c>null</c> renders <c>C{decimals}</c> when <see cref="Currency"/> is
    /// set and <c>N{decimals}</c> otherwise, where the decimals come from <see cref="Decimals"/>,
    /// <see cref="Step"/> or the value scale, whichever is larger.
    /// </summary>
    [Parameter]
    public string? Format { get; set; }

    /// <summary>
    /// Culture used for display and parsing; <c>null</c> follows
    /// <see cref="ShadcnLocalizer.CurrentCulture"/>. Parsing also accepts invariant input and the
    /// other common <c>.</c>/<c>,</c> convention, so a pasted value is never rejected just because
    /// the separators differ.
    /// </summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>Renders the decrement/increment buttons, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowSteppers { get; set; } = true;

    /// <summary>
    /// Clamps a committed value into <see cref="Min"/>..<see cref="Max"/> on blur/Enter; steps are
    /// always clamped. Set to <c>false</c> to keep an out-of-range typed value.
    /// </summary>
    [Parameter]
    public bool ClampOnBlur { get; set; } = true;

    /// <summary>
    /// Renders diceui's scrub grip: a narrow handle at the inline start of the group that changes the
    /// value while the pointer is dragged horizontally, one <see cref="Step"/> per ~2 px, times ten
    /// while <c>Shift</c> is held. The grip is a sibling of the input, not an overlay, so clicking the
    /// text still places the caret. It is inert (but still rendered) while the field is disabled or
    /// read-only, and it never replaces the keyboard/stepper path.
    /// </summary>
    [Parameter]
    public bool Scrub { get; set; }

    /// <summary>
    /// Steps the value on the mouse wheel over the input: scrolling down decrements, scrolling up
    /// increments, and <c>Shift</c> multiplies the step by ten. When this is <c>false</c> (the
    /// default) the listener does not call <c>preventDefault</c>, so the page keeps scrolling. A
    /// disabled or read-only field ignores the wheel as well.
    /// </summary>
    [Parameter]
    public bool Wheel { get; set; }

    /// <summary>
    /// ISO 4217 currency code (for example <c>USD</c> or <c>EUR</c>). When set, the default display
    /// format becomes that currency: its symbol comes from the currency's own region (<c>$</c> for
    /// <c>USD</c>, <c>€</c> for <c>EUR</c>) and is placed, grouped and separated by
    /// <see cref="Culture"/>, so <c>USD</c> in <c>en-US</c> renders <c>$1,234.50</c> and <c>EUR</c>
    /// in <c>ru-RU</c> renders <c>1 234,50 €</c>. A code without a known symbol is rendered as the
    /// code itself. The precision comes from <see cref="Decimals"/> or, when that is unset, from the
    /// culture's currency digits and the value scale. Parsing accepts both the formatted string and a
    /// plain number. An explicit <see cref="Format"/> still wins for display, and the bound
    /// <c>Value</c> and the posted <c>Name</c> stay the raw decimal.
    /// </summary>
    [Parameter]
    public string? Currency { get; set; }

    /// <summary>The culture used for formatting and parsing.</summary>
    private CultureInfo EffectiveCulture => Culture ?? ShadcnLocalizer.CurrentCulture;

    /// <summary>
    /// The culture the currency is rendered with: <see cref="EffectiveCulture"/>, or a clone whose
    /// <c>CurrencySymbol</c> is <see cref="Currency"/> when the culture prices in another currency.
    /// </summary>
    private CultureInfo DisplayCulture
    {
        get
        {
            if (!HasCurrency)
            {
                return EffectiveCulture;
            }

            var culture = EffectiveCulture;
            var currency = Currency!;
            var key = string.Concat(culture.Name, "|", currency);
            if (_displayCulture is not null && string.Equals(_displayCultureKey, key, StringComparison.Ordinal))
            {
                return _displayCulture;
            }

            var displayCulture = BuildCurrencyCulture(culture, currency);
            _displayCulture = displayCulture;
            _displayCultureKey = key;
            return displayCulture;
        }
    }

    /// <summary>True when <see cref="Currency"/> names a currency.</summary>
    private bool HasCurrency => !string.IsNullOrWhiteSpace(Currency);

    /// <summary>True when the scrub grip must accept a drag.</summary>
    private bool ScrubEnabled => Scrub && !Disabled && !ReadOnly;

    /// <summary>True when the wheel must step instead of scrolling the page.</summary>
    private bool WheelEnabled => Wheel && !Disabled && !ReadOnly;

    /// <summary>Localized accessible name of the scrub grip.</summary>
    private string ScrubLabel => ShadcnLocalizer.Get("Drag to change value");

    /// <summary>The step actually applied; a non-positive <see cref="Step"/> falls back to <c>1</c>.</summary>
    private decimal EffectiveStep => Step > 0m ? Step : 1m;

    /// <summary>
    /// The lower bound actually applied. An inverted <see cref="Min"/>/<see cref="Max"/> pair is
    /// swapped instead of throwing or leaving an empty range.
    /// </summary>
    private decimal? EffectiveMin => Min.HasValue && Max.HasValue && Min.Value > Max.Value ? Max : Min;

    /// <summary>The upper bound actually applied; see <see cref="EffectiveMin"/>.</summary>
    private decimal? EffectiveMax => Min.HasValue && Max.HasValue && Min.Value > Max.Value ? Min : Max;

    /// <summary>Fraction digits of the default display format.</summary>
    private int StepDecimals => Math.Clamp((decimal.GetBits(EffectiveStep)[3] >> 16) & 0x7F, 0, 10);

    /// <summary>Localized accessible label of the decrement button.</summary>
    private string DecreaseLabel => ShadcnLocalizer.Get("Decrease");

    /// <summary>Localized accessible label of the increment button.</summary>
    private string IncreaseLabel => ShadcnLocalizer.Get("Increase");

    /// <summary>True when the field has validation messages for <c>ValueExpression</c>.</summary>
    private bool IsInvalid => CurrentEditContext is not null &&
                              ValueExpression is not null &&
                              CurrentEditContext.GetValidationMessages(FieldIdentifier.Create(ValueExpression)).Any();

    /// <summary>
    /// True when the control must render as invalid: the ambient form's messages for
    /// <c>ValueExpression</c> or the enclosing <c>Field</c> (the base class's <c>FieldInvalid</c>).
    /// </summary>
    private bool Invalid => IsInvalid || FieldInvalid;

    /// <summary>True when the value cannot be decremented any further.</summary>
    private bool DecrementDisabled => Disabled || ReadOnly ||
                                      (EffectiveMin.HasValue && Value.HasValue && Value.Value <= EffectiveMin.Value);

    /// <summary>True when the value cannot be incremented any further.</summary>
    private bool IncrementDisabled => Disabled || ReadOnly ||
                                      (EffectiveMax.HasValue && Value.HasValue && Value.Value >= EffectiveMax.Value);

    /// <summary>The rendered text: the raw draft while editing, the formatted value otherwise.</summary>
    private string? RenderedText => _text ?? FormatValue(Value);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (!_editing)
        {
            _text = FormatValue(Value);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        await SyncScrubAsync();
    }

    /// <summary>
    /// Binds or releases the scrub grip to match <see cref="ScrubEnabled"/>. The binding is cached, so
    /// a render that changes neither the element nor the flag costs no interop call; a failed import
    /// (prerender, disconnected circuit) leaves the steppers and the keyboard path working.
    /// </summary>
    private async Task SyncScrubAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (!ScrubEnabled)
        {
            await ReleaseScrubAsync();
            return;
        }

        if (_scrubBound)
        {
            return;
        }

        try
        {
            _scrubModule ??= await ShadcnJs.ImportAsync(Js, ScrubModulePath);
            var module = _scrubModule;
            if (module is null)
            {
                return;
            }

            _scrubSelf ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(
                module,
                "bindNumberFieldScrub",
                _scrub,
                _scrubSelf,
                new { stepPixels = 2, shiftMultiplier = 10, disabled = false });

            _scrubBound = true;
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException or ObjectDisposedException)
        {
            // A prerendered page or a closed circuit has no scrub; the next render retries.
        }
    }

    /// <summary>Removes the scrub listeners; safe when the grip was never bound.</summary>
    private async Task ReleaseScrubAsync()
    {
        var module = _scrubModule;
        if (!_scrubBound || module is null)
        {
            _scrubBound = false;
            return;
        }

        _scrubBound = false;

        try
        {
            await ShadcnJs.InvokeVoidAsync(module, "releaseNumberFieldScrub", _scrub, _scrubSelf);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException or ObjectDisposedException)
        {
            // The circuit is already gone; there is nothing left to disconnect from.
        }
    }

    /// <summary>
    /// Applies the signed step count that <c>dp-number-field.js</c> reports: the module accumulates
    /// the drag and sends whole steps (one per ~2 px, times ten while Shift is held), so this method
    /// reuses the stepper path instead of duplicating the clamp/round rules per pixel.
    /// </summary>
    /// <param name="steps">Positive to increment, negative to decrement; the magnitude is the count.</param>
    [JSInvokable]
    public async Task OnScrubAsync(int steps)
    {
        if (steps == 0)
        {
            return;
        }

        var direction = steps > 0 ? 1 : -1;
        var multiplier = (int)Math.Clamp(Math.Abs((long)steps), 1L, 1000L);

        await StepAsync(direction, multiplier);

        // A JSInvokable call arrives outside a component event, so without this the input would keep
        // the pre-drag text until the parent happens to re-render.
        StateHasChanged();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await ReleaseScrubAsync();
        _scrubSelf?.Dispose();
        _scrubSelf = null;
        _scrubModule = null;
    }

    /// <summary>Formats <paramref name="value"/> with <see cref="Format"/> or the derived default.</summary>
    private string FormatValue(decimal? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        var culture = DisplayCulture;
        if (!string.IsNullOrWhiteSpace(Format))
        {
            try
            {
                return value.Value.ToString(Format, culture);
            }
            catch (FormatException)
            {
                // A malformed consumer format must not take the whole field down; fall through to
                // the default "N"/"C" format.
            }
        }

        return value.Value.ToString(DefaultFormat(value.Value), culture);
    }

    /// <summary>
    /// The default format string: <c>C{decimals}</c> when <see cref="Currency"/> is set, otherwise
    /// <c>N{decimals}</c>. <see cref="Format"/> is not consulted here; it wins before this point.
    /// </summary>
    private string DefaultFormat(decimal value) => HasCurrency
        ? string.Concat("C", CurrencyDecimalsFor(value).ToString(CultureInfo.InvariantCulture))
        : string.Concat("N", DecimalsFor(value).ToString(CultureInfo.InvariantCulture));

    /// <summary>
    /// The display precision of the default format: the explicit <see cref="Decimals"/>, otherwise
    /// the larger of the step scale and the value scale, so a typed <c>2.5</c> is never rounded to
    /// <c>3</c> with step 1.
    /// </summary>
    private int DecimalsFor(decimal value)
    {
        if (Decimals is { } decimals)
        {
            return Math.Clamp(decimals, 0, 10);
        }

        var valueScale = (decimal.GetBits(value)[3] >> 16) & 0x7F;
        return Math.Clamp(Math.Max(StepDecimals, valueScale), 0, 10);
    }

    /// <summary>
    /// The precision of a currency display: the explicit <see cref="Decimals"/>, otherwise at least
    /// the culture's currency digits (<c>2</c> for <c>USD</c>) and the value's own scale, so
    /// <c>1234.5</c> renders as <c>$1,234.50</c> while <c>1234.567</c> keeps its third digit.
    /// </summary>
    private int CurrencyDecimalsFor(decimal value) => Decimals is { } decimals
        ? Math.Clamp(decimals, 0, 10)
        : Math.Clamp(
            Math.Max(DecimalsFor(value), EffectiveCulture.NumberFormat.CurrencyDecimalDigits),
            0,
            10);

    /// <summary>
    /// Clones the culture so the requested ISO code is rendered with the symbol the currency actually
    /// uses (<c>$</c> for <c>USD</c>, <c>€</c> for <c>EUR</c>, <c>¥</c> for <c>JPY</c>) at the position
    /// the culture puts its own currency. The symbol table is built once from the framework's own
    /// region data, so no currency list is hard-coded here; an unknown code renders as the code.
    /// </summary>
    private static CultureInfo BuildCurrencyCulture(CultureInfo culture, string currency)
    {
        var code = currency.Trim().ToUpperInvariant();
        if (string.Equals(CurrencyOf(culture), code, StringComparison.OrdinalIgnoreCase))
        {
            return culture;
        }

        var clone = (CultureInfo)culture.Clone();
        clone.NumberFormat.CurrencySymbol =
            CurrencySymbols.Value.TryGetValue(code, out var symbol) && !string.IsNullOrEmpty(symbol)
                ? symbol
                : code;
        return clone;
    }

    /// <summary>The ISO 4217 currency of a culture's region, or <c>null</c> when it cannot be read.</summary>
    private static string? CurrencyOf(CultureInfo culture)
    {
        try
        {
            return new RegionInfo(culture.Name).ISOCurrencySymbol;
        }
        catch (Exception exception) when (exception is ArgumentException or PlatformNotSupportedException)
        {
            // The invariant culture (and a custom culture) has no region, and an app built with
            // InvariantGlobalization cannot read one; there is no symbol to keep.
            return null;
        }
    }

    /// <summary>Rounds a committed value to <see cref="Decimals"/> when it is set.</summary>
    private decimal Round(decimal value) => Decimals is { } decimals
        ? Math.Round(value, Math.Clamp(decimals, 0, 28), MidpointRounding.AwayFromZero)
        : value;

    /// <summary>Clamps to the configured bounds.</summary>
    private decimal Clamp(decimal value)
    {
        if (EffectiveMax is { } max && value > max)
        {
            value = max;
        }

        if (EffectiveMin is { } min && value < min)
        {
            value = min;
        }

        return value;
    }

    private async Task HandleFocusAsync(FocusEventArgs args)
    {
        _editing = true;

        // While editing, show a plain culture number instead of the display format: a custom or
        // currency format ("C2", "0.0%") would otherwise be an unparsable draft. The format is
        // restored on blur/Enter.
        _text = Value is null ? string.Empty : Value.Value.ToString(EffectiveCulture);
        await Task.CompletedTask;
    }

    /// <summary>Parses the draft on every keystroke; an unparsable draft leaves the value alone.</summary>
    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _editing = true;
        _text = args.Value?.ToString();

        if (string.IsNullOrWhiteSpace(_text))
        {
            await SetValueAsync(null);
            return;
        }

        if (TryParseDraft(_text, out var parsed))
        {
            await SetValueAsync(Round(parsed));
        }
    }

    /// <summary>Commits the draft on blur: clamps (optionally), rounds and re-formats.</summary>
    private async Task HandleBlurAsync(FocusEventArgs args)
    {
        _editing = false;

        if (Disabled || ReadOnly || !TryCommitDraft(out var next))
        {
            _text = FormatValue(Value);
            return;
        }

        await SetValueAsync(next);
        _text = FormatValue(Value);
    }

    /// <summary>
    /// Reads the draft into a value. Returns <c>false</c> when the draft is not a number, so the
    /// caller can restore the committed text.
    /// </summary>
    private bool TryCommitDraft(out decimal? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(_text))
        {
            return true;
        }

        if (!TryParseDraft(_text, out var parsed))
        {
            return false;
        }

        var rounded = Round(parsed);
        value = ClampOnBlur ? Clamp(rounded) : rounded;
        return true;
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        switch (args.Key)
        {
            case "Enter":
                _editing = false;
                if (TryCommitDraft(out var committed))
                {
                    await SetValueAsync(committed);
                }

                _text = FormatValue(Value);
                break;

            case "Escape":
                _editing = false;
                _text = FormatValue(Value);
                break;

            case "ArrowUp":
            case "PageUp":
                await StepAsync(1, args.Key == "PageUp" || args.ShiftKey ? 10 : 1);
                break;

            case "ArrowDown":
            case "PageDown":
                await StepAsync(-1, args.Key == "PageDown" || args.ShiftKey ? 10 : 1);
                break;

            case "Home":
                await SetValueAsync(Clamp(EffectiveMin ?? 0m));
                _text = FormatValue(Value);
                break;

            case "End":
                if (EffectiveMax is { } max)
                {
                    await SetValueAsync(Clamp(max));
                    _text = FormatValue(Value);
                }

                break;
        }
    }

    /// <summary>
    /// One wheel tick: scrolling up increments, scrolling down decrements, <c>Shift</c> multiplies the
    /// step by ten. The handler is a no-op (and Blazor does not call <c>preventDefault</c>) unless
    /// <see cref="Wheel"/> is on and the field can still change, so page scroll is untouched by
    /// default.
    /// </summary>
    private async Task HandleWheelAsync(WheelEventArgs args)
    {
        if (!WheelEnabled || args.DeltaY == 0d)
        {
            return;
        }

        await StepAsync(args.DeltaY < 0d ? 1 : -1, args.ShiftKey ? 10 : 1);
    }

    /// <summary>One stepper click; disabled at the bound and while read-only.</summary>
    private async Task DecrementAsync()
    {
        if (DecrementDisabled)
        {
            return;
        }

        await StepAsync(-1, 1);
    }

    /// <summary>One stepper click; disabled at the bound and while read-only.</summary>
    private async Task IncrementAsync()
    {
        if (IncrementDisabled)
        {
            return;
        }

        await StepAsync(1, 1);
    }

    /// <summary>Steps from the current value; an empty field starts at the nearer bound.</summary>
    private async Task StepAsync(int direction, int multiplier)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        decimal origin;
        if (Value.HasValue)
        {
            origin = Value.Value;
        }
        else if (direction > 0)
        {
            origin = EffectiveMin ?? 0m;
        }
        else
        {
            origin = EffectiveMax ?? 0m;
        }

        var next = Clamp(Round(origin + (EffectiveStep * multiplier * direction)));
        await SetValueAsync(next);
        _text = FormatValue(Value);
        _editing = false;
    }

    /// <summary>Publishes a value and notifies the form field after the bound model changed.</summary>
    private async Task SetValueAsync(decimal? value)
    {
        if (Value == value)
        {
            return;
        }

        Value = value;
        await ValueChanged.InvokeAsync(value);

        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    /// <summary>
    /// Parses a draft the user typed or pasted. With <see cref="Currency"/> set the formatted string
    /// is accepted too: the currency symbol and the ISO code are removed before the tolerant
    /// <see cref="TryParse"/> runs, so <c>"$1,234.50"</c> and <c>"1234.5"</c> commit the same value.
    /// </summary>
    /// <param name="text">The draft.</param>
    /// <param name="value">The parsed value.</param>
    /// <returns><c>true</c> when the draft is a number.</returns>
    private bool TryParseDraft(string? text, out decimal value)
    {
        if (HasCurrency && !string.IsNullOrWhiteSpace(text))
        {
            text = StripCurrency(text);
        }

        return TryParse(text, EffectiveCulture, out value);
    }

    /// <summary>Removes the currency symbol(s) and the ISO code a formatted value can carry.</summary>
    /// <param name="text">The draft, for example <c>"$1,234.50"</c> or <c>"1 234,50 EUR"</c>.</param>
    /// <returns>The draft without the currency markers.</returns>
    private string StripCurrency(string text)
    {
        var stripped = RemoveMarker(text, DisplayCulture.NumberFormat.CurrencySymbol);
        stripped = RemoveMarker(stripped, EffectiveCulture.NumberFormat.CurrencySymbol);
        return RemoveMarker(stripped, Currency);

        static string RemoveMarker(string value, string? marker) =>
            string.IsNullOrEmpty(marker)
                ? value
                : value.Replace(marker, string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Tolerant numeric parser. Spaces/narrow spaces/NBSPs and apostrophes are treated as group
    /// separators; when both <c>.</c> and <c>,</c> occur the rightmost one is the decimal
    /// separator; a single separator follows the culture, with a 3-digit grouping fallback.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="culture">The culture whose decimal separator wins an ambiguous single separator.</param>
    /// <param name="value">The parsed value.</param>
    /// <returns><c>true</c> when the text is a number.</returns>
    internal static bool TryParse(string? text, CultureInfo culture, out decimal value)
    {
        ArgumentNullException.ThrowIfNull(culture);

        value = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var input = text.Trim();
        var buffer = new StringBuilder(input.Length);
        var negative = false;
        var hasSign = false;

        foreach (var character in input)
        {
            if (character is ' ' or '\u00A0' or '\u2009' or '\u202F' or '\'' or '\u2019')
            {
                continue;
            }

            if (character is '+' or '-' or '\u2212')
            {
                if (buffer.Length > 0 || hasSign)
                {
                    return false;
                }

                hasSign = true;
                negative = character is '-' or '\u2212';
                continue;
            }

            if (character is '.' or ',' || character is >= '0' and <= '9')
            {
                buffer.Append(character);
                continue;
            }

            return false;
        }

        if (buffer.Length == 0)
        {
            return false;
        }

        var normalized = NormalizeSeparators(buffer.ToString(), culture);
        if (normalized is null)
        {
            return false;
        }

        if (negative)
        {
            normalized = "-" + normalized;
        }

        return decimal.TryParse(
            normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }

    /// <summary>Keeps one decimal separator and drops group separators.</summary>
    private static string? NormalizeSeparators(string text, CultureInfo culture)
    {
        var decimalSeparator = culture.NumberFormat.NumberDecimalSeparator;
        var dot = text.LastIndexOf('.');
        var comma = text.LastIndexOf(',');

        var decimalIndex = -1;
        if (dot >= 0 && comma >= 0)
        {
            decimalIndex = Math.Max(dot, comma);
        }
        else if (dot >= 0)
        {
            decimalIndex = IsGroupSeparator(text, '.', decimalSeparator) ? -1 : dot;
        }
        else if (comma >= 0)
        {
            decimalIndex = IsGroupSeparator(text, ',', decimalSeparator) ? -1 : comma;
        }

        var builder = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character is not ('.' or ','))
            {
                builder.Append(character);
                continue;
            }

            if (index == decimalIndex)
            {
                builder.Append('.');
            }
        }

        var result = builder.ToString();
        if (result.Length == 0 || result is "." or "-")
        {
            return null;
        }

        // A trailing decimal point ("12.") is still a valid commit of 12, but "..." is not.
        return result.EndsWith('.') ? result[..^1] : result;
    }

    /// <summary>
    /// True when <paramref name="separator"/> groups the whole number: a 1–3 digit head followed by
    /// one or more 3-digit groups. A single occurrence of the culture's decimal separator is a
    /// decimal point even when the digits happen to look grouped (<c>"1.234"</c> in en-US), but two
    /// or more occurrences mean grouping (<c>"1.234.567"</c>).
    /// </summary>
    private static bool IsGroupSeparator(string text, char separator, string decimalSeparator)
    {
        var occurrences = text.Count(character => character == separator);
        if (occurrences == 0 || (separator == decimalSeparator.FirstOrDefault() && occurrences < 2))
        {
            return false;
        }

        var index = 0;
        var head = 0;
        while (index < text.Length && text[index] is >= '0' and <= '9')
        {
            head++;
            index++;
            if (head > 3)
            {
                return false;
            }
        }

        if (head == 0)
        {
            return false;
        }

        while (index < text.Length)
        {
            if (text[index] != separator)
            {
                return false;
            }

            index++;
            var group = 0;
            while (index < text.Length && text[index] is >= '0' and <= '9')
            {
                group++;
                index++;
            }

            if (group != 3)
            {
                return false;
            }
        }

        return true;
    }

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass("cn-number-field flex w-full flex-col items-start gap-2"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", Id),
        ("class", Classes),
        ("style", Styles));

    private static string GroupClasses =>
        "cn-number-field-group h-9 gap-0 p-0 focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/50 " +
        "has-[[data-slot][aria-invalid=true]]:border-destructive has-[[data-slot][aria-invalid=true]]:ring-destructive/20";

    /// <summary>The scrub grip: narrow, at the inline start of the group, never over the input.</summary>
    private string ScrubClasses => string.Concat(
        "cn-number-field-scrub flex h-full w-2.5 shrink-0 touch-none select-none items-center justify-center " +
        "rounded-none text-muted-foreground/70 ",
        ScrubEnabled ? "cursor-ew-resize hover:text-foreground" : "cursor-not-allowed opacity-50");

    private static string InputClasses =>
        "cn-number-field-input min-w-0 flex-1 border-0 bg-transparent px-2 text-center tabular-nums outline-none " +
        "placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50 read-only:cursor-default";

    private static string StepperClasses =>
        "cn-number-field-stepper h-full w-8 shrink-0 rounded-none border-0 px-0 text-muted-foreground hover:text-foreground";
}
