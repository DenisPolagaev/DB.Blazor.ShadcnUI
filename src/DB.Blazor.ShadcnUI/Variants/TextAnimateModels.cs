namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// How <see cref="TextAnimate"/> splits and reveals its content. The reveal modes mirror the
/// Magic UI <c>by</c> prop; typing, rotate and morph are the three animation modes of the family.
/// </summary>
public enum TextAnimateMode
{
    /// <summary>Split on whitespace and reveal the words in order (the Magic UI default).</summary>
    ByWord,

    /// <summary>Reveal one grapheme at a time.</summary>
    PerCharacter,

    /// <summary>A typewriter that adds one grapheme per tick, with an optional loop.</summary>
    Typing,

    /// <summary>Cycle through <see cref="TextAnimate.Items"/> on an interval.</summary>
    Rotate,

    /// <summary>Cycle through <see cref="TextAnimate.Items"/> with a blur-and-scale transition.</summary>
    Morph,
}

/// <summary>The ten enter animations of the Magic UI <c>text-animate</c> registry item.</summary>
public enum TextAnimateVariant
{
    /// <summary>Fade in while rising 20 px.</summary>
    FadeIn,

    /// <summary>Fade in from a 10 px blur.</summary>
    BlurIn,

    /// <summary>Fade in from a 10 px blur while rising 20 px (the demo preset).</summary>
    BlurInUp,

    /// <summary>Fade in from a 10 px blur while dropping 20 px.</summary>
    BlurInDown,

    /// <summary>Slide up 20 px.</summary>
    SlideUp,

    /// <summary>Slide down 20 px.</summary>
    SlideDown,

    /// <summary>Slide left 20 px.</summary>
    SlideLeft,

    /// <summary>Slide right 20 px.</summary>
    SlideRight,

    /// <summary>Scale up from 0.5 with an overshoot.</summary>
    ScaleUp,

    /// <summary>Scale down from 1.5 with an overshoot.</summary>
    ScaleDown,
}

/// <summary>Maps the text-animation enums onto the names used by the markup and the stylesheet.</summary>
public static class TextAnimateNames
{
    /// <summary><c>by-word</c>, <c>per-character</c>, <c>typing</c>, <c>rotate</c> or <c>morph</c>.</summary>
    public static string ToDataValue(this TextAnimateMode mode) => mode switch
    {
        TextAnimateMode.PerCharacter => "per-character",
        TextAnimateMode.Typing => "typing",
        TextAnimateMode.Rotate => "rotate",
        TextAnimateMode.Morph => "morph",
        _ => "by-word",
    };

    /// <summary><c>fade-in</c>, <c>blur-in-up</c>, <c>slide-left</c>, <c>scale-down</c>, …</summary>
    public static string ToDataValue(this TextAnimateVariant variant) => variant switch
    {
        TextAnimateVariant.BlurIn => "blur-in",
        TextAnimateVariant.BlurInUp => "blur-in-up",
        TextAnimateVariant.BlurInDown => "blur-in-down",
        TextAnimateVariant.SlideUp => "slide-up",
        TextAnimateVariant.SlideDown => "slide-down",
        TextAnimateVariant.SlideLeft => "slide-left",
        TextAnimateVariant.SlideRight => "slide-right",
        TextAnimateVariant.ScaleUp => "scale-up",
        TextAnimateVariant.ScaleDown => "scale-down",
        _ => "fade-in",
    };
}
