using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The six skin-tone choices of an <see cref="EmojiPicker"/>: the default yellow (<see cref="None"/>)
/// and the five Fitzpatrick modifiers.
/// </summary>
public enum EmojiSkinTone
{
    /// <summary>The emoji's own default tone (no modifier).</summary>
    None = 0,

    /// <summary>Light skin tone (<c>U+1F3FB</c>).</summary>
    Light = 1,

    /// <summary>Medium-light skin tone (<c>U+1F3FC</c>).</summary>
    MediumLight = 2,

    /// <summary>Medium skin tone (<c>U+1F3FD</c>).</summary>
    Medium = 3,

    /// <summary>Medium-dark skin tone (<c>U+1F3FE</c>).</summary>
    MediumDark = 4,

    /// <summary>Dark skin tone (<c>U+1F3FF</c>).</summary>
    Dark = 5,
}

/// <summary>
/// One emoji in the picker data: the glyph, its English searchable fields and, when the emoji
/// accepts a Fitzpatrick modifier, the five toned forms.
/// </summary>
public sealed class Emoji
{
    /// <summary>The native glyph at the default tone.</summary>
    public required string Char { get; init; }

    /// <summary>The lowercase English name, for example <c>thumbs up</c>.</summary>
    public required string Name { get; init; }

    /// <summary>The id of the <see cref="EmojiCategory"/> this emoji belongs to.</summary>
    public required string Category { get; init; }

    /// <summary>The primary shortcode without colons, for example <c>thumbsup</c>.</summary>
    public string? Shortcode { get; init; }

    /// <summary>Additional English search words (synonyms, aliases and shortcode aliases).</summary>
    public IReadOnlyList<string> Keywords { get; init; } = [];

    /// <summary>
    /// The five toned glyphs (light to dark) for an emoji that accepts a skin tone; <c>null</c> for
    /// the emoji that do not (symbols, flags, animals and most objects).
    /// </summary>
    public IReadOnlyList<string>? SkinToneVariants { get; init; }

    /// <summary>The glyph for <paramref name="tone"/>, falling back to <see cref="Char"/>.</summary>
    /// <param name="tone">The requested tone.</param>
    public string ValueFor(EmojiSkinTone tone)
    {
        var index = (int)tone;
        if (index > 0 && SkinToneVariants is { Count: >= 5 } variants)
        {
            return variants[index - 1];
        }

        return Char;
    }
}

/// <summary>One category of an <see cref="EmojiPicker"/>: the tab label and the emoji it groups.</summary>
/// <param name="Id">Stable category id, matched against <see cref="Emoji.Category"/>.</param>
/// <param name="Label">The visible tab label.</param>
/// <param name="Emojis">The emoji in display order; the picker virtualizes this list.</param>
/// <param name="Icon">An optional tab icon; the label is rendered when omitted.</param>
public sealed record EmojiCategory(
    string Id,
    string Label,
    IReadOnlyList<Emoji> Emojis,
    RenderFragment? Icon = null);
