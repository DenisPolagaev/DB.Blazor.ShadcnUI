using System.Globalization;
using System.Linq.Expressions;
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
/// contract: <see cref="Value"/> is a <see cref="DateTime"/> (or <c>null</c>), <see cref="Min"/>/
/// <see cref="Max"/> clamp both typed and picked values, and <see cref="ShowTime"/> adds the time
/// part. It follows Radzen's <c>RadzenDatePicker</c> contract for manual input, bounds and the
/// optional time UI, but uses only DateOnly arithmetic and the library primitives.
/// </para>
/// <para>
/// Typed text is parsed with the culture's own patterns and with the common <c>dd.MM.yyyy</c> /
/// <c>yyyy-MM-dd</c> conventions (an optional <c>HH:mm[:ss]</c> or <c>h:mm AM/PM</c> time is
/// accepted). Enter commits, Escape reverts, and blur commits a valid draft. A clear button empties
/// the value; <see cref="ReadOnly"/> and <see cref="Disabled"/> block changes.
/// </para>
/// <para>
/// Selecting a day publishes immediately and closes the popover; in <see cref="ShowTime"/> mode the
/// popover stays open so the time row can be adjusted. The date part is always taken from the
/// calendar and the time part from the time row, so choosing a new day keeps the current time.
/// </para>
/// </remarks>
public partial class DatePicker : ShadcnComponent, IDisposable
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

    /// <summary>Creates the picker and its validation-state watcher.</summary>
    public DatePicker()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>The ambient form context, used only to notify <c>EditForm</c> and read validity.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The selected date (and time when <see cref="ShowTime"/> is on), or <c>null</c> for an empty field.</summary>
    [Parameter]
    public DateTime? Value { get; set; }

    /// <summary>Value change callback; receives <c>null</c> when the field is cleared.</summary>
    [Parameter]
    public EventCallback<DateTime?> ValueChanged { get; set; }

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

    /// <summary>Placeholder for the text field; a localized "Pick a date" by default.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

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

    /// <summary>Disables typing, clearing and the popover trigger.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Makes the text field read-only and blocks day/time picks and clearing.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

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

    /// <summary>Native <c>name</c> of the text field, so plain forms post the formatted value.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Accessible name of the text field.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Expression for validation messages when the field is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<DateTime?>>? ValueExpression { get; set; }

    /// <summary>Marks the text field as required for form validation.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the text field, for <c>Label.For</c> and ARIA wiring. A splatted
    /// <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Second grid of the time row, forwarded to <see cref="TimePicker.SecondStep"/>; below one is treated as one.</summary>
    [Parameter]
    public int SecondsStep { get; set; } = 1;

    /// <summary>Optional content rendered below the calendar/time panel as the popover footer.</summary>
    [Parameter]
    public RenderFragment? FooterTemplate { get; set; }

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

    /// <summary>All days are non-selectable while the field is read-only (the calendar stays visible).</summary>
    private Func<DateOnly, bool>? DisabledDays => Disabled || ReadOnly ? AlwaysDisabled : null;

    /// <summary>The rendered text: the raw draft while editing, the formatted value otherwise.</summary>
    private string? RenderedText => _text ?? FormatValue(Value);

    /// <summary>True when the clear button can be shown.</summary>
    private bool CanClear => Clearable && !Disabled && !ReadOnly && Value is not null;

    /// <summary>True when typing is blocked (read-only or manual input disabled).</summary>
    private bool InputReadOnly => ReadOnly || !AllowManualInput;

    /// <summary>Placeholder shown while the value is empty.</summary>
    private string? EffectivePlaceholder => Placeholder ?? ShadcnLocalizer.Get("Pick a date");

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

    /// <summary>The root <c>aria-invalid</c>, unless the consumer already splatted one.</summary>
    private string? RootAriaInvalid => IsInvalid && !HasAdditionalAttribute("aria-invalid") ? "true" : null;

    /// <summary>The root <c>data-invalid</c>, unless the consumer already splatted one.</summary>
    private string? RootDataInvalid => IsInvalid && !HasAdditionalAttribute("data-invalid") ? "true" : null;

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
            _text = FormatValue(Value);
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

    /// <summary>Parses the draft with the instance culture and format.</summary>
    private bool TryParseDraft(string text, out DateTime value, out bool hasTime) =>
        DateInputFormat.TryParse(text, EffectiveCulture, Format, out value, out hasTime);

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
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
    }

    private async Task HandleOpenChangedAsync(bool open)
    {
        if (open && Disabled)
        {
            Open = false;
            _lastOpen = false;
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
        ("id", Id),
        ("class", Classes),
        ("style", Styles));

    private string? InputClasses =>
        Cn.Join(
            "cn-input h-9 w-full min-w-0 rounded-md border border-input bg-transparent px-3 py-1 pr-20 " +
            "text-base tabular-nums shadow-xs outline-none transition-[color,box-shadow] " +
            "placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50 " +
            "read-only:cursor-default md:text-sm",
            IsInvalid ? "border-destructive ring-destructive/20" : null);

    /// <inheritdoc />
    public void Dispose()
    {
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
