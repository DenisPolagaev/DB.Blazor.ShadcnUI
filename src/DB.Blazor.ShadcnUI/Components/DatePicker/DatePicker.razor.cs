using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>DatePicker</c>: a typable date field plus a popover with the library
/// <see cref="Calendar"/> and an optional <see cref="TimePicker"/> row.
/// </summary>
/// <remarks>
/// <para>
/// The component is the composition the shadcn/ui date-picker examples build by hand
/// (<c>Popover</c> + <c>Calendar</c> + a trigger button), promoted to one field with a value
/// contract: <c>Value</c> is a <see cref="DateTime"/> (or <c>null</c>), <see cref="Min"/>/
/// <see cref="Max"/> clamp both typed and picked values, and <see cref="ShowTime"/> adds the time
/// part. It follows Radzen's <c>RadzenDatePicker</c> contract for manual input, bounds and the
/// optional time UI, but uses only DateOnly arithmetic and the library primitives.
/// </para>
/// <para>
/// Typed text is parsed with the culture's own patterns and with the common <c>dd.MM.yyyy</c> /
/// <c>yyyy-MM-dd</c> conventions (an optional <c>HH:mm[:ss]</c> or <c>h:mm AM/PM</c> time is
/// accepted). Enter commits, Escape reverts, and blur commits a valid draft. A clear button empties
/// the value; <see cref="ShadcnEditableFieldBase.ReadOnly"/> and <see cref="ShadcnFieldBase.Disabled"/> block changes.
/// </para>
/// <para>
/// Selecting a day publishes immediately and closes the popover; in <see cref="ShowTime"/> mode the
/// popover stays open so the time row can be adjusted. The date part is always taken from the
/// calendar and the time part from the time row, so choosing a new day keeps the current time.
/// </para>
/// </remarks>
public partial class DatePicker : ShadcnTextInputBase<DateTime?>, IDisposable
{
    private readonly EditContextValidationWatcher _validationWatcher;
    private Popover? _popover;
    private string? _text;
    private bool _editing;
    private DateOnly? _date;
    private TimeOnly? _time;
    private DateTime? _lastValue;
    private string? _lastFormatKey;
    private bool _lastOpen;
    private readonly List<DateOnly> _dates = [];
    private IReadOnlyList<DateOnly>? _datesView;
    private IReadOnlyList<DateOnly>? _lastValuesParameter;
    private bool _datesInitialized;

    /// <summary>Creates the picker and its validation-state watcher.</summary>
    public DatePicker()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>The ambient form context, used only to notify <c>EditForm</c> and read validity.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Adds the time part to the value, the text format and the popover.</summary>
    [Parameter]
    public bool ShowTime { get; set; }

    /// <summary>Adds seconds to the time row and to the text format.</summary>
    [Parameter]
    public bool ShowSeconds { get; set; }

    /// <summary>Uses a 24-hour clock by default; set to <c>false</c> for AM/PM.</summary>
    [Parameter]
    public bool Use24Hour { get; set; } = true;

    /// <summary>Minute grid and arrow-key step of the time row; values below one are treated as one.</summary>
    [Parameter]
    public int MinuteStep { get; set; } = 1;

    /// <summary>Earliest selectable date/time, inclusive.</summary>
    [Parameter]
    public DateTime? Min { get; set; }

    /// <summary>Latest selectable date/time, inclusive.</summary>
    [Parameter]
    public DateTime? Max { get; set; }

    /// <summary>
    /// Standard or custom .NET date format used for display and, when possible, for parsing. When
    /// <c>null</c> the culture's short date pattern is used (plus the time segment in
    /// <see cref="ShowTime"/> mode).
    /// </summary>
    [Parameter]
    public string? Format { get; set; }

