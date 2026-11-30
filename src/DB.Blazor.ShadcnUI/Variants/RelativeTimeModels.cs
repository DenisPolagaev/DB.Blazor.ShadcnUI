namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The length of a localized relative-time phrase, mirroring <c>Intl.RelativeTimeFormat</c>'s
/// <c>style</c> option.
/// </summary>
public enum RelativeTimeStyle
{
    /// <summary><c>long</c> — <c>2 minutes ago</c>.</summary>
    Long,

    /// <summary><c>short</c> — <c>2 min. ago</c>.</summary>
    Short,

    /// <summary><c>narrow</c> — <c>2m ago</c>.</summary>
    Narrow,
}
