using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>TimePicker</c>: a typable time field plus a popover with hour, minute,
/// second and AM/PM columns.
/// </summary>
/// <remarks>
/// <para>
/// The API follows ReUI's <c>time-picker</c> (hour/minute/second columns, a typable input, steps,
/// bounds and 12/24-hour labels), but the implementation is a compact C# subset: no large date
/// library, no JS placement engine beyond the library's existing popover. Parsing accepts
/// <c>HH:mm</c>, <c>H:mm</c>, <c>HH:mm:ss</c> and <c>h:mm AM/PM</c>; formatting uses the same
/// grammar with an optional seconds segment.
/// </para>
/// <para>
/// Typed text is committed on Enter or blur; Escape reverts to the current value. Arrow keys step
/// by <see cref="MinuteStep"/>, Page Up/Page Down by five steps, and Home/End jump to
/// <see cref="Min"/>/<see cref="Max"/> (or the day bounds). Committed values are floored to the
/// step grid and clamped to the bounds. Picking a column commits immediately, like the upstream
/// uncontrolled picker; the footer's Clear empties the value and Done closes the panel. Set
/// <see cref="ShowTimeOkButton"/> to defer the commit to an explicit OK button, and
/// <see cref="Inline"/> to render the columns in place instead of in the popover.
/// </para>
/// </remarks>
public partial class TimePicker : ShadcnComponent
{
    private readonly Dictionary<int, ElementReference> _hourRefs = [];
    private readonly Dictionary<int, ElementReference> _minuteRefs = [];
    private readonly Dictionary<int, ElementReference> _secondRefs = [];
    private ElementReference _input;
    private Popover? _popover;
    private string _text = string.Empty;
    private bool _editing;
    private bool _scrollPending;
    private bool _lastOpen;
    private TimeOnly? _lastValue;
    private string? _lastFormat;
    private TimeOnly? _draft;
    private bool _draftActive;

    /// <summary>The ambient form context, used to notify <c>EditForm</c> after a change.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The selected time, or <c>null</c> for an empty field.</summary>
    [Parameter]
    public TimeOnly? Value { get; set; }

    /// <summary>Value change callback; receives <c>null</c> when the field is cleared.</summary>
    [Parameter]
    public EventCallback<TimeOnly?> ValueChanged { get; set; }

    /// <summary>Shows the seconds column and the <c>HH:mm:ss</c> text format.</summary>
    [Parameter]
    public bool ShowSeconds { get; set; }

    /// <summary>Uses a 24-hour clock by default; set to <c>false</c> for AM/PM columns.</summary>
    [Parameter]
    public bool Use24Hour { get; set; } = true;

    /// <summary>Minute grid and arrow-key step; values below one are treated as one.</summary>
    [Parameter]
    public int MinuteStep { get; set; } = 1;

    /// <summary>Second grid; values below one are treated as one.</summary>
    [Parameter]
    public int SecondStep { get; set; } = 1;

    /// <summary>Earliest selectable time, inclusive.</summary>
    [Parameter]
    public TimeOnly? Min { get; set; }

    /// <summary>Latest selectable time, inclusive.</summary>
    [Parameter]
    public TimeOnly? Max { get; set; }

    /// <summary>Disables typing and the picker trigger.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Makes the text field read-only and blocks column picks.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Controlled open state of the popover (<c>@bind-Open</c>).</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open-state callback; when omitted the picker still tracks its own state.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Placeholder for the text field; defaults to a <c>--:--</c> skeleton.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c>, so plain forms post <c>HH:mm</c> (or <c>HH:mm:ss</c>).</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Accessible name of the text field.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Expression for validation messages when the field is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<TimeOnly?>>? ValueExpression { get; set; }

    /// <summary>Marks the text field as required for form validation.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the text field, for <c>Label.For</c> and ARIA wiring. A splatted
    /// <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Shows the footer Clear button; <c>true</c> by default.</summary>
    [Parameter]
    public bool Clearable { get; set; } = true;

    /// <summary>
    /// Renders the hour/minute/second/period columns in place instead of inside a popover. No
    /// trigger is rendered and no floating panel is created; the field stays typable above the
    /// inline columns.
    /// </summary>
    [Parameter]
    public bool Inline { get; set; }