    /// <summary>
    /// Culture used for display and parsing; <c>null</c> follows
    /// <see cref="ShadcnLocalizer.CurrentCulture"/>.
    /// </summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>Controlled open state of the popover (<c>@bind-Open</c>).</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open-state callback; when omitted the picker still tracks its own state.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Shows the clear button while a value is set; <c>true</c> by default.</summary>
    [Parameter]
    public bool Clearable { get; set; } = true;

    /// <summary>Allows typing a value; when <c>false</c> the input is read-only and only the calendar is used.</summary>
    [Parameter]
    public bool AllowManualInput { get; set; } = true;

    /// <summary>Second grid of the time row, forwarded to <see cref="TimePicker.SecondStep"/>; below one is treated as one.</summary>
    [Parameter]
    public int SecondsStep { get; set; } = 1;

    /// <summary>Optional content rendered below the calendar/time panel as the popover footer.</summary>
    [Parameter]
    public RenderFragment? FooterTemplate { get; set; }

    /// <summary>
    /// Extra day matcher forwarded to <see cref="Calendar.DisabledDays"/>: a day for which this
    /// returns <c>true</c> cannot be picked. <see cref="ShadcnFieldBase.Disabled"/> and <see cref="ShadcnEditableFieldBase.ReadOnly"/>
    /// still disable every day regardless of this predicate.
    /// </summary>
    [Parameter]
    public Func<DateOnly, bool>? DisabledDays { get; set; }

    /// <summary>
    /// Customises a day cell: the fragment is appended to the day button content (the calendar's
    /// <see cref="Calendar.DayContent"/> hook) and receives the cell's date. The day number and
    /// the selection/keyboard wiring are kept, so this is for extra content (a price, a dot)
    /// rather than a replacement button. Use <see cref="Calendar.DayButton"/> directly for a
    /// full replacement.
    /// </summary>
    [Parameter]
    public RenderFragment<DateOnly>? DateRender { get; set; }

    /// <summary>
    /// Renders the calendar (and the optional time row/footer) in place instead of inside a
    /// popover. No trigger is rendered and no floating panel is created; the field still works
    /// as a typable input above the inline panel.
    /// </summary>
    [Parameter]
    public bool Inline { get; set; }

    /// <summary>
    /// Switches the picker to multiple selection: the calendar becomes
    /// <see cref="CalendarMode.Multiple"/> and reports through <see cref="Values"/> /
    /// <see cref="ValuesChanged"/> instead of <c>Value</c>. The text field is read-only in
    /// this mode (it shows the formatted list). <c>Value</c> still drives the default
    /// single mode.
    /// </summary>
    [Parameter]
    public bool Multiple { get; set; }

    /// <summary>
    /// The selected dates in <see cref="Multiple"/> mode (calendar's
    /// <see cref="Calendar.SelectedDates"/>). Ignored in single mode.
    /// </summary>
    [Parameter]
    public IReadOnlyList<DateOnly>? Values { get; set; }

    /// <summary>Raised with the new date set whenever a day is toggled in <see cref="Multiple"/> mode.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<DateOnly>> ValuesChanged { get; set; }

    /// <summary>
    /// Expression for the multiple selection when the picker is used inside an <c>EditForm</c>.
    /// Used instead of <see cref="ShadcnValueBase{TValue}.ValueExpression"/> while <see cref="Multiple"/> is set.
    /// </summary>
    [Parameter]
    public System.Linq.Expressions.Expression<Func<IReadOnlyList<DateOnly>>>? ValuesExpression { get; set; }

    /// <summary>
    /// Initial selection of an uncontrolled <see cref="Multiple"/> picker; read once, so a later
    /// parent change must go through <see cref="Values"/>.
    /// </summary>
    [Parameter]
    public IReadOnlyList<DateOnly>? DefaultValues { get; set; }

    /// <summary>
    /// The month the calendar opens on (and the month the year dropdown starts from), independent
    /// of the selected value. When <c>null</c> the calendar anchors on the selection or today.
    /// </summary>
    [Parameter]
    public DateOnly? InitialViewDate { get; set; }

