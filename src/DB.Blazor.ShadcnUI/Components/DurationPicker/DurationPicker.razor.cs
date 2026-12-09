using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>DurationPicker</c>: a day/hour/minute/second value with a typable field and,
/// optionally, an always-visible column panel.
/// </summary>
/// <remarks>
/// <para>
/// The API follows Radzen's <c>RadzenTimeSpanPicker</c>: a <see cref="TimeSpan"/> value, day and
/// second visibility switches, a step, bounds, a negative-value mode and an <see cref="Inline"/>
/// panel. The panel is a row of spinbutton fields (one per visible unit) with increment/decrement
/// buttons; the compact form is a text field formatted as <c>d.hh:mm:ss</c>.
/// </para>
/// <para>
/// Typed text commits on Enter or blur; Escape reverts. Arrow Up/Down step by <see cref="Step"/>,
/// Page Up/Page Down by five steps, Home/End jump to <see cref="Min"/>/<see cref="Max"/>. Committed
/// values are rounded to the step grid and clamped to the bounds. <see cref="Days"/>,
/// <see cref="Hours"/>, <see cref="Minutes"/> and <see cref="Seconds"/> seed the first edit when
/// <see cref="Value"/> is <see langword="null"/>. The value participates in an <c>EditForm</c> when
/// <see cref="ValueExpression"/> is supplied.
/// </para>
/// </remarks>
public partial class DurationPicker : ShadcnComponent
{
    private const int MaxDays = 999;
    private string _text = string.Empty;
    private TimeSpan? _lastValue;
    private bool _lastShowDays;
    private bool _lastShowSeconds;
    private bool _negative;
    private bool _editing;

    /// <summary>The ambient form context, used to notify <c>EditForm</c> after a change.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The selected duration, or <c>null</c> for an empty field.</summary>
    [Parameter]
    public TimeSpan? Value { get; set; }

    /// <summary>Value change callback; receives <c>null</c> when the field is cleared.</summary>
    [Parameter]
    public EventCallback<TimeSpan?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages when the field is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<TimeSpan?>>? ValueExpression { get; set; }

    /// <summary>Seed for the days component when <see cref="Value"/> is <see langword="null"/>.</summary>
    [Parameter]
    public int? Days { get; set; }

    /// <summary>Seed for the hours component when <see cref="Value"/> is <see langword="null"/>.</summary>
    [Parameter]
    public int? Hours { get; set; }

    /// <summary>Seed for the minutes component when <see cref="Value"/> is <see langword="null"/>.</summary>
    [Parameter]
    public int? Minutes { get; set; }

    /// <summary>Seed for the seconds component when <see cref="Value"/> is <see langword="null"/>.</summary>
    [Parameter]
    public int? Seconds { get; set; }