    /// <summary>
    /// Shows an explicit OK button in the footer. When <c>true</c>, picking a column only changes a
    /// draft; the value is published (and the popover closes) when OK is pressed. The default
    /// <c>false</c> keeps the upstream auto-commit behaviour where a column pick publishes
    /// immediately.
    /// </summary>
    [Parameter]
    public bool ShowTimeOkButton { get; set; }

    /// <summary>
    /// The time the columns render: the pending draft while <see cref="ShowTimeOkButton"/> is
    /// active, the committed <see cref="Value"/> otherwise.
    /// </summary>
    private TimeOnly? DisplayValue => _draftActive ? _draft : Value;

    private int EffectiveMinuteStep => Math.Clamp(MinuteStep, 1, 60);

    private int EffectiveSecondStep => Math.Clamp(SecondStep, 1, 60);

    /// <summary>
    /// The earliest bound actually applied. An inverted <see cref="Min"/>/<see cref="Max"/> pair is
    /// swapped so the picker never receives an empty range.
    /// </summary>
    private TimeOnly? EffectiveMin => Min.HasValue && Max.HasValue && Min.Value > Max.Value ? Max : Min;

    /// <summary>The latest bound actually applied; see <see cref="EffectiveMin"/>.</summary>
    private TimeOnly? EffectiveMax => Min.HasValue && Max.HasValue && Min.Value > Max.Value ? Min : Max;

    private List<TimeOption> HourOptions { get; } = [];

    private List<TimeOption> MinuteOptions { get; } = [];

    private List<TimeOption> SecondOptions { get; } = [];

    private List<TimeOption> PeriodOptions { get; } = [];

    private int? SelectedHour => DisplayValue is { } value
        ? Use24Hour ? value.Hour : (value.Hour % 12 == 0 ? 12 : value.Hour % 12)
        : null;

    private int? SelectedMinute => DisplayValue?.Minute;

    private int? SelectedSecond => DisplayValue?.Second;

    private int? SelectedPeriod => DisplayValue is { } value ? (value.Hour >= 12 ? 1 : 0) : null;

    private string? EffectivePlaceholder =>
        Placeholder ??
        (Use24Hour
            ? (ShowSeconds ? "--:--:--" : "--:--")
            : (ShowSeconds ? "--:--:-- --" : "--:-- --"));