    /// <summary>
    /// Explicit bounds of the calendar's year dropdown. When set, the calendar caption switches to
    /// the month/year dropdown so the range is visible and selectable; when <c>null</c> the
    /// caption stays the default label and the dropdown (if any) uses the date bounds.
    /// </summary>
    [Parameter]
    public CalendarYearRange? YearRange { get; set; }

    /// <summary>
    /// Overrides how typed text is parsed. Return the parsed value or <c>null</c> to reject the
    /// draft (which reverts to the committed value). When <c>null</c> the built-in
    /// culture/common/ISO parser is used. The returned value is still clamped to
    /// <see cref="Min"/>/<see cref="Max"/>.
    /// </summary>
    [Parameter]
    public Func<string, DateTime?>? ParseInput { get; set; }

    /// <summary>
    /// Recognises relative date phrases in the typed input ("today", "tomorrow", "in 3 days",
    /// "next monday" and their Russian equivalents) in addition to the culture formats and
    /// <see cref="ParseInput"/>. Off by default; when <see cref="ParseInput"/> is supplied it is
    /// tried first and the natural-language parser is used as a fallback.
    /// </summary>
    [Parameter]
    public bool NaturalLanguageInput { get; set; }

    /// <summary>
    /// Quick-action presets rendered above the calendar (for example "Today", "Tomorrow",
    /// "In 7 days", or a clearing preset). Ignored by <see cref="Multiple"/> only for clearing:
    /// selecting a preset toggles that date in the multiple selection.
    /// </summary>
    [Parameter]
    public IReadOnlyList<DatePickerPreset>? Presets { get; set; }

    /// <summary>Replaces the default preset button label with arbitrary content.</summary>
    [Parameter]
    public RenderFragment<DatePickerPreset>? PresetTemplate { get; set; }

    /// <summary>The culture used for formatting and parsing.</summary>
    private CultureInfo EffectiveCulture => Culture ?? ShadcnLocalizer.CurrentCulture;

    /// <summary>The minute step actually applied; a non-positive value falls back to <c>1</c>.</summary>
    private int EffectiveMinuteStep => Math.Clamp(MinuteStep, 1, 60);

    /// <summary>The second step actually applied; a non-positive value falls back to <c>1</c>.</summary>
    private int EffectiveSecondsStep => Math.Clamp(SecondsStep, 1, 60);

    /// <summary>
    /// The earliest bound actually applied. An inverted <see cref="Min"/>/<see cref="Max"/> pair is
    /// swapped so the calendar never receives an empty range.
    /// </summary>
    private DateTime? EffectiveMin => Min.HasValue && Max.HasValue && Min.Value > Max.Value ? Max : Min;

    /// <summary>The latest bound actually applied; see <see cref="EffectiveMin"/>.</summary>
    private DateTime? EffectiveMax => Min.HasValue && Max.HasValue && Min.Value > Max.Value ? Min : Max;

    /// <summary>The date shown by the calendar (the time is edited separately).</summary>
    private DateOnly? CalendarDate => _date;

    /// <summary>The time shown by the time row.</summary>
    private TimeOnly? SelectedTime => _time;

    /// <summary>The first day the calendar allows.</summary>
    private DateOnly? FromDate => EffectiveMin is { } min ? DateOnly.FromDateTime(min) : null;

    /// <summary>The last day the calendar allows.</summary>
    private DateOnly? ToDate => EffectiveMax is { } max ? DateOnly.FromDateTime(max) : null;

    /// <summary>
    /// The effective day matcher: every day is disabled while the field is read-only/disabled,
    /// otherwise the consumer's <see cref="DisabledDays"/> applies.
    /// </summary>
    private Func<DateOnly, bool>? EffectiveDisabledDays =>
        Disabled || ReadOnly ? AlwaysDisabled : DisabledDays;

    /// <summary>The rendered text: the raw draft while editing, the formatted value otherwise.</summary>
    private string? RenderedText => Multiple ? FormatValues() : _text ?? FormatValue(Value);