    /// <summary>The arrow-key step and the rounding grid; one second by default.</summary>
    [Parameter]
    public TimeSpan Step { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>The smallest allowed value, inclusive.</summary>
    [Parameter]
    public TimeSpan Min { get; set; } = TimeSpan.MinValue;

    /// <summary>The largest allowed value, inclusive.</summary>
    [Parameter]
    public TimeSpan Max { get; set; } = TimeSpan.MaxValue;

    /// <summary>Shows the days field and the <c>d.</c> prefix; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowDays { get; set; } = true;

    /// <summary>Shows the seconds field and the <c>:ss</c> suffix; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowSeconds { get; set; } = true;

    /// <summary>Allows negative durations and shows the sign toggle; off by default.</summary>
    [Parameter]
    public bool AllowNegative { get; set; }

    /// <summary>Shows the clear button in the field and in the panel; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool AllowClear { get; set; } = true;

    /// <summary>Disables typing, the picker trigger and every panel control.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Makes the text field and every panel control read-only.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Renders the unit panel in place of the text field and popup.</summary>
    [Parameter]
    public bool Inline { get; set; }

    /// <summary>Placeholder for the text field; defaults to the enabled-unit skeleton.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c>, so plain forms post the formatted value.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Accessible name of the field; localizes to "Duration" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Marks the text field as required for form validation.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the text field, for <c>Label.For</c> and ARIA wiring. A splatted
    /// <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter]
    public string? Id { get; set; }

    private Popover? _popover;

    private bool CanClear => AllowClear && !Disabled && !ReadOnly && Value.HasValue;

    private bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Duration");

    private static string UnitActionLabel(string action, string unit) =>
        $"{ShadcnLocalizer.Get(action)} {unit}";

    private string? EffectivePlaceholder =>
        Placeholder ??
        (ShowDays
            ? (ShowSeconds ? "d.hh:mm:ss" : "d.hh:mm")
            : (ShowSeconds ? "hh:mm:ss" : "hh:mm"));

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass(
            Inline
                ? "cn-duration-picker cn-duration-picker-inline w-full rounded-md border border-input bg-transparent p-2 shadow-xs data-[disabled=true]:opacity-50"
                : "cn-duration-picker relative flex w-full min-w-0 items-center"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", Id),
        ("aria-required", Required ? "true" : null),
        ("class", Classes),
        ("style", Styles));

    private string? InputClasses => Cn.Join(
        "cn-input h-9 w-full min-w-0 rounded-md border border-input bg-transparent px-3 py-1 pr-10 text-base tabular-nums shadow-xs " +
        "outline-none transition-[color,box-shadow] placeholder:text-muted-foreground " +
        "disabled:cursor-not-allowed disabled:opacity-50 read-only:cursor-default md:text-sm",
        IsInvalid ? "border-destructive ring-destructive/20" : null);

    private static string PanelClasses =>
        "cn-duration-picker-panel flex w-full flex-col gap-2";

    private static string UnitsClasses =>
        "cn-duration-picker-units flex w-full flex-wrap items-end gap-2";

    private static string FieldClasses =>
        "cn-duration-picker-field flex min-w-16 flex-1 flex-col gap-1";

    private static string FieldLabelClasses =>
        "cn-duration-picker-label text-muted-foreground text-xs select-none";

    private static string FieldInputClasses =>
        "cn-duration-picker-field-input h-8 w-full rounded-sm border border-input bg-background px-2 text-center text-sm tabular-nums outline-none " +
        "focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50";

    private static string SpinButtonClasses =>
        "cn-duration-picker-spin h-6 w-full rounded-sm border border-input bg-muted/40 text-xs leading-none outline-none " +
        "hover:bg-accent hover:text-accent-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50";

    private static string FooterClasses =>
        "cn-duration-picker-footer flex items-center justify-between gap-2 border-t pt-2";

    private TimeSpan SeedValue => new(Days ?? 0, Hours ?? 0, Minutes ?? 0, Seconds ?? 0);

    private TimeSpan BaseValue => Value ?? (_negative && AllowNegative ? SeedValue.Negate() : SeedValue);

    private IReadOnlyList<DurationUnit> Units
    {
        get
        {
            var magnitude = BaseValue.Duration();
            var units = new List<DurationUnit>(4);

            if (ShowDays)
            {
                units.Add(new DurationUnit("days", ShadcnLocalizer.Get("Days"), Math.Clamp(magnitude.Days, 0, MaxDays), MaxDays));
            }

            units.Add(new DurationUnit(
                "hours",
                ShadcnLocalizer.Get("Hours"),
                // With days hidden the hours field shows the total, matching Format() ("26:30").
                ShowDays ? Math.Clamp(magnitude.Hours, 0, 23) : Math.Clamp((int)magnitude.TotalHours, 0, MaxDays * 24),
                ShowDays ? 23 : MaxDays * 24));
            units.Add(new DurationUnit("minutes", ShadcnLocalizer.Get("Minutes"), Math.Clamp(magnitude.Minutes, 0, 59), 59));

            if (ShowSeconds)
            {
                units.Add(new DurationUnit("seconds", ShadcnLocalizer.Get("Seconds"), Math.Clamp(magnitude.Seconds, 0, 59), 59));
            }

            return units;
        }
    }

    /// <summary>
    /// Formats a duration, for example <c>1.02:30:45</c> or <c>26:30</c> when days are hidden.
    /// </summary>
    /// <param name="value">The duration; <c>null</c> formats to an empty string.</param>
    /// <param name="showDays">Prefix the days component; when off, the hours absorb them.</param>
    /// <param name="showSeconds">Append the seconds component; when off, seconds are omitted.</param>
    /// <returns>The invariant formatted value.</returns>
    public static string Format(TimeSpan? value, bool showDays = true, bool showSeconds = true)
    {
        if (value is not { } duration)
        {
            return string.Empty;
        }

        var magnitude = duration.Duration();
        var sign = duration < TimeSpan.Zero ? "-" : string.Empty;
        var suffix = showSeconds ? $":{magnitude.Seconds:00}" : string.Empty;

        if (showDays)
        {
            return $"{sign}{magnitude.Days}.{magnitude.Hours:00}:{magnitude.Minutes:00}{suffix}";
        }

        var hours = (long)magnitude.TotalHours;
        return $"{sign}{hours:00}:{magnitude.Minutes:00}{suffix}";
    }

    /// <summary>
    /// Parses <c>d.hh:mm[:ss]</c>, <c>hh:mm[:ss]</c> and <c>d:hh:mm:ss</c>. Hours above 23 are folded
    /// into days; missing seconds are zero.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="value">The parsed duration.</param>
    /// <param name="allowNegative">Accept a leading <c>-</c>; <see langword="true"/> by default.</param>
    /// <returns><see langword="true"/> when the text is a duration.</returns>
    public static bool TryParse(string? text, out TimeSpan value, bool allowNegative = true)
    {
        value = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var source = text.Trim();
        var negative = false;
        if (source.StartsWith('-'))
        {
            if (!allowNegative)
            {
                return false;
            }

            negative = true;
            source = source[1..].TrimStart();
        }
        else if (source.StartsWith('+'))
        {
            source = source[1..].TrimStart();
        }

        if (source.Length == 0)
        {
            return false;
        }

        var parts = new List<string>(source.Split(':'));
        if (parts.Count is < 2 or > 4 || parts.Exists(string.IsNullOrWhiteSpace))
        {
            return false;
        }

        var numbers = new List<int>(4);
        var hasDaysPrefix = false;
        for (var index = 0; index < parts.Count; index++)
        {
            var part = parts[index];
            if (index == 0 && part.Contains('.', StringComparison.Ordinal))
            {
                var split = part.Split('.');
                if (split.Length != 2 ||
                    !int.TryParse(split[0], NumberStyles.None, CultureInfo.InvariantCulture, out var days) ||
                    !int.TryParse(split[1], NumberStyles.None, CultureInfo.InvariantCulture, out var hours) ||
                    days < 0 || hours < 0)
                {
                    return false;
                }

                numbers.Add(days);
                numbers.Add(hours);
                hasDaysPrefix = true;
                continue;
            }

            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 0)
            {
                return false;
            }

            numbers.Add(number);
        }

        int dayPart;
        int hourPart;
        int minutePart;
        int secondPart;

        if (hasDaysPrefix)
        {
            if (numbers.Count is < 3 or > 4)
            {
                return false;
            }

            dayPart = numbers[0];
            hourPart = numbers[1];
            minutePart = numbers[2];
            secondPart = numbers.Count > 3 ? numbers[3] : 0;

            if (hourPart > 23)
            {
                return false;
            }
        }
        else
        {
            switch (numbers.Count)
            {
                case 2:
                    dayPart = 0;
                    hourPart = numbers[0];
                    minutePart = numbers[1];
                    secondPart = 0;
                    break;
                case 3:
                    dayPart = 0;
                    hourPart = numbers[0];
                    minutePart = numbers[1];
                    secondPart = numbers[2];
                    break;
                default:
                    dayPart = numbers[0];
                    hourPart = numbers[1];
                    minutePart = numbers[2];
                    secondPart = numbers[3];
                    break;
            }
        }

        if (minutePart > 59 || secondPart > 59 || dayPart > MaxDays)
        {
            return false;
        }

        try
        {
            var result = TimeSpan.FromDays(dayPart)
                + TimeSpan.FromHours(hourPart)
                + TimeSpan.FromMinutes(minutePart)
                + TimeSpan.FromSeconds(secondPart);

            value = negative ? result.Negate() : result;
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var formatChanged = _lastShowDays != ShowDays || _lastShowSeconds != ShowSeconds;
        if (formatChanged || !Nullable.Equals(Value, _lastValue))
        {
            _lastShowDays = ShowDays;
            _lastShowSeconds = ShowSeconds;
            _lastValue = Value;
            _negative = Value < TimeSpan.Zero;
            _editing = false;
            _text = Format(Value, ShowDays, ShowSeconds);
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
            await OpenPickerAsync();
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
                _text = Format(Value, ShowDays, ShowSeconds);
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
                    await SetValueAsync(Min);
                }

                break;
            case "End":
                if (!ReadOnly)
                {
                    await SetValueAsync(Max);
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

        if (TryParse(text, out var parsed, AllowNegative))
        {
            await SetValueAsync(parsed);
            return;
        }

        _text = Format(Value, ShowDays, ShowSeconds);
    }

    private async Task StepAsync(int steps)
    {
        var step = Step > TimeSpan.Zero ? Step : TimeSpan.FromSeconds(1);
        var current = Value ?? BaseValue;
        await SetValueAsync(current + TimeSpan.FromTicks(step.Ticks * steps));
    }

    private async Task StepUnitAsync(string unit, int direction)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var current = BaseValue;
        var delta = unit switch
        {
            "days" => TimeSpan.FromDays(1),
            "hours" => TimeSpan.FromHours(1),
            "minutes" => TimeSpan.FromMinutes(1),
            _ => TimeSpan.FromSeconds(1),
        };

        await SetValueAsync(current + TimeSpan.FromTicks(delta.Ticks * direction));
    }

    private async Task SetUnitFromInputAsync(string unit, ChangeEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var value = int.TryParse(args.Value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0;

        await SetUnitAsync(unit, value);
    }

    private async Task SetUnitAsync(string unit, int value)
    {
        var current = BaseValue.Duration();
        var days = current.Days;
        var hours = current.Hours;
        var minutes = current.Minutes;
        var seconds = current.Seconds;

        switch (unit)
        {
            case "days":
                days = Math.Clamp(value, 0, MaxDays);
                break;
            case "hours" when !ShowDays:
                // The field is total hours when the days unit is hidden, so 30h stays 30.
                var totalHours = Math.Clamp(value, 0, MaxDays * 24);
                days = totalHours / 24;
                hours = totalHours % 24;
                break;
            case "hours":
                hours = Math.Clamp(value, 0, 23);
                break;
            case "minutes":
                minutes = Math.Clamp(value, 0, 59);
                break;
            default:
                seconds = Math.Clamp(value, 0, 59);
                break;
        }

        var next = new TimeSpan(days, hours, minutes, seconds);
        if (_negative && AllowNegative)
        {
            next = next.Negate();
        }

        await SetValueAsync(next);
    }

    private async Task HandleFieldKeyDownAsync(string unit, KeyboardEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        switch (args.Key)
        {
            case "ArrowUp":
                await StepUnitAsync(unit, 1);
                break;
            case "ArrowDown":
                await StepUnitAsync(unit, -1);
                break;
            case "PageUp":
                await StepUnitAsync(unit, 5);
                break;
            case "PageDown":
                await StepUnitAsync(unit, -5);
                break;
            case "Home":
                await SetUnitAsync(unit, 0);
                break;
            case "End":
                await SetUnitAsync(unit, unit == "days" ? MaxDays : 59);
                break;
        }
    }

    private async Task ToggleSignAsync()
    {
        if (!AllowNegative || Disabled || ReadOnly)
        {
            return;
        }

        _negative = !_negative;
        var magnitude = BaseValue.Duration();
        await SetValueAsync(_negative ? magnitude.Negate() : magnitude, forceText: true);
    }

    private async Task ClearAsync()
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _negative = false;
        await SetValueAsync(null);
    }

    private async Task SetValueAsync(TimeSpan? value, bool forceText = false)
    {
        TimeSpan? next = value is null ? null : Normalize(value.Value);

        if (forceText || _editing || !Nullable.Equals(next, Value))
        {
            _editing = false;
            _text = Format(next, ShowDays, ShowSeconds);
        }

        if (Nullable.Equals(next, Value))
        {
            return;
        }

        Value = next;
        _lastValue = next;
        _negative = next < TimeSpan.Zero;

        await ValueChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
    }

    private TimeSpan Normalize(TimeSpan value)
    {
        var step = Step > TimeSpan.Zero ? Step : TimeSpan.FromSeconds(1);
        var steps = Math.Round(value.Ticks / (double)step.Ticks, MidpointRounding.AwayFromZero);
        var ticks = steps * step.Ticks;

        if (ticks > TimeSpan.MaxValue.Ticks)
        {
            ticks = TimeSpan.MaxValue.Ticks;
        }
        else if (ticks < TimeSpan.MinValue.Ticks)
        {
            ticks = TimeSpan.MinValue.Ticks;
        }

        var result = TimeSpan.FromTicks((long)ticks);

        if (!ShowSeconds)
        {
            var minutes = Math.Round(
                result.Ticks / (double)TimeSpan.TicksPerMinute,
                MidpointRounding.AwayFromZero);
            result = TimeSpan.FromTicks((long)Math.Clamp(
                minutes * TimeSpan.TicksPerMinute,
                (double)TimeSpan.MinValue.Ticks,
                TimeSpan.MaxValue.Ticks));
        }

        if (!AllowNegative && result < TimeSpan.Zero)
        {
            result = TimeSpan.Zero;
        }

        if (result < Min)
        {
            result = Min;
        }

        if (result > Max)
        {
            result = Max;
        }

        return result;
    }

    private async Task OpenPickerAsync()
    {
        if (Disabled || Inline)
        {
            return;
        }

        if (_popover is not null)
        {
            await _popover.ShowAsync();
        }
    }

    private async Task ClosePickerAsync()
    {
        if (Inline)
        {
            return;
        }

        if (_popover is not null)
        {
            await _popover.CloseAsync();
        }
    }

    private sealed record DurationUnit(string Key, string Label, int Value, int Maximum);
}
