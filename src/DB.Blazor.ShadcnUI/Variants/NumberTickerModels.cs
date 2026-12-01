namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Which way a <see cref="NumberTicker"/> counts.</summary>
public enum NumberTickerDirection
{
    /// <summary>Counts from <see cref="NumberTicker.StartValue"/> up to <see cref="NumberTicker.Value"/>.</summary>
    Up,

    /// <summary>Counts from <see cref="NumberTicker.Value"/> down to <see cref="NumberTicker.StartValue"/>.</summary>
    Down,
}

/// <summary>The interpolation curve of a <see cref="NumberTicker"/> animation.</summary>
public enum NumberTickerEasing
{
    /// <summary>Constant speed (the CSS <c>linear</c> curve).</summary>
    Linear,

    /// <summary>Starts slowly (the CSS <c>ease-in</c> curve).</summary>
    EaseIn,

    /// <summary>Ends slowly (the CSS <c>ease-out</c> curve).</summary>
    EaseOut,

    /// <summary>Slow at both ends (the CSS <c>ease-in-out</c> curve).</summary>
    EaseInOut,
}

/// <summary>Maps the number-ticker enums onto the strings the browser module and the markup use.</summary>
public static class NumberTickerNames
{
    /// <summary><see cref="NumberTickerDirection"/> to <c>up</c>/<c>down</c>.</summary>
    public static string ToDataValue(this NumberTickerDirection direction) =>
        direction == NumberTickerDirection.Down ? "down" : "up";

    /// <summary><see cref="NumberTickerEasing"/> to <c>linear</c>, <c>ease-in</c>, <c>ease-out</c> or <c>ease-in-out</c>.</summary>
    public static string ToDataValue(this NumberTickerEasing easing) => easing switch
    {
        NumberTickerEasing.EaseIn => "ease-in",
        NumberTickerEasing.EaseOut => "ease-out",
        NumberTickerEasing.EaseInOut => "ease-in-out",
        _ => "linear",
    };
}