    /// <summary>True when the clear button can be shown.</summary>
    private bool CanClear =>
        Clearable && !Disabled && !ReadOnly && (Multiple ? _dates.Count > 0 : Value is not null);

    /// <summary>True when typing is blocked (read-only, manual input disabled or multiple mode).</summary>
    private bool InputReadOnly => ReadOnly || !AllowManualInput || Multiple;

    /// <summary>The calendar selection model driven by the picker mode.</summary>
    private CalendarMode CalendarSelectionMode => Multiple ? CalendarMode.Multiple : CalendarMode.Single;

    /// <summary>True when the year dropdown should be shown because <see cref="YearRange"/> is set.</summary>
    private CalendarCaptionLayout CalendarCaption =>
        YearRange is null ? CalendarCaptionLayout.Label : CalendarCaptionLayout.Dropdown;

    /// <summary>The selected dates passed to the calendar, refreshed only when the set changes.</summary>
    private IReadOnlyList<DateOnly>? CalendarDates => _datesView;

    /// <summary>Placeholder shown while the value is empty.</summary>
    private string? EffectivePlaceholder => Placeholder ?? ShadcnLocalizer.Get("Pick a date");

    /// <summary>
    /// The id of the optional time row: derived from the control id so the nested <c>TimePicker</c>
    /// never duplicates the date input's id inside the same field.
    /// </summary>
    private string? NestedTimeId => EffectiveId is { } id ? string.Concat(id, "-time") : null;

    /// <summary>The expression the form notification uses, matching the active selection mode.</summary>
    private System.Linq.Expressions.Expression? BoundExpression =>
        Multiple ? (System.Linq.Expressions.Expression?)ValuesExpression ?? ValueExpression : ValueExpression;

