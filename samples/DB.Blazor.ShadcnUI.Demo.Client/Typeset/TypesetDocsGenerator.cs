namespace DB.Blazor.ShadcnUI.Demo.Client.Typeset;

/// <summary>The Blazor flavour the docs panel generates code for.</summary>
public enum TypesetFramework
{
    /// <summary>Blazor Web App on the server.</summary>
    Server,

    /// <summary>Blazor WebAssembly standalone.</summary>
    WebAssembly,

    /// <summary>.NET MAUI Blazor Hybrid.</summary>
    Maui,
}

/// <summary>A framework picker entry.</summary>
/// <param name="Value">The framework.</param>
/// <param name="Label">The display name.</param>
public sealed record TypesetFrameworkOption(TypesetFramework Value, string Label);

/// <summary>
/// The code the docs panel shows for the current picks: the <c>typeset.css</c> import, the Google
/// Fonts link, the preset class, the Razor usage and the agent prompt. Everything is plain text so
/// it can be copied verbatim.
/// </summary>
public static class TypesetDocsGenerator
{
    /// <summary>The frameworks the picker offers.</summary>
    public static readonly IReadOnlyList<TypesetFrameworkOption> Frameworks =
    [
        new(TypesetFramework.Server, "Blazor Server"),
        new(TypesetFramework.WebAssembly, "Blazor WebAssembly"),
        new(TypesetFramework.Maui, "MAUI Blazor"),
    ];

    /// <summary>The label of a framework.</summary>
    /// <param name="framework">The framework.</param>
    public static string Label(TypesetFramework framework) =>
        Frameworks.First(option => option.Value == framework).Label;

    /// <summary>
    /// The Google Fonts stylesheet URL for the picks: weights 400/600/700, <c>display=swap</c>,
    /// one <c>family</c> per distinct face.
    /// </summary>
    /// <param name="fonts">The state whose body/heading/mono fonts are requested.</param>
    public static string GoogleFontsLink(TypesetSearchParams fonts)
    {
        var ids = DistinctFontIds(fonts);
        var families = ids.Select(id =>
        {
            var family = TypesetSearchParams.FindFont(id)?.GoogleFamily() ?? id;
            // Google Fonts expects spaces as '+' in the family list.
            var encoded = Uri.EscapeDataString(family).Replace("%20", "+", StringComparison.Ordinal);
            return $"family={encoded}:wght@400;600;700";
        });

        return $"https://fonts.googleapis.com/css2?{string.Join("&", families)}&display=swap";
    }