    private bool IsInvalid
    {
        get
        {
            if (AdditionalAttributes is { } attributes &&
                attributes.TryGetValue("aria-invalid", out var invalid) &&
                string.Equals(invalid?.ToString(), "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return ValueExpression is not null &&
                   CurrentEditContext?.GetValidationMessages(FieldIdentifier.Create(ValueExpression)).Any() == true;
        }
    }

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass("cn-time-picker relative flex w-full min-w-0 items-center"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", Id),
        ("class", Classes),
        ("style", Styles));

    private string? InputClasses =>
        Cn.Join(
            "cn-input h-9 w-full min-w-0 rounded-md border border-input bg-transparent px-3 py-1 pr-10 " +
            "text-base tabular-nums shadow-xs outline-none transition-[color,box-shadow] " +
            "placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50 " +
            "read-only:cursor-default md:text-sm",
            IsInvalid ? "border-destructive ring-destructive/20" : null);

    /// <summary>Formats a time with the requested clock and precision.</summary>
    public static string Format(TimeOnly? value, bool use24Hour = true, bool showSeconds = false)
    {
        if (value is not { } time)
        {
            return string.Empty;
        }

        var suffix = showSeconds ? $":{time.Second:00}" : string.Empty;
        if (use24Hour)
        {
            return $"{time.Hour:00}:{time.Minute:00}{suffix}";
        }

        var hour = time.Hour % 12;
        if (hour == 0)
        {
            hour = 12;
        }

        var period = time.Hour < 12
            ? ShadcnLocalizer.Get("AM")
            : ShadcnLocalizer.Get("PM");

        return $"{hour:00}:{time.Minute:00}{suffix} {period}";
    }

    /// <summary>
    /// Parses <c>HH:mm</c>, <c>H:mm</c>, <c>HH:mm:ss</c> and <c>h:mm AM/PM</c>. In 12-hour mode a
    /// time typed without a period uses <paramref name="preferPm"/>.
    /// </summary>
    public static bool TryParse(
        string? text,
        bool use24Hour,
        out TimeOnly value,
        bool preferPm = false)
    {
        value = default;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var source = text.Trim();
        bool? pm = null;

        if (source.EndsWith("am", StringComparison.OrdinalIgnoreCase))
        {
            pm = false;
            source = source[..^2].TrimEnd();
        }
        else if (source.EndsWith("pm", StringComparison.OrdinalIgnoreCase))
        {
            pm = true;
            source = source[..^2].TrimEnd();
        }

        var parts = source.Split(':');
        if (parts.Length is < 2 or > 3)
        {
            return false;
        }

        if (!TryReadPart(parts[0], out var hour) || !TryReadPart(parts[1], out var minute))
        {
            return false;
        }

        var second = 0;
        if (parts.Length == 3 && !TryReadPart(parts[2], out second))
        {
            return false;
        }

        if (minute > 59 || second > 59)
        {
            return false;
        }

        if (pm is { } isPm)
        {
            if (hour is < 1 or > 12)
            {
                return false;
            }

            hour = (hour % 12) + (isPm ? 12 : 0);
        }
        else if (use24Hour)
        {
            if (hour > 23)
            {
                return false;
            }
        }
        else
        {
            if (hour is < 1 or > 12)
            {
                return false;
            }

            hour = (hour % 12) + (preferPm ? 12 : 0);
        }

        value = new TimeOnly(hour, minute, second);
        return true;
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _draft = Value;
        _draftActive = ShowTimeOkButton && Inline;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        BuildOptions();

        var format = $"{Use24Hour}|{ShowSeconds}|{EffectiveMinuteStep}|{EffectiveSecondStep}";
        if (!string.Equals(format, _lastFormat, StringComparison.Ordinal))
        {
            _lastFormat = format;
            _editing = false;
            _text = Format(Value, Use24Hour, ShowSeconds);
        }

        if (!Nullable.Equals(Value, _lastValue))
        {
            _lastValue = Value;
            _editing = false;
            _text = Format(Value, Use24Hour, ShowSeconds);
            _draft = Value;
            if (!ShowTimeOkButton)
            {
                _draftActive = false;
            }
        }

        if (ShowTimeOkButton && Inline)
        {
            _draftActive = true;
        }

        if (Open != _lastOpen)
        {
            _lastOpen = Open;
            if (Open)
            {
                _scrollPending = true;
            }
        }
    }

    private void BuildOptions()
    {
        HourOptions.Clear();
        MinuteOptions.Clear();
        SecondOptions.Clear();
        PeriodOptions.Clear();

        if (Use24Hour)
        {
            for (var hour = 0; hour < 24; hour++)
            {
                HourOptions.Add(new TimeOption(hour, $"{hour:00}"));
            }
        }
        else
        {
            for (var hour = 1; hour <= 12; hour++)
            {
                HourOptions.Add(new TimeOption(hour, $"{hour:00}"));
            }
        }

        for (var minute = 0; minute < 60; minute += EffectiveMinuteStep)
        {
            MinuteOptions.Add(new TimeOption(minute, $"{minute:00}"));
        }

        if (ShowSeconds)
        {
            for (var second = 0; second < 60; second += EffectiveSecondStep)
            {
                SecondOptions.Add(new TimeOption(second, $"{second:00}"));
            }
        }

        if (!Use24Hour)
        {
            PeriodOptions.Add(new TimeOption(0, ShadcnLocalizer.Get("AM")));
            PeriodOptions.Add(new TimeOption(1, ShadcnLocalizer.Get("PM")));
        }
    }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _text = args.Value?.ToString() ?? string.Empty;
        _editing = true;
        await Task.CompletedTask;
    }

    private async Task HandleBlurAsync(FocusEventArgs args)
    {
        if (Disabled || !_editing)
        {
            return;
        }

        await CommitTextAsync();
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled)
        {
            return;
        }

        if (args.AltKey && args.Key == "ArrowDown")
        {
            if (!Inline)
            {
                await OpenPickerAsync();
            }

            return;
        }

        switch (args.Key)
        {
            case "Enter":
                if (!ReadOnly)
                {
                    await CommitTextAsync();
                }

                break;
            case "Escape":
                _editing = false;
                _text = Format(Value, Use24Hour, ShowSeconds);
                break;
            case "ArrowUp":
                if (!ReadOnly)
                {
                    await StepAsync(1);
                }

                break;
            case "ArrowDown":
                if (!ReadOnly)
                {
                    await StepAsync(-1);
                }

                break;
            case "PageUp":
                if (!ReadOnly)
                {
                    await StepAsync(5);
                }

                break;
            case "PageDown":
                if (!ReadOnly)
                {
                    await StepAsync(-5);
                }

                break;
            case "Home":
                if (!ReadOnly)
                {
                    await SetValueAsync(EffectiveMin ?? new TimeOnly(0, 0, 0));
                }

                break;
            case "End":
                if (!ReadOnly)
                {
                    await SetValueAsync(EffectiveMax ?? new TimeOnly(23, 59, ShowSeconds ? 59 : 0));
                }

                break;
        }
    }