    /// <summary>True when the bound field currently has validation messages.</summary>
    private bool IsInvalid
    {
        get
        {
            if (AdditionalAttributes is { } attributes)
            {
                foreach (var attribute in attributes)
                {
                    if (string.Equals(attribute.Key, "aria-invalid", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(attribute.Value?.ToString(), "true", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return EditContextBridge.IsInvalid(CurrentEditContext, BoundExpression);
        }
    }

    /// <summary>True when the field is invalid, whether from the <c>EditForm</c> or the enclosing <c>Field</c>.</summary>
    private bool Invalid => IsInvalid || FieldInvalid;

    /// <summary>The root <c>aria-invalid</c>, unless the consumer already splatted one.</summary>
    private string? RootAriaInvalid => Invalid && !HasAdditionalAttribute("aria-invalid") ? "true" : null;

    /// <summary>The root <c>data-invalid</c>, unless the consumer already splatted one.</summary>
    private string? RootDataInvalid => Invalid && !HasAdditionalAttribute("data-invalid") ? "true" : null;

    /// <summary>The cache key that tells the text to reformat when an option changes.</summary>
    private string FormatKey => $"{EffectiveCulture.Name}|{Format}|{ShowTime}|{ShowSeconds}|{Use24Hour}";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);

        var formatKey = FormatKey;
        if (!string.Equals(formatKey, _lastFormatKey, StringComparison.Ordinal))
        {
            _lastFormatKey = formatKey;
            _editing = false;
            _text = FormatValue(Value);
        }

        if (!Nullable.Equals(Value, _lastValue))
        {
            _lastValue = Value;
            _editing = false;
            AdoptValue(Value);
            _text = FormatValue(Value);
        }

        if (Open != _lastOpen)
        {
            _lastOpen = Open;
            _editing = false;
            AdoptValue(Value);
            _text = FormatValue(Value);
        }

        if (!_datesInitialized)
        {
            _datesInitialized = true;
            _lastValuesParameter = Values;
            var initial = Values ?? DefaultValues;
            if (initial is not null)
            {
                _dates.AddRange(initial);
                _datesView = initial;
            }
        }
        else if (!ReferenceEquals(Values, _lastValuesParameter))
        {
            _lastValuesParameter = Values;
            if (Values is not null)
            {
                _dates.Clear();
                _dates.AddRange(Values);
                _datesView = Values;
            }
            else if (Multiple)
            {
                _dates.Clear();
                _datesView = Array.Empty<DateOnly>();
            }
        }
    }

    /// <summary>Formats <paramref name="value"/> with the configured culture and pattern.</summary>
    /// <param name="value">The value to format.</param>
    /// <param name="culture">The display culture.</param>
    /// <param name="format">The .NET format string, or <c>null</c> for the culture's short date.</param>
    /// <param name="showTime">Whether to include the time part.</param>
    /// <param name="showSeconds">Whether to include seconds.</param>
    /// <param name="use24Hour">Whether to use a 24-hour clock.</param>
    public static string FormatDate(
        DateTime? value,
        CultureInfo culture,
        string? format = null,
        bool showTime = false,
        bool showSeconds = false,
        bool use24Hour = true)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return value is { } date
            ? DateInputFormat.Format(date, culture, format, showTime, showSeconds, use24Hour)
            : string.Empty;
    }

    /// <summary>
    /// Parses the common date formats (the culture's patterns, <c>dd.MM.yyyy</c> and
    /// <c>yyyy-MM-dd</c>), each with an optional time.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="culture">The culture whose date patterns and separators are used.</param>
    /// <param name="value">The parsed date.</param>
    /// <returns><c>true</c> when the text is a date.</returns>
    public static bool TryParse(string? text, CultureInfo culture, out DateTime value)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return DateInputFormat.TryParse(text, culture, format: null, out value, out _);
    }

    private static bool AlwaysDisabled(DateOnly date) => true;

    private static DateTime AtMidnight(DateTime value) =>
        new(value.Year, value.Month, value.Day, 0, 0, 0, value.Kind);

    /// <summary>Formats a value with the instance options.</summary>
    private string FormatValue(DateTime? value) =>
        FormatDate(value, EffectiveCulture, Format, ShowTime, ShowSeconds, Use24Hour);

    /// <summary>Formats the multiple selection as a comma-separated, date-sorted list.</summary>
    private string FormatValues()
    {
        if (_dates.Count == 0)
        {
            return string.Empty;
        }

        var sorted = new List<DateOnly>(_dates);
        sorted.Sort();
        var formatted = new string[sorted.Count];
        for (var index = 0; index < sorted.Count; index++)
        {
            formatted[index] = DateInputFormat.Format(
                sorted[index].ToDateTime(TimeOnly.MinValue),
                EffectiveCulture,
                Format,
                showTime: false,
                showSeconds: false,
                use24Hour: true);
        }

        return string.Join(", ", formatted);
    }

    /// <summary>Invokes <see cref="DateRender"/> for the calendar's day-content hook.</summary>
    private RenderFragment RenderDayContent(CalendarDay day) => DateRender!.Invoke(day.Date);

    /// <summary>The calendar day-content fragment, or <c>null</c> to keep the built-in content.</summary>
    private RenderFragment<CalendarDay>? CalendarDayContent =>
        DateRender is null ? null : RenderDayContent;

    /// <summary>Adopts an external value into the calendar/time state.</summary>
    private void AdoptValue(DateTime? value)
    {
        _date = value is { } date ? DateOnly.FromDateTime(date) : null;
        _time = value is { } time ? TimeOnly.FromDateTime(time) : null;
    }

    /// <summary>Combines a calendar day with a time, keeping the value's <see cref="DateTime.Kind"/>.</summary>
    private DateTime Combine(DateOnly date, TimeOnly? time)
    {
        var kind = Value?.Kind ?? DateTimeKind.Unspecified;
        var clock = time ?? TimeOnly.MinValue;
        return new DateTime(
            date.Year,
            date.Month,
            date.Day,
            clock.Hour,
            clock.Minute,
            ShowSeconds ? clock.Second : 0,
            kind);
    }

    /// <summary>Clamps a value into <see cref="Min"/>..<see cref="Max"/> (dates only when time is off).</summary>
    private DateTime Clamp(DateTime value)
    {
        if (!ShowTime)
        {
            var date = DateOnly.FromDateTime(value);
            if (EffectiveMin is { } min && date < DateOnly.FromDateTime(min))
            {
                return AtMidnight(min);
            }

            if (EffectiveMax is { } max && date > DateOnly.FromDateTime(max))
            {
                return AtMidnight(max);
            }

            return AtMidnight(value);
        }

        if (EffectiveMin is { } minValue && value < minValue)
        {
            return minValue;
        }

        if (EffectiveMax is { } maxValue && value > maxValue)
        {
            return maxValue;
        }

        return value;
    }

    /// <summary>Parses the draft with the instance culture/format, or the consumer's <see cref="ParseInput"/>.</summary>
    private bool TryParseDraft(string text, out DateTime value, out bool hasTime)
    {
        if (ParseInput is { } parse)
        {
            if (parse(text) is { } parsed)
            {
                value = parsed;
                hasTime = parsed.TimeOfDay != TimeSpan.Zero;
                return true;
            }
        }

        if (NaturalLanguageInput &&
            DateNaturalLanguage.TryParse(text, DateTime.Today, EffectiveCulture, out var natural))
        {
            value = natural;
            hasTime = false;
            return true;
        }

        if (ParseInput is not null)
        {
            value = default;
            hasTime = false;
            return false;
        }

        return DateInputFormat.TryParse(text, EffectiveCulture, Format, out value, out hasTime);
    }

    /// <summary>Applies a quick preset to the single or multiple selection.</summary>
    private async Task ApplyPresetAsync(DatePickerPreset preset)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var date = preset.Evaluate(DateTime.Today);
        if (Multiple)
        {
            if (date is null)
            {
                if (_dates.Count > 0)
                {
                    await SetValuesAsync(Array.Empty<DateOnly>());
                }

                return;
            }

            var day = DateOnly.FromDateTime(date.Value);
            if (DisabledDays?.Invoke(day) == true ||
                FromDate is { } from && day < from ||
                ToDate is { } to && day > to)
            {
                return;
            }

            var next = new List<DateOnly>(_dates);
            if (!next.Remove(day))
            {
                next.Add(day);
            }

            next.Sort();
            await SetValuesAsync(next);
            return;
        }

        if (date is null)
        {
            await SetValueAsync(null);
        }
        else
        {
            var next = Clamp(ShowTime ? date.Value : AtMidnight(date.Value));
            if (DisabledDays?.Invoke(DateOnly.FromDateTime(next)) == true)
            {
                return;
            }

            await SetValueAsync(next);
        }

        if (!ShowTime)
        {
            await ClosePickerAsync();
        }
    }

