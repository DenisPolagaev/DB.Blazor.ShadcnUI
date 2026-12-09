using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// ReUI <c>NumberField</c>: a locale-aware numeric input with <c>Min</c>/<c>Max</c>/<c>Step</c>,
/// optional fixed decimals, external steppers, tolerant parsing and <c>EditForm</c> integration.
/// </summary>
/// <remarks>
/// <para>
/// ReUI wraps Base UI's <c>NumberField</c> (a React controlled input). The port keeps the same
/// behavioural contract — a value in, a value out, increment/decrement buttons and keyboard
/// stepping — but implements it entirely in C#: the browser renders a plain <c>type="text"</c>
/// input with <c>inputmode="decimal"</c> and the component parses it, so <c>"1 234,56"</c>,
/// <c>"1.234,56"</c> and <c>"1,234.56"</c> all commit to the same decimal. No JS module is needed
/// (Base UI uses one for caret-preserving formatting; the port formats on blur/Enter instead, and
/// shows a plain culture number while the field is focused so a currency/percent format stays
/// editable).
/// </para>
/// <para>
/// Deliberate differences from ReUI: the scrub area is not ported (it needs pointer capture and a
/// cursor overlay), there is no <c>ScrubArea</c> label composition, and <c>Name</c> posts the raw
/// numeric value rather than a locale-formatted string. The value is not clamped while typing (that
/// would fight the user); it clamps on blur/Enter and on every step, like the upstream field's
/// commit path.
/// </para>
/// </remarks>
public partial class NumberField : ShadcnComponent
{
    private string? _text;
    private bool _editing;

    /// <summary>The ambient form context, used only to notify <c>EditForm</c> and read validity.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Two-way bound numeric value (<c>@bind-Value</c>); <c>null</c> means "empty".</summary>
    [Parameter]
    public decimal? Value { get; set; }

    /// <summary>Value change callback, raised after a parse, a step, or a committed blur.</summary>
    [Parameter]
    public EventCallback<decimal?> ValueChanged { get; set; }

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
    /// <see cref="Step"/> and from the value's own scale, so <c>2.5</c> is not rounded by step 1.
    /// </summary>
    [Parameter]
    public int? Decimals { get; set; }

    /// <summary>
    /// Standard or custom numeric format string (for example <c>N2</c>), applied with
    /// <see cref="Culture"/>. <c>null</c> renders <c>N{decimals}</c>, where the decimals come from
    /// <see cref="Decimals"/>, <see cref="Step"/> or the value scale, whichever is larger.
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

    /// <summary>Disables the input and the steppers.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Makes the input read-only; the steppers are disabled.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Placeholder shown while the value is empty.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c> of the input, for form posts.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Accessible label forwarded to the input as <c>aria-label</c>.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Marks the input as required for form validation.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the numeric input, for <c>Label.For</c> and ARIA wiring. A splatted
    /// <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Native <c>autocomplete</c> hint; <c>null</c> keeps the neutral <c>off</c>.</summary>
    [Parameter]
    public string? AutoComplete { get; set; }

    /// <summary>Native <c>inputmode</c>; <c>null</c> keeps the numeric <c>decimal</c> keyboard.</summary>
    [Parameter]
    public string? InputMode { get; set; }

    /// <summary>Expression for validation messages when the field is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<decimal?>>? ValueExpression { get; set; }

    /// <summary>The culture used for formatting and parsing.</summary>
    private CultureInfo EffectiveCulture => Culture ?? ShadcnLocalizer.CurrentCulture;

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

    /// <summary>True when the field has validation messages for <see cref="ValueExpression"/>.</summary>
    private bool IsInvalid => CurrentEditContext is not null &&
                              ValueExpression is not null &&
                              CurrentEditContext.GetValidationMessages(FieldIdentifier.Create(ValueExpression)).Any();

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

    /// <summary>Formats <paramref name="value"/> with <see cref="Format"/> or the derived default.</summary>
    private string FormatValue(decimal? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        var culture = EffectiveCulture;
        if (!string.IsNullOrWhiteSpace(Format))
        {
            try
            {
                return value.Value.ToString(Format, culture);
            }
            catch (FormatException)
            {
                // A malformed consumer format must not take the whole field down; fall through to
                // the default "N" format.
            }
        }

        return value.Value.ToString("N" + DecimalsFor(value.Value).ToString(CultureInfo.InvariantCulture), culture);
    }

    /// <summary>
    /// The display precision: the explicit <see cref="Decimals"/>, otherwise the larger of the step
    /// scale and the value scale, so a typed <c>2.5</c> is never rounded to <c>3</c> with step 1.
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

        if (TryParse(_text, EffectiveCulture, out var parsed))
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

        if (!TryParse(_text, EffectiveCulture, out var parsed))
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

    private static string InputClasses =>
        "cn-number-field-input min-w-0 flex-1 border-0 bg-transparent px-2 text-center tabular-nums outline-none " +
        "placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50 read-only:cursor-default";

    private static string StepperClasses =>
        "cn-number-field-stepper h-full w-8 shrink-0 rounded-none border-0 px-0 text-muted-foreground hover:text-foreground";
}
