using System.Text;

namespace DB.Blazor.ShadcnUI.Demo.Client.Create;

/// <summary>
/// Builds the CSS of a design-system state: the base color + theme merge, the chart-color
/// override, the bold-menu accent and the radius choice, exactly like upstream's
/// <c>buildRegistryTheme</c>. It emits both a document-scoped form (<c>:root</c>/<c>.dark</c>, for
/// "Get Code") and a wrapper-scoped form (the preview iframe).
/// </summary>
/// <remarks>
/// The theme CSS data lives in the host application; pass a resolver such as
/// <c>name =&gt; DesignSystemThemes.Find(name)</c>. Without a resolver only the derived variables
/// (radius, accent, fonts) are emitted.
/// </remarks>
public static class DesignSystemCss
{
    /// <summary>The selector the preview iframe scopes its variables to.</summary>
    public const string PreviewRootSelector = "[data-slot=\"create-preview-root\"]";

    /// <summary>The radius values, keyed by <see cref="CreateState.Radius"/>.</summary>
    public static readonly IReadOnlyDictionary<string, string> Radii =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["none"] = "0",
            ["small"] = "0.45rem",
            ["medium"] = "0.625rem",
            ["large"] = "0.875rem",
        };

    /// <summary>The radius upstream uses when the theme does not define one.</summary>
    public const string DefaultRadius = "0.625rem";

    /// <summary>The merged light and dark variables of <paramref name="state"/>.</summary>
    public static CreateThemeVars Merge(CreateState state, Func<string, CreateThemeVars?>? resolve)
    {
        var light = new Dictionary<string, string>(StringComparer.Ordinal);
        var dark = new Dictionary<string, string>(StringComparer.Ordinal);

        Copy(resolve, state.BaseColor, light, dark);
        // The theme overrides the base color.
        Copy(resolve, state.Theme, light, dark);

        var chart = SafeResolve(resolve, state.ChartColor);
        if (chart is not null)
        {
            for (var index = 1; index <= 5; index++)
            {
                var key = $"chart-{index}";
                if (chart.Light.TryGetValue(key, out var lightValue))
                {
                    light[key] = lightValue;
                }

                if (chart.Dark.TryGetValue(key, out var darkValue))
                {
                    dark[key] = darkValue;
                }
            }
        }

        if (state.MenuAccent == "bold")
        {
            if (light.TryGetValue("primary", out var lightPrimary))
            {
                light["accent"] = lightPrimary;
            }

            if (light.TryGetValue("primary-foreground", out var lightPrimaryForeground))
            {
                light["accent-foreground"] = lightPrimaryForeground;
            }

            if (dark.TryGetValue("primary", out var darkPrimary))
            {
                dark["accent"] = darkPrimary;
            }

            if (dark.TryGetValue("primary-foreground", out var darkPrimaryForeground))
            {
                dark["accent-foreground"] = darkPrimaryForeground;
            }
        }

        var radius = CreateState.EffectiveRadius(state);
        if (!string.Equals(radius, "default", StringComparison.Ordinal) && Radii.TryGetValue(radius, out var radiusValue))
        {
            light["radius"] = radiusValue;
        }
        else if (!light.ContainsKey("radius"))
        {
            light["radius"] = DefaultRadius;
        }

        return new CreateThemeVars(light, dark);
    }

    /// <summary>The <c>--font-sans</c>, <c>--font-heading</c> and <c>--font-mono</c> variables of <paramref name="state"/>.</summary>
    public static IReadOnlyDictionary<string, string> FontVariables(
        CreateState state,
        IReadOnlyList<CreateFontOption>? fonts)
    {
        var catalog = fonts is { Count: > 0 } ? fonts : CreateOptions.Fonts;
        var body = CreateOptions.FindFont(catalog, state.Font) ?? catalog[0];
        var mono = CreateOptions.FindFont(catalog, "geist-mono") ?? body;

        var heading = string.Equals(state.FontHeading, "inherit", StringComparison.Ordinal)
            ? $"var(--font-{body.Value})"
            : CreateOptions.FindFont(catalog, state.FontHeading) is { } headingFont
                ? $"var(--font-{headingFont.Value}), {headingFont.Family}"
                : $"var(--font-{body.Value})";

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["font-sans"] = $"var(--font-{body.Value}), {body.Family}",
            ["font-heading"] = heading,
            ["font-mono"] = $"var(--font-{mono.Value}), {mono.Family}",
        };
    }

    /// <summary>The wrapper-scoped CSS the preview iframe injects.</summary>
    public static string BuildPreviewCss(
        CreateState state,
        Func<string, CreateThemeVars?>? resolve,
        IReadOnlyList<CreateFontOption>? fonts)
    {
        var merged = Merge(state, resolve);
        var root = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in merged.Light)
        {
            root[pair.Key] = pair.Value;
        }

        foreach (var pair in FontVariables(state, fonts))
        {
            root[pair.Key] = pair.Value;
        }

        return BuildRule(PreviewRootSelector, root)
            + "\n"
            + BuildRule(PreviewRootSelector + ".dark", merged.Dark);
    }

    /// <summary>The full preset CSS the "Get Code" dialog shows: tokens, fonts and style guidance.</summary>
    public static string BuildPresetCss(
        CreateState state,
        Func<string, CreateThemeVars?>? resolve,
        IReadOnlyList<CreateFontOption>? fonts)
    {
        var merged = Merge(state, resolve);
        var root = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in merged.Light)
        {
            root[pair.Key] = pair.Value;
        }

        foreach (var pair in FontVariables(state, fonts))
        {
            root[pair.Key] = pair.Value;
        }

        var builder = new StringBuilder();
        builder.AppendLine($"/* shadcn/ui preset {state.Preset} - style: {state.Style}, base color: {state.BaseColor} */");
        builder.AppendLine($"/* Add class=\"{state.StyleClass} {state.BaseColorClass}\" to <html> and ship the matching component layer. */");
        builder.AppendLine();
        builder.Append(BuildRule(":root", root));
        builder.AppendLine();
        builder.Append(BuildRule(".dark", merged.Dark));
        builder.AppendLine();
        builder.AppendLine("/* The style preset ships its component rules under the same root class: */");
        builder.AppendLine($"/*   <html class=\"{state.StyleClass}\"> */");
        builder.AppendLine($"/*   @import \"shadcn/styles/{state.Style}.css\"; */");
        return builder.ToString().TrimEnd() + "\n";
    }

    /// <summary>Renders one CSS rule; empty values are skipped like upstream does.</summary>
    public static string BuildRule(string selector, IReadOnlyDictionary<string, string> variables)
    {
        var builder = new StringBuilder();
        foreach (var pair in variables)
        {
            if (string.IsNullOrWhiteSpace(pair.Value))
            {
                continue;
            }

            var name = pair.Key.StartsWith("--", StringComparison.Ordinal) ? pair.Key : "--" + pair.Key;
            builder.Append("  ").Append(name).Append(": ").Append(pair.Value).Append(";\n");
        }

        if (builder.Length == 0)
        {
            return selector + " {}\n";
        }

        return selector + " {\n" + builder + "}\n";
    }

    private static void Copy(
        Func<string, CreateThemeVars?>? resolve,
        string name,
        Dictionary<string, string> light,
        Dictionary<string, string> dark)
    {
        var theme = SafeResolve(resolve, name);
        if (theme is null)
        {
            return;
        }

        foreach (var pair in theme.Light)
        {
            light[pair.Key] = pair.Value;
        }

        foreach (var pair in theme.Dark)
        {
            dark[pair.Key] = pair.Value;
        }
    }

    private static CreateThemeVars? SafeResolve(Func<string, CreateThemeVars?>? resolve, string name)
    {
        if (resolve is null || string.IsNullOrEmpty(name))
        {
            return null;
        }

        return resolve(name);
    }
}