    /// <summary>Replaces the multiple selection and publishes it.</summary>
    private async Task SetValuesAsync(IReadOnlyList<DateOnly> values)
    {
        _dates.Clear();
        _dates.AddRange(values);
        _datesView = values;
        Values = values;
        await ValuesChanged.InvokeAsync(values);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
        await InvokeAsync(StateHasChanged);
    }

    private async Task HandleDatesChangedAsync(IReadOnlyList<DateOnly> dates)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _dates.Clear();
        _dates.AddRange(dates);
        _datesView = dates;
        Values = dates;
        await ValuesChanged.InvokeAsync(dates);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
    }

    /// <summary>True when the extra attributes already carry <paramref name="name"/>.</summary>
    private bool HasAdditionalAttribute(string name)
    {
        if (AdditionalAttributes is not { } attributes)
        {
            return false;
        }

        foreach (var key in attributes.Keys)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        if (Disabled || InputReadOnly)
        {
            return;
        }

        _text = args.Value?.ToString() ?? string.Empty;
        _editing = true;
        await Task.CompletedTask;
    }

    private async Task HandleBlurAsync(FocusEventArgs args)
    {
        if (Disabled || InputReadOnly || !_editing)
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
                if (!InputReadOnly)
                {
                    await CommitTextAsync();
                }

                break;

            case "Escape":
                _editing = false;
                _text = FormatValue(Value);
                break;
        }
    }

    /// <summary>Commits the typed draft on Enter or blur; an invalid draft restores the committed text.</summary>
    private async Task CommitTextAsync()
    {
        if (!_editing)
        {
            return;
        }

        _editing = false;
        var text = _text?.Trim() ?? string.Empty;

        if (text.Length == 0)
        {
            await SetValueAsync(null);
            return;
        }

        if (!TryParseDraft(text, out var parsed, out var hasTime))
        {
            _text = FormatValue(Value);
            return;
        }

        var next = ShowTime
            ? Combine(DateOnly.FromDateTime(parsed), hasTime ? TimeOnly.FromDateTime(parsed) : _time)
            : parsed;

        await SetValueAsync(Clamp(next));
        _text = FormatValue(Value);
    }

    private async Task HandleDaySelectedAsync(DateOnly? date)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        if (date is null)
        {
            await SetValueAsync(null);
            if (!ShowTime)
            {
                await ClosePickerAsync();
            }

            return;
        }

        await SetValueAsync(Clamp(Combine(date.Value, _time)));

        if (!ShowTime)
        {
            await ClosePickerAsync();
        }
    }

    private async Task HandleTimeChangedAsync(TimeOnly? time)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _time = time;

        if (_date is not { } date)
        {
            return;
        }

        await SetValueAsync(Clamp(Combine(date, time)));
    }

    private async Task HandleClearAsync()
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        if (Multiple)
        {
            if (_dates.Count > 0)
            {
                await SetValuesAsync(Array.Empty<DateOnly>());
            }

            return;
        }

        await SetValueAsync(null);
    }

    /// <summary>Publishes a value and notifies the form field after the bound model changed.</summary>
    private async Task SetValueAsync(DateTime? value)
    {
        _editing = false;
        _text = FormatValue(value);
        AdoptValue(value);
        _lastValue = value;

        if (Nullable.Equals(value, Value))
        {
            return;
        }

        Value = value;
        await ValueChanged.InvokeAsync(value);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
    }

    private async Task HandleOpenChangedAsync(bool open)
    {
        if (open && Disabled)
        {
            Open = false;
            _lastOpen = false;
            _editing = false;
            AdoptValue(Value);
            _text = FormatValue(Value);
            await InvokeAsync(StateHasChanged);
            return;
        }

        if (Open == open)
        {
            return;
        }

        Open = open;
        _lastOpen = open;
        _editing = false;
        AdoptValue(Value);
        _text = FormatValue(Value);
        await OpenChanged.InvokeAsync(open);
    }

    private async Task OpenPickerAsync()
    {
        if (Disabled)
        {
            return;
        }

        await HandleOpenChangedAsync(true);
        await InvokeAsync(StateHasChanged);
    }

    private async Task ClosePickerAsync()
    {
        if (!Open)
        {
            return;
        }

        Open = false;
        _lastOpen = false;
        await OpenChanged.InvokeAsync(false);
        await InvokeAsync(StateHasChanged);
    }

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass("cn-date-picker relative flex w-full min-w-0 items-center"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("class", Classes),
        ("style", Styles));

    private string? InputClasses =>
        Cn.Join(
            "cn-input h-9 w-full min-w-0 rounded-md border border-input bg-transparent px-3 py-1 pr-20 " +
            "text-base tabular-nums shadow-xs outline-none transition-[color,box-shadow] " +
            "placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50 " +
            "read-only:cursor-default md:text-sm",
            Invalid ? "border-destructive ring-destructive/20" : null);

    /// <inheritdoc />
    public void Dispose()
    {
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
