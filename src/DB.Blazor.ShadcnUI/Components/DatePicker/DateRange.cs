namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A date range value: <see cref="Start"/> and <see cref="End"/> are independent, so an incomplete
/// range (only one end) can be represented. Both ends are <c>null</c> for an empty range.
/// </summary>
/// <remarks>
/// The port follows Radzen's <c>DateRange</c> contract. The bound <c>DateRange?</c> of a
/// <see cref="DateRangePicker"/> is <c>null</c> when the user clears the field; a non-null value
/// always has its ends in chronological order (the picker swaps a reversed pair before publishing).
/// </remarks>
public sealed record DateRange(DateTime? Start, DateTime? End)
{
    /// <summary>True when neither end is set.</summary>
    public bool IsEmpty => Start is null && End is null;

    /// <summary>The empty range (<c>Start</c> and <c>End</c> are <c>null</c>).</summary>
    public static DateRange Empty { get; } = new(null, null);
}
