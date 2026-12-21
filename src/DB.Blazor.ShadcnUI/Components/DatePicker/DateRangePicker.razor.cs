using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>DateRangePicker</c>: the <see cref="DatePicker"/> field for a
/// <see cref="DateRange"/> value, with a two-month <see cref="Calendar"/> in range mode and an
/// optional pair of time rows.
/// </summary>
/// <remarks>
/// <para>
/// The contract follows Radzen's <c>RadzenDateRangePicker</c>: the first day click starts the
/// range, the second completes it (a click before the pending start restarts the selection), a
/// hover previews the prospective range, and the pair is published in chronological order. The port
/// reuses the library <see cref="Calendar"/> range mode instead of a separate calendar.
/// </para>
/// <para>
/// Typed text uses the same culture-aware parser as <see cref="DatePicker"/> and accepts the two
/// dates separated by <c> - </c>, an en dash or an em dash. <see cref="Min"/> and
/// <see cref="Max"/> clamp both ends; <see cref="ShowTime"/> adds a start and an end time row and
/// includes the time in the text format.
/// </para>
/// </remarks>
public partial class DateRangePicker : ShadcnTextInputBase<DateRange?>, IDisposable
{
    private static readonly string[] RangeSeparators = [" - ", " – ", " — ", "–", "—"];

    private readonly EditContextValidationWatcher _validationWatcher;
    private Popover? _popover;
    private string? _text;
    private bool _editing;
    private CalendarRange _range;
    private TimeOnly? _startTime;
    private TimeOnly? _endTime;
    private DateRange? _lastValue;
    private string? _lastFormatKey;
    private bool _lastOpen;

    /// <summary>Creates the picker and its validation-state watcher.</summary>
    public DateRangePicker()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>The ambient form context, used only to notify <c>EditForm</c> and read validity.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Adds the time part to both ends, the text format and the popover.</summary>
    [Parameter]
    public bool ShowTime { get; set; }

    /// <summary>Adds seconds to the time rows and to the text format.</summary>
    [Parameter]
    public bool ShowSeconds { get; set; }

    /// <summary>Uses a 24-hour clock by default; set to <c>false</c> for AM/PM.</summary>
    [Parameter]
    public bool Use24Hour { get; set; } = true;

    /// <summary>Minute grid and arrow-key step of the time rows; values below one are treated as one.</summary>
    [Parameter]
    public int MinuteStep { get; set; } = 1;

    /// <summary>Second grid of the time rows, forwarded to <see cref="TimePicker.SecondStep"/>; below one is treated as one.</summary>
    [Parameter]
    public int SecondsStep { get; set; } = 1;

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

    /// <summary>How many month grids the calendar shows side by side; <c>2</c> by default.</summary>
    [Parameter]
    public int NumberOfMonths { get; set; } = 2;

    /// <summary>
    /// Extra day matcher forwarded to <see cref="Calendar.DisabledDays"/>: a day for which this
    /// returns <c>true</c> cannot be picked. <see cref="ShadcnFieldBase.Disabled"/> and
    /// <c>ReadOnly</c> still disable every day regardless of this predicate.
    /// </summary>
    [Parameter]
    public Func<DateOnly, bool>? DisabledDays { get; set; }

    /// <summary>
    /// Renders the calendar (and the optional time rows/footer) in place instead of inside a
    /// popover. No trigger is rendered and no floating panel is created; the field still works
    /// as a typable range input above the inline panel.
    /// </summary>
    [Parameter]
    public bool Inline { get; set; }

    /// <summary>
    /// Overrides how typed range text is parsed. Return the parsed range or <c>null</c> to reject
    /// the draft. The returned value is still normalized and clamped to <see cref="Min"/>/<see cref="Max"/>.
    /// </summary>
    [Parameter]
    public Func<string, DateRange?>? ParseInput { get; set; }

    /// <summary>
    /// Customises a day cell: the fragment is appended to the day button content and receives the
    /// cell's date.
    /// </summary>
    [Parameter]
    public RenderFragment<DateOnly>? DateRender { get; set; }

    /// <summary>Optional content rendered below the calendar/time panel as the popover footer.</summary>
    [Parameter]
    public RenderFragment? FooterTemplate { get; set; }

    /// <summary>
    /// The month the calendar opens on, independent of the selected value. When <c>null</c> the
    /// calendar anchors on the range start or today.
    /// </summary>
    [Parameter]
    public DateOnly? InitialViewDate { get; set; }

    /// <summary>
    /// Explicit bounds of the calendar's year dropdown. When set, the calendar caption switches to
    /// the month/year dropdown so the range is visible and selectable.
    /// </summary>
    [Parameter]
    public CalendarYearRange? YearRange { get; set; }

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

