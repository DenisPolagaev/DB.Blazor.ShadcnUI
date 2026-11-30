namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The announcement queue of a <see cref="LiveRegion"/> (<c>aria-live</c>).</summary>
public enum LiveRegionPoliteness
{
    /// <summary><c>off</c>: the region stays registered but its changes are not announced.</summary>
    Off,

    /// <summary><c>polite</c>: the announcement waits for a pause in the user's activity.</summary>
    Polite,

    /// <summary><c>assertive</c>: the announcement interrupts the user immediately.</summary>
    Assertive,
}

/// <summary>
/// The DOM changes that make a <see cref="LiveRegion"/> announce (<c>aria-relevant</c>).
/// </summary>
public enum LiveRegionRelevant
{
    /// <summary><c>additions text</c>: added nodes and changed text (the ARIA default).</summary>
    AdditionsText,

    /// <summary><c>additions</c>: only inserted nodes.</summary>
    Additions,

    /// <summary><c>text</c>: only changed text nodes.</summary>
    Text,

    /// <summary><c>all</c>: additions, removals and text changes.</summary>
    All,
}

/// <summary>Maps the live-region enums onto the ARIA attribute strings.</summary>
public static class LiveRegionNames
{
    /// <summary><c>LiveRegionPoliteness</c> → <c>aria-live</c>.</summary>
    public static string ToAriaValue(this LiveRegionPoliteness value) => value switch
    {
        LiveRegionPoliteness.Off => "off",
        LiveRegionPoliteness.Assertive => "assertive",
        _ => "polite",
    };

    /// <summary><c>LiveRegionRelevant</c> → <c>aria-relevant</c>.</summary>
    public static string ToAriaValue(this LiveRegionRelevant value) => value switch
    {
        LiveRegionRelevant.Additions => "additions",
        LiveRegionRelevant.Text => "text",
        LiveRegionRelevant.All => "all",
        _ => "additions text",
    };
}