    private async Task CommitTextAsync()
    {
        if (!_editing)
        {
            return;
        }

        _editing = false;
        var text = _text.Trim();

        if (text.Length == 0)
        {
            await SetValueAsync(null);
            return;
        }

        if (TryParse(text, Use24Hour, out var parsed, Value is { } current && current.Hour >= 12))
        {
            await SetValueAsync(Normalize(parsed));
            return;
        }

        _text = Format(Value, Use24Hour, ShowSeconds);
    }

    private TimeOnly Normalize(TimeOnly value)
    {
        var minute = value.Minute / EffectiveMinuteStep * EffectiveMinuteStep;
        var second = ShowSeconds ? value.Second / EffectiveSecondStep * EffectiveSecondStep : 0;
        var result = new TimeOnly(value.Hour, minute, second);

        if (EffectiveMin is { } min && result < min)
        {
            result = min;
        }

        if (EffectiveMax is { } max && result > max)
        {
            result = max;
        }

        return result;
    }

    private async Task StepAsync(int steps)
    {
        var minuteStep = EffectiveMinuteStep * steps;
        TimeOnly next;

        if (Value is { } value)
        {
            next = value.AddMinutes(minuteStep);
        }
        else if (steps < 0)
        {
            next = new TimeOnly(23, 59, ShowSeconds ? 59 : 0);
        }
        else
        {
            next = new TimeOnly(0, 0, 0).AddMinutes(minuteStep);
        }

        await SetValueAsync(Normalize(next));
    }

    /// <summary>
    /// Arrow/Home/End navigation for one column. The columns are plain listboxes (the shared
    /// dismissable JS does not drive them), so each focused option handles the keys itself and
    /// moves focus to the newly selected option.
    /// </summary>
    private async Task HandleColumnKeyDownAsync(
        KeyboardEventArgs args,
        IReadOnlyList<TimeOption> options,
        int? current,
        Func<int, Task> select,
        IReadOnlyDictionary<int, ElementReference> references)
    {
        if (Disabled || ReadOnly || options.Count == 0)
        {
            return;
        }

        var index = -1;
        for (var position = 0; position < options.Count; position++)
        {
            if (options[position].Value == (current ?? options[0].Value))
            {
                index = position;
                break;
            }
        }

        if (index < 0)
        {
            index = 0;
        }

        int next;
        switch (args.Key)
        {
            case "ArrowDown" or "ArrowRight":
                next = (index + 1) % options.Count;
                break;
            case "ArrowUp" or "ArrowLeft":
                next = (index - 1 + options.Count) % options.Count;
                break;
            case "Home":
                next = 0;
                break;
            case "End":
                next = options.Count - 1;
                break;
            case "Enter" or " ":
                next = index;
                break;
            default:
                return;
        }

        await select(options[next].Value);
        if (references.TryGetValue(options[next].Value, out var element))
        {
            await element.FocusAsync();
        }
    }

    private async Task SelectHourAsync(int hour)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var current = DisplayValue ?? new TimeOnly(0, 0, 0);
        var actual = Use24Hour
            ? hour
            : (hour % 12) + (current.Hour >= 12 ? 12 : 0);