    /// <summary>True when the year dropdown should be shown because <see cref="YearRange"/> is set.</summary>
    private CalendarCaptionLayout CalendarCaption =>
        YearRange is null ? CalendarCaptionLayout.Label : CalendarCaptionLayout.Dropdown;

    /// <summary>The calendar day-content fragment, or <c>null</c> to keep the built-in content.</summary>
    private RenderFragment<CalendarDay>? CalendarDayContent =>
        DateRender is null ? null : RenderDayContent;

    /// <summary>The month count actually rendered.</summary>
    private int EffectiveMonths => Math.Max(1, NumberOfMonths);

    /// <summary>The range shown by the calendar (the times are edited separately).</summary>
    private CalendarRange SelectedRange => _range;

    /// <summary>The start time shown by the first time row.</summary>
    private TimeOnly? SelectedStartTime => _startTime;

    /// <summary>The end time shown by the second time row.</summary>
    private TimeOnly? SelectedEndTime => _endTime;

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
    private string? RenderedText => _text ?? FormatRange(Value);

    /// <summary>True when the clear button can be shown.</summary>
    private bool CanClear => Clearable && !Disabled && !ReadOnly && !IsEmpty(Value);

    /// <summary>True when typing is blocked (read-only or manual input disabled).</summary>
    private bool InputReadOnly => ReadOnly || !AllowManualInput;

    /// <summary>Placeholder shown while the value is empty.</summary>
    private string? EffectivePlaceholder => Placeholder ?? ShadcnLocalizer.Get("Pick a date range");

    /// <summary>
    /// The id of the start time row: derived from the control id so the nested <c>TimePicker</c>
    /// never duplicates the range input's id inside the same field.
    /// </summary>
    private string? StartTimeId => EffectiveId is { } id ? string.Concat(id, "-start-time") : null;

    /// <summary>The id of the end time row; see <see cref="StartTimeId"/>.</summary>
    private string? EndTimeId => EffectiveId is { } id ? string.Concat(id, "-end-time") : null;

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

