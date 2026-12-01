using System.Globalization;
using DB.Blazor.ShadcnUI.Demo.Client.Typeset;

namespace DB.Blazor.ShadcnUI.Demo.Client.Create;

/// <summary>
/// Everything the preview document needs for one <see cref="CreateState"/>: the root class list,
/// the injected CSS and the Google Fonts link. The static preview page renders them from its URL;
/// the host re-sends the same payload over <c>postMessage</c> so a picker change updates the live
/// document without reloading it (and without a Blazor runtime inside the frame).
/// </summary>
public static class CreatePreviewDocument
{
    private static readonly IReadOnlyList<CreateFontOption> FontOptions = TypesetFontDefinitions.All
        .Select(font => new CreateFontOption(font.Name, font.Title, font.Type, font.Family)
        {
            GoogleFamily = font.GoogleFamily(),
            Weight = font.Weight,
        })
        .ToList();

    /// <summary>The classes of <c>[data-slot="create-preview-root"]</c>.</summary>
    public static string RootClasses(CreateState state) =>
        $"create-preview-root bg-background text-foreground {state.StyleClass} {state.BaseColorClass}{(state.Dark ? " dark" : string.Empty)}";

    /// <summary>The Google Fonts stylesheet for the picked families.</summary>
    public static string FontsLink(CreateState state) => CreateSnippets.GoogleFontsLink(state, FontOptions);

    /// <summary>The scoped token and typography CSS of the preview root.</summary>
    public static string Css(CreateState state)
    {
        var css = DesignSystemCss.BuildPreviewCss(state, ResolveTheme, FontOptions);
        // The `size` param zooms the preview document (upstream's iframe zoom): at 80% the frame
        // lays out 125% of its width and shows more of the composition.
        if (state.Size != 100)
        {
            css = "html {\n  zoom: "
                + state.Size.ToString(CultureInfo.InvariantCulture)
                + "%;\n}\n"
                + css;
        }

        if (state.Pointer)
        {
            css += "\n" + DesignSystemCss.PreviewRootSelector
                + " button:not(:disabled), "
                + DesignSystemCss.PreviewRootSelector
                + " [role=\"button\"]:not(:disabled) {\n  cursor: pointer;\n}\n";
        }

        return css;
    }

    /// <summary>The payload <c>dp-create.js</c> applies to the running preview document.</summary>
    public static object StatePayload(CreateState state) => new
    {
        className = RootClasses(state),
        css = Css(state),
        fontsHref = FontsLink(state),
        rtl = state.Rtl,
        menuColor = state.MenuColor,
    };

    private static CreateThemeVars? ResolveTheme(string name)
    {
        var theme = DesignSystemThemes.Find(name);
        return theme is null ? null : new CreateThemeVars(theme.Light, theme.Dark);
    }
}