        await ApplySelectionAsync(Normalize(new TimeOnly(
            actual,
            current.Minute,
            ShowSeconds ? current.Second : 0)));
    }

    private async Task SelectMinuteAsync(int minute)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var current = DisplayValue ?? new TimeOnly(0, 0, 0);
        await ApplySelectionAsync(Normalize(new TimeOnly(
            current.Hour,
            minute,
            ShowSeconds ? current.Second : 0)));
    }

    private async Task SelectSecondAsync(int second)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var current = DisplayValue ?? new TimeOnly(0, 0, 0);
        await ApplySelectionAsync(Normalize(new TimeOnly(current.Hour, current.Minute, second)));
    }

    private async Task SelectPeriodAsync(int period)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var current = DisplayValue ?? new TimeOnly(0, 0, 0);
        var hour = (current.Hour % 12) + (period == 1 ? 12 : 0);
        await ApplySelectionAsync(Normalize(new TimeOnly(
            hour,
            current.Minute,
            ShowSeconds ? current.Second : 0)));
    }

    /// <summary>
    /// A column pick either becomes the pending draft (<see cref="ShowTimeOkButton"/>) or is
    /// published immediately (the upstream auto-commit behaviour).
    /// </summary>
    private async Task ApplySelectionAsync(TimeOnly value)
    {
        if (ShowTimeOkButton)
        {
            _draft = value;
            _draftActive = true;
            await InvokeAsync(StateHasChanged);
            return;
        }

        await SetValueAsync(value);
    }

    /// <summary>Publishes the pending draft when the OK button is pressed.</summary>
    private async Task ConfirmAsync()
    {
        if (Disabled)
        {
            return;
        }

        var value = _draftActive ? _draft : Value;
        await SetValueAsync(value);

        if (!Inline)
        {
            _draftActive = false;
            await ClosePickerAsync();
        }
    }

    private async Task ClearAsync()
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _draft = null;
        await SetValueAsync(null);
    }

    private async Task SetValueAsync(TimeOnly? value)
    {
        _editing = false;
        _text = Format(value, Use24Hour, ShowSeconds);

        if (Nullable.Equals(value, Value))
        {
            return;
        }

        Value = value;
        _lastValue = value;
        _draft = value;
        await ValueChanged.InvokeAsync(value);
        NotifyFieldChanged();
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    private async Task HandleOpenChangedAsync(bool open)
    {
        if (open && Disabled)
        {
            Open = false;
            await InvokeAsync(StateHasChanged);
            return;
        }

        Open = open;
        _editing = false;
        _text = Format(Value, Use24Hour, ShowSeconds);

        if (open)
        {
            _draft = Value;
            _draftActive = ShowTimeOkButton;
            _scrollPending = true;
        }
        else
        {
            _draftActive = false;
        }

        await OpenChanged.InvokeAsync(open);
    }

    private async Task OpenPickerAsync()
    {
        if (Disabled)
        {
            return;
        }

        if (_popover is not null)
        {
            await _popover.ShowAsync();
            return;
        }

        await HandleOpenChangedAsync(true);
    }

    private async Task ClosePickerAsync()
    {
        if (_popover is not null)
        {
            await _popover.CloseAsync();
            return;
        }

        await HandleOpenChangedAsync(false);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_scrollPending || !Open)
        {
            return;
        }

        _scrollPending = false;

        try
        {
            if (SelectedHour is { } hour && _hourRefs.TryGetValue(hour, out var hourRef))
            {
                await hourRef.FocusAsync();
            }

            if (SelectedMinute is { } minute && _minuteRefs.TryGetValue(minute, out var minuteRef))
            {
                await minuteRef.FocusAsync();
            }

            if (ShowSeconds &&
                SelectedSecond is { } second &&
                _secondRefs.TryGetValue(second, out var secondRef))
            {
                await secondRef.FocusAsync();
            }

            await _input.FocusAsync();
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException or NotSupportedException)
        {
            // The scroll-to-current affordance is best-effort: a prerendered/disconnected circuit
            // must not break the component, and bUnit has no browser focus implementation.
        }
    }

    private string? OptionClasses(bool selected) =>
        Cn.Join(
            "cn-time-picker-option flex h-8 shrink-0 cursor-default items-center justify-center rounded-sm " +
            "px-2 text-sm tabular-nums transition-colors select-none hover:bg-accent hover:text-accent-foreground",
            selected ? "bg-primary font-medium text-primary-foreground hover:bg-primary" : null);

    private static bool TryReadPart(string text, out int value) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private sealed record TimeOption(int Value, string Label);
}