            return EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);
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
            _text = FormatRange(NormalizeRange(Value));
        }

        if (!Equals(Value, _lastValue))
        {
            _lastValue = Value;
            _editing = false;
            var normalized = NormalizeRange(Value);
            AdoptNormalized(normalized);
            _text = FormatRange(normalized);
        }

        if (Open != _lastOpen)
        {
            _lastOpen = Open;
            _editing = false;
            var committed = NormalizeRange(Value);
            AdoptNormalized(committed);
            _text = FormatRange(committed);
        }
    }

    /// <summary>Formats a range as <c>start - end</c> with the configured culture and pattern.</summary>
    /// <param name="value">The range to format.</param>
    /// <param name="culture">The display culture.</param>
    /// <param name="format">The .NET format string, or <c>null</c> for the culture's short date.</param>
    /// <param name="showTime">Whether to include the time part.</param>
    /// <param name="showSeconds">Whether to include seconds.</param>
    /// <param name="use24Hour">Whether to use a 24-hour clock.</param>
    public static string FormatRange(
        DateRange? value,
        CultureInfo culture,
        string? format = null,
        bool showTime = false,
        bool showSeconds = false,
        bool use24Hour = true)
    {
        ArgumentNullException.ThrowIfNull(culture);

        if (value is not { } range || range.IsEmpty)
        {
            return string.Empty;
        }

        var start = range.Start is { } from
            ? DateInputFormat.Format(from, culture, format, showTime, showSeconds, use24Hour)
            : string.Empty;
        var end = range.End is { } to
            ? DateInputFormat.Format(to, culture, format, showTime, showSeconds, use24Hour)
            : string.Empty;

        if (start.Length == 0)
        {
            return end;
        }

        return end.Length == 0 ? start : $"{start} - {end}";
    }

    /// <summary>
    /// Parses a range written as two dates separated by <c> - </c>, an en dash or an em dash. A
    /// single date parses as the range start.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="culture">The culture whose date patterns and separators are used.</param>
    /// <param name="value">The parsed range, with its ends in chronological order.</param>
    /// <returns><c>true</c> when the text is a range or a single date.</returns>
    public static bool TryParseRange(string? text, CultureInfo culture, out DateRange value)
    {
        ArgumentNullException.ThrowIfNull(culture);
        value = DateRange.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var input = text.Trim();
        if (!TrySplit(input, out var left, out var right))
        {
            if (!DateInputFormat.TryParse(input, culture, format: null, out var only, out _))
            {
                return false;
            }

            value = new DateRange(only, null);
            return true;
        }

        if (left.Length == 0 ||
            !DateInputFormat.TryParse(left, culture, format: null, out var from, out _))
        {
            return false;
        }

        DateTime? start = from;
        DateTime? end = null;

        if (right.Length > 0)
        {
            if (!DateInputFormat.TryParse(right, culture, format: null, out var to, out _))
            {
                return false;
            }

            end = to;
        }

        if (end is { } last && last < start)
        {
            (start, end) = (last, start);
        }

        value = new DateRange(start, end);
        return true;
    }

    private static bool AlwaysDisabled(DateOnly date) => true;

    private static bool IsEmpty(DateRange? value) =>
        value is not { } range || range.IsEmpty;

    private static DateTime AtMidnight(DateTime value) =>
        new(value.Year, value.Month, value.Day, 0, 0, 0, value.Kind);

    /// <summary>Invokes <see cref="DateRender"/> for the calendar's day-content hook.</summary>
    private RenderFragment RenderDayContent(CalendarDay day) => DateRender!.Invoke(day.Date);

    private DateTime Combine(DateOnly date, TimeOnly? time, DateTimeKind kind)
    {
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

    /// <summary>Formats a range with the instance options.</summary>
    private string FormatRange(DateRange? value) =>
        FormatRange(value, EffectiveCulture, Format, ShowTime, ShowSeconds, Use24Hour);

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

    private static bool TrySplit(string text, out string left, out string right)
    {
        foreach (var separator in RangeSeparators)
        {
            var index = text.IndexOf(separator, StringComparison.Ordinal);
            if (index >= 0)
            {
                left = text[..index].Trim();
                right = text[(index + separator.Length)..].Trim();
                return true;
            }
        }

        left = string.Empty;
        right = string.Empty;
        return false;
    }

    /// <summary>Normalizes order, drops an empty range and clamps both ends.</summary>
    private DateRange? NormalizeRange(DateRange? value)
    {
        if (value is not { } range || range.IsEmpty)
        {
            return null;
        }

        var start = range.Start;
        var end = range.End;

        // A range with only an end is not meaningful; treat that date as the start.
        if (start is null && end is not null)
        {
            start = end;
            end = null;
        }

        if (start is { } from && end is { } to && to < from)
        {
            (start, end) = (to, from);
        }

        start = ClampEndpoint(start);
        end = ClampEndpoint(end);

        if (start is { } clampedStart && end is { } clampedEnd && clampedEnd < clampedStart)
        {
            end = clampedStart;
        }

        return new DateRange(start, end);
    }

    /// <summary>Clamps one end into <see cref="Min"/>..<see cref="Max"/> (dates only when time is off).</summary>
    private DateTime? ClampEndpoint(DateTime? value)
    {
        if (value is not { } endpoint)
        {
            return null;
        }

        if (!ShowTime)
        {
            var date = DateOnly.FromDateTime(endpoint);
            if (EffectiveMin is { } min && date < DateOnly.FromDateTime(min))
            {
                return AtMidnight(min);
            }

            if (EffectiveMax is { } max && date > DateOnly.FromDateTime(max))
            {
                return AtMidnight(max);
            }

            return AtMidnight(endpoint);
        }

        if (EffectiveMin is { } minValue && endpoint < minValue)
        {
            return minValue;
        }

        if (EffectiveMax is { } maxValue && endpoint > maxValue)
        {
            return maxValue;
        }

        return endpoint;
    }

    private void AdoptNormalized(DateRange? value)
    {
        _range = ToCalendarRange(value);
        _startTime = value?.Start is { } start ? TimeOnly.FromDateTime(start) : null;
        _endTime = value?.End is { } end ? TimeOnly.FromDateTime(end) : null;
    }

    private static CalendarRange ToCalendarRange(DateRange? value)
    {
        if (value is not { } range)
        {
            return default;
        }

        return new CalendarRange(
            range.Start is { } start ? DateOnly.FromDateTime(start) : null,
            range.End is { } end ? DateOnly.FromDateTime(end) : null);
    }

    private static DateTimeKind KindOf(DateRange? value) =>
        value?.Start?.Kind ?? value?.End?.Kind ?? DateTimeKind.Unspecified;

    /// <summary>Parses the draft with the instance culture and format.</summary>
    private bool TryParseDraft(string text, out DateRange value)
    {
        value = DateRange.Empty;
        if (ParseInput is { } parse)
        {
            if (parse(text) is { } custom)
            {
                value = custom;
                return true;
            }

            return false;
        }

        var kind = KindOf(Value);

        if (!TrySplit(text, out var left, out var right))
        {
            if (!TryParseDateInput(text, out var only, out var onlyHasTime))
            {
                return false;
            }

            var single = ShowTime
                ? Combine(DateOnly.FromDateTime(only), onlyHasTime ? TimeOnly.FromDateTime(only) : _startTime, kind)
                : only;
            value = new DateRange(single, null);
            return true;
        }

        if (left.Length == 0 || !TryParseDateInput(left, out var from, out var fromHasTime))
        {
            return false;
        }

        var start = ShowTime
            ? Combine(DateOnly.FromDateTime(from), fromHasTime ? TimeOnly.FromDateTime(from) : _startTime, kind)
            : from;

        DateTime? end = null;
        if (right.Length > 0)
        {
            if (!TryParseDateInput(right, out var to, out var toHasTime))
            {
                return false;
            }

            end = ShowTime
                ? Combine(DateOnly.FromDateTime(to), toHasTime ? TimeOnly.FromDateTime(to) : _endTime, kind)
                : to;
        }

        value = new DateRange(start, end);
        return true;
    }

    private bool TryParseDateInput(string text, out DateTime value, out bool hasTime) =>
        DateInputFormat.TryParse(text, EffectiveCulture, Format, out value, out hasTime);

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
            await OpenPickerAsync();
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
                _text = FormatRange(NormalizeRange(Value));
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

        if (!TryParseDraft(text, out var parsed))
        {
            _text = FormatRange(NormalizeRange(Value));
            return;
        }

        await SetValueAsync(parsed);
        _text = FormatRange(NormalizeRange(Value));
    }

    private async Task HandleRangeSelectedAsync(CalendarRange range)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        if (range.From is null)
        {
            await SetValueAsync(null);
            await ClosePickerAsync();
            return;
        }

        if (range.To is null)
        {
            _range = range;
            _startTime ??= TimeOnly.MinValue;
            return;
        }

        var kind = KindOf(Value);
        var start = Combine(range.From.Value, _startTime ?? TimeOnly.MinValue, kind);
        var end = Combine(range.To.Value, _endTime ?? TimeOnly.MinValue, kind);
        if (range.From.Value == range.To.Value && end < start)
        {
            end = start;
        }

        await SetValueAsync(new DateRange(start, end));
        await ClosePickerAsync();
    }

    private async Task HandleStartTimeChangedAsync(TimeOnly? time)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _startTime = time;
        if (_range.From is { } from && _range.To is { } to && from == to &&
            _startTime is { } startClock && _endTime is { } endClock && startClock > endClock)
        {
            _endTime = startClock;
        }

        if (_range.To is null)
        {
            // A committed start-only range still publishes its time; a pending first click waits
            // for the second click before changing the bound value.
            if (_range.From is { } pendingFrom &&
                Value is { Start: { } committedStart, End: null } &&
                DateOnly.FromDateTime(committedStart) == pendingFrom)
            {
                var kind = KindOf(Value);
                var startValue = Combine(pendingFrom, _startTime ?? TimeOnly.MinValue, kind);
                await SetValueAsync(new DateRange(startValue, null));
            }

            return;
        }

        await PublishTimesAsync();
    }

    private async Task HandleEndTimeChangedAsync(TimeOnly? time)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _endTime = time;
        if (_range.From is { } from && _range.To is { } to && from == to &&
            _startTime is { } start && _endTime is { } end && end < start)
        {
            _startTime = end;
        }

        await PublishTimesAsync();
    }

    /// <summary>Re-publishes a complete range after one of its time rows changed.</summary>
    private async Task PublishTimesAsync()
    {
        if (_range.From is not { } from || _range.To is not { } to)
        {
            return;
        }

        var kind = KindOf(Value);
        var start = Combine(from, _startTime ?? TimeOnly.MinValue, kind);
        var end = Combine(to, _endTime ?? TimeOnly.MinValue, kind);
        await SetValueAsync(new DateRange(start, end));
    }

    private async Task HandleClearAsync()
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        await SetValueAsync(null);
    }

    /// <summary>Publishes a normalized value and notifies the form field after the bound model changed.</summary>
    private async Task SetValueAsync(DateRange? value)
    {
        _editing = false;
        var next = NormalizeRange(value);
        _text = FormatRange(next);
        AdoptNormalized(next);
        _lastValue = next;

        if (Equals(next, Value))
        {
            return;
        }

        Value = next;
        await ValueChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
    }

    private async Task HandleOpenChangedAsync(bool open)
    {
        if (open && Disabled)
        {
            Open = false;
            _lastOpen = false;
            _editing = false;
            var committedRange = NormalizeRange(Value);
            AdoptNormalized(committedRange);
            _text = FormatRange(committedRange);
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
        var committed = NormalizeRange(Value);
        AdoptNormalized(committed);
        _text = FormatRange(committed);
        await OpenChanged.InvokeAsync(open);
    }

    private async Task OpenPickerAsync()
    {
        if (Disabled || Inline)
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

    private string? Classes =>
        MergeClass("cn-date-picker cn-date-range-picker relative flex w-full min-w-0 items-center");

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
