namespace DB.Blazor.ShadcnUI.Demo.Client.Typeset;

/// <summary>One font shadcn/ui offers in the typeset/create pages.</summary>
/// <param name="Name">The id used in URLs and CSS variables.</param>
/// <param name="Title">The display name.</param>
/// <param name="Type">The family class.</param>
/// <param name="Family">The CSS font-family stack.</param>
/// <param name="PreviewVariable">The CSS variable the preview loads the family into.</param>
/// <param name="Import">The next/font/google export name (kept for parity).</param>
/// <param name="Dependency">The fontsource package name.</param>
/// <param name="Weight">The weights, when the family is not variable.</param>
public sealed record TypesetFontDefinition(
    string Name, string Title, string Type, string Family, string PreviewVariable,
    string Import, string Dependency, IReadOnlyList<string>? Weight);

/// <summary>The upstream <c>lib/font-definitions.ts</c> data.</summary>
public static class TypesetFontDefinitions
{
    /// <summary>The Google Fonts family name (the CDN exposes the static name, not the variable alias).</summary>
    public static string GoogleFamily(this TypesetFontDefinition font) =>
        font.Family.Split(',')[0].Trim().Trim('\'').Replace(" Variable", string.Empty);

    /// <summary>Every font definition, in the upstream order.</summary>
    public static readonly IReadOnlyList<TypesetFontDefinition> All =
    [
        new("geist", "Geist", "sans", "'Geist Variable', sans-serif", "--font-geist-sans", "Geist", "@fontsource-variable/geist", null),
        new("inter", "Inter", "sans", "'Inter Variable', sans-serif", "--font-inter", "Inter", "@fontsource-variable/inter", null),
        new("noto-sans", "Noto Sans", "sans", "'Noto Sans Variable', sans-serif", "--font-noto-sans", "Noto_Sans", "@fontsource-variable/noto-sans", null),
        new("nunito-sans", "Nunito Sans", "sans", "'Nunito Sans Variable', sans-serif", "--font-nunito-sans", "Nunito_Sans", "@fontsource-variable/nunito-sans", null),
        new("figtree", "Figtree", "sans", "'Figtree Variable', sans-serif", "--font-figtree", "Figtree", "@fontsource-variable/figtree", null),
        new("roboto", "Roboto", "sans", "'Roboto Variable', sans-serif", "--font-roboto", "Roboto", "@fontsource-variable/roboto", null),
        new("raleway", "Raleway", "sans", "'Raleway Variable', sans-serif", "--font-raleway", "Raleway", "@fontsource-variable/raleway", null),
        new("dm-sans", "DM Sans", "sans", "'DM Sans Variable', sans-serif", "--font-dm-sans", "DM_Sans", "@fontsource-variable/dm-sans", null),
        new("public-sans", "Public Sans", "sans", "'Public Sans Variable', sans-serif", "--font-public-sans", "Public_Sans", "@fontsource-variable/public-sans", null),
        new("outfit", "Outfit", "sans", "'Outfit Variable', sans-serif", "--font-outfit", "Outfit", "@fontsource-variable/outfit", null),
        new("oxanium", "Oxanium", "sans", "'Oxanium Variable', sans-serif", "--font-oxanium", "Oxanium", "@fontsource-variable/oxanium", null),
        new("manrope", "Manrope", "sans", "'Manrope Variable', sans-serif", "--font-manrope", "Manrope", "@fontsource-variable/manrope", null),
        new("space-grotesk", "Space Grotesk", "sans", "'Space Grotesk Variable', sans-serif", "--font-space-grotesk", "Space_Grotesk", "@fontsource-variable/space-grotesk", null),
        new("montserrat", "Montserrat", "sans", "'Montserrat Variable', sans-serif", "--font-montserrat", "Montserrat", "@fontsource-variable/montserrat", null),
        new("ibm-plex-sans", "IBM Plex Sans", "sans", "'IBM Plex Sans Variable', sans-serif", "--font-ibm-plex-sans", "IBM_Plex_Sans", "@fontsource-variable/ibm-plex-sans", null),
        new("source-sans-3", "Source Sans 3", "sans", "'Source Sans 3 Variable', sans-serif", "--font-source-sans-3", "Source_Sans_3", "@fontsource-variable/source-sans-3", null),
        new("instrument-sans", "Instrument Sans", "sans", "'Instrument Sans Variable', sans-serif", "--font-instrument-sans", "Instrument_Sans", "@fontsource-variable/instrument-sans", null),
        new("jetbrains-mono", "JetBrains Mono", "mono", "'JetBrains Mono Variable', monospace", "--font-jetbrains-mono", "JetBrains_Mono", "@fontsource-variable/jetbrains-mono", null),
        new("geist-mono", "Geist Mono", "mono", "'Geist Mono Variable', monospace", "--font-geist-mono", "Geist_Mono", "@fontsource-variable/geist-mono", null),
        new("noto-serif", "Noto Serif", "serif", "'Noto Serif Variable', serif", "--font-noto-serif", "Noto_Serif", "@fontsource-variable/noto-serif", null),
        new("roboto-slab", "Roboto Slab", "serif", "'Roboto Slab Variable', serif", "--font-roboto-slab", "Roboto_Slab", "@fontsource-variable/roboto-slab", null),
        new("merriweather", "Merriweather", "serif", "'Merriweather Variable', serif", "--font-merriweather", "Merriweather", "@fontsource-variable/merriweather", null),
        new("lora", "Lora", "serif", "'Lora Variable', serif", "--font-lora", "Lora", "@fontsource-variable/lora", null),
        new("playfair-display", "Playfair Display", "serif", "'Playfair Display Variable', serif", "--font-playfair-display", "Playfair_Display", "@fontsource-variable/playfair-display", null),
        new("eb-garamond", "EB Garamond", "serif", "'EB Garamond Variable', serif", "--font-eb-garamond", "EB_Garamond", "@fontsource-variable/eb-garamond", null),
        new("instrument-serif", "Instrument Serif", "serif", "'Instrument Serif', serif", "--font-instrument-serif", "Instrument_Serif", "@fontsource/instrument-serif", ["400"]),
    ];

    /// <summary>The font with <paramref name="name"/>, or <c>null</c>.</summary>
    public static TypesetFontDefinition? Find(string? name) =>
        All.FirstOrDefault(font => string.Equals(font.Name, name, StringComparison.Ordinal));
}
