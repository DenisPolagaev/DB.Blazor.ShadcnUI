namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Presence of a person or a service, rendered by <see cref="Badge"/> as a coloured dot.</summary>
/// <remarks>
/// The DiceUI <c>Status</c> primitive models the same idea with its own variants; this enum is the
/// four-state subset a shadcn/ui badge needs, and it maps onto <c>data-status</c> plus a Tailwind
/// dot colour instead of a component stylesheet.
/// </remarks>
public enum BadgeStatus
{
    /// <summary>Reachable right now; an emerald dot.</summary>
    Online,

    /// <summary>Not reachable; a muted dot.</summary>
    Offline,

    /// <summary>Reachable but occupied; a destructive-coloured dot.</summary>
    Busy,

    /// <summary>Temporarily away; an amber dot.</summary>
    Away,
}

/// <summary>Maps <see cref="BadgeStatus"/> onto the exact strings and classes the badge renders.</summary>
public static class BadgeStatusNames
{
    /// <summary>The status as the <c>data-status</c> value.</summary>
    public static string ToDataValue(this BadgeStatus status) => status switch
    {
        BadgeStatus.Offline => "offline",
        BadgeStatus.Busy => "busy",
        BadgeStatus.Away => "away",
        _ => "online",
    };

    /// <summary>The human-readable status name, used for <c>aria-label</c> and as the default text.</summary>
    public static string ToLabel(this BadgeStatus status) => status switch
    {
        BadgeStatus.Offline => ShadcnLocalizer.Get("Offline"),
        BadgeStatus.Busy => ShadcnLocalizer.Get("Busy"),
        BadgeStatus.Away => ShadcnLocalizer.Get("Away"),
        _ => ShadcnLocalizer.Get("Online"),
    };

    /// <summary>The background utility of the status dot.</summary>
    /// <remarks>
    /// The status palette is expressed with Tailwind utilities (no component CSS): the library's
    /// stylesheet is regenerated from the Razor sources, so a utility used here is picked up by the
    /// next <c>npm run build</c> exactly like any other class in a component.
    /// </remarks>
    public static string Dot(BadgeStatus status) => status switch
    {
        BadgeStatus.Offline => "bg-muted-foreground",
        BadgeStatus.Busy => "bg-destructive",
        BadgeStatus.Away => "bg-amber-500",
        _ => "bg-emerald-500",
    };
}
