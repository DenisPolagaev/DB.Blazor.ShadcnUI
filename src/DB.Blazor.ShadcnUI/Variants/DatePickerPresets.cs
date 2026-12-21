namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A quick-action button rendered above the <see cref="DatePicker"/> calendar. The resolved date is
/// clamped to the picker's <c>Min</c>/<c>Max</c> bounds like any other selection; returning
/// <see langword="null"/> clears the value.
/// </summary>
/// <param name="Label">Visible text of the preset button (unless a custom preset template is supplied).</param>
public sealed record DatePickerPreset(string Label)
{
    /// <summary>Static date the preset selects, or <see langword="null"/> when <see cref="Resolve"/> supplies it.</summary>
    public DateTime? Date { get; init; }

    /// <summary>Resolves the date from today's date (for example <c>_ =&gt; DateTime.Today.AddDays(7)</c>).</summary>
    public Func<DateTime, DateTime?>? Resolve { get; init; }

    /// <summary>When <see langword="true"/> pressing the preset clears the picker instead of selecting a date.</summary>
    public bool Clear { get; init; }

    /// <summary>Optional key used for <c>@key</c>; defaults to <see cref="Label"/>.</summary>
    public string? Key { get; init; }

    /// <summary>Resolves the date the preset selects for <paramref name="today"/>.</summary>
    /// <param name="today">Reference date passed to <see cref="Resolve"/>.</param>
    /// <returns>The selected date, or <see langword="null"/> when the preset clears the value.</returns>
    public DateTime? Evaluate(DateTime today) =>
        Clear ? null : Resolve is not null ? Resolve(today.Date) : Date;

    /// <summary>Creates a preset that selects today's date (at midnight).</summary>
    /// <param name="label">Visible label; "Today" by default.</param>
    public static DatePickerPreset Today(string label = "Today") =>
        new(label) { Resolve = _ => DateTime.Today };

    /// <summary>Creates a preset that selects tomorrow's date (at midnight).</summary>
    /// <param name="label">Visible label; "Tomorrow" by default.</param>
    public static DatePickerPreset Tomorrow(string label = "Tomorrow") =>
        new(label) { Resolve = _ => DateTime.Today.AddDays(1) };

    /// <summary>Creates a preset that selects yesterday's date (at midnight).</summary>
    /// <param name="label">Visible label; "Yesterday" by default.</param>
    public static DatePickerPreset Yesterday(string label = "Yesterday") =>
        new(label) { Resolve = _ => DateTime.Today.AddDays(-1) };

    /// <summary>Creates a preset that selects today plus <paramref name="days"/> days.</summary>
    /// <param name="days">Offset in days.</param>
    /// <param name="label">Visible label; the offset is rendered as text when omitted.</param>
    public static DatePickerPreset InDays(int days, string? label = null) =>
        new(label ?? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"In {days} days"))
        {
            Resolve = _ => DateTime.Today.AddDays(days),
        };

    /// <summary>Creates a preset that clears the picker.</summary>
    /// <param name="label">Visible label; "Clear" by default.</param>
    public static DatePickerPreset ClearValue(string label = "Clear") =>
        new(label) { Clear = true };
}