    /// <summary>The distinct body/heading/mono font ids of a state, in that order.</summary>
    /// <param name="fonts">The state.</param>
    public static IReadOnlyList<string> DistinctFontIds(TypesetSearchParams fonts) =>
        new[] { fonts.Body, fonts.HeadingFontId, fonts.Mono }
            .Where(TypesetSearchParams.IsFont)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    /// <summary>The <c>--font-*</c> variables for the picked faces.</summary>
    /// <param name="fonts">The state.</param>
    public static string FontVariables(TypesetSearchParams fonts)
    {
        var lines = new List<string> { ":root {" };
        lines.AddRange(DistinctFontIds(fonts).Select(id =>
            $"  --font-{id}: {TypesetSearchParams.FontStack(id)};"));
        lines.Add("}");
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>The Google Fonts snippet for the picked faces, for the framework's head file.</summary>
    /// <param name="fonts">The state.</param>
    /// <param name="framework">The framework.</param>
    public static string GoogleFontsSnippet(TypesetSearchParams fonts, TypesetFramework framework)
    {
        var head = framework == TypesetFramework.Maui
            ? "<!-- wwwroot/index.html, inside <head> -->"
            : "<!-- Components/App.razor, inside <head> -->";

        return $"""
            {head}
            <link rel="preconnect" href="https://fonts.googleapis.com" />
            <link rel="preconnect" href="https://fonts.gstatic.com" crossorigin />
            <link href="{GoogleFontsLink(fonts)}" rel="stylesheet" />
            """;
    }

    /// <summary>
    /// Step 2: how to load the fonts for the framework. Blazor has no <c>next/font</c>, so the
    /// snippet is the Google Fonts link plus the CSS variables it feeds.
    /// </summary>
    /// <param name="fonts">The state.</param>
    /// <param name="framework">The framework.</param>
    public static string FontsStep(TypesetSearchParams fonts, TypesetFramework framework)
    {
        var css = framework == TypesetFramework.Maui
            ? "wwwroot/css/app.css"
            : "wwwroot/app.css";

        return $"""
            Add the fonts to the head:

            {GoogleFontsSnippet(fonts, framework)}

            Then map them to the CSS variables in {css}:

            {FontVariables(fonts)}
            """;
    }

    /// <summary>The preset class, in the upstream format.</summary>
    /// <param name="fonts">The state.</param>
    public static string PresetCss(TypesetSearchParams fonts) => $$"""
        .{{fonts.PresetName}} {
          --typeset-font-body: var(--font-{{fonts.Body}});
          --typeset-font-heading: var(--font-{{fonts.HeadingFontId}});
          --typeset-font-mono: var(--font-{{fonts.Mono}});
          --typeset-size: {{fonts.Scale}}px;
          --typeset-leading: {{fonts.Leading}};
          --typeset-flow: {{fonts.Flow}};
        }
        """;

    /// <summary>The main CSS file with the typeset import and the preset.</summary>
    /// <param name="fonts">The state.</param>
    public static string MainCss(TypesetSearchParams fonts) => $"""
        /* app.css */
        @import "tailwindcss";
        @import "./typeset.css";

        {PresetCss(fonts)}
        """;

    /// <summary>Step 4: the Razor usage.</summary>
    /// <param name="fonts">The state.</param>
    public static string Usage(TypesetSearchParams fonts) => $"""
        <div class="typeset {fonts.PresetName} max-w-[{fonts.MeasureWidth}]">
            @((MarkupString)html)
        </div>
        """;

    /// <summary>One agent prompt with the picks baked in, adapted from the upstream React prompt.</summary>
    /// <param name="fonts">The state.</param>
    /// <param name="framework">The framework the project uses.</param>
    /// <param name="cssUrl">Absolute URL of the served <c>typeset.css</c>.</param>
    /// <param name="docsUrl">Absolute URL of the typeset docs.</param>
    public static string Prompt(
        TypesetSearchParams fonts,
        TypesetFramework framework,
        string cssUrl,
        string docsUrl) => $"""
        Install shadcn/typeset in this Blazor project ({Label(framework)}).

        Typeset is a single stylesheet that styles rendered markdown: wrap the output in a `typeset` container and everything inside (headings, lists, tables, code, blockquotes, math) is styled. Everything outside is untouched.

        1. Download {cssUrl} and save it as typeset.css next to the project's main CSS file. If the file already exists, replace it with the downloaded copy.

        2. Import it in the main CSS file, after the Tailwind import:

        @import "./typeset.css";

        3. {FontsStep(fonts, framework)}

        4. Add this preset to the main CSS file, after the typeset import. If a class named .{fonts.PresetName} already exists, update its values in place. Leave any other typeset-* presets untouched: they are separate surfaces:

        {PresetCss(fonts)}

        5. Do not apply the class anywhere yet. Search the project for Razor surfaces that render markdown or rich content: MarkupString output, Markdig or MarkdownSharp pipelines, custom markdown components, CMS renderers, prose classes. Present the candidates you find as a short list and ask the user which surface should use typeset. Then wrap only the surface they pick:

        {Usage(fonts)}

        If the picked surface already has its own typography (a prose class, styled markdown components), list those styles and let the user decide what to remove before wrapping.

        Notes:

        - To exclude an embedded component from typeset styles, add the not-typeset class or the data-not-typeset attribute to it.
        - Verify on the surface the user picked: headings, lists, tables, and code inside the container should be styled with no classes on the content itself.
        - Docs: {docsUrl}
        """;
}
