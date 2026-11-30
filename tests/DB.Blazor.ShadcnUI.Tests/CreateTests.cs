using Bunit;
using DB.Blazor.ShadcnUI.Demo.Client.Create;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Create page contract: the preset round-trip, the upstream normalization rules, the
/// CSS builder and the customizer markup (every picker plus the live preset code).
/// </summary>
public class CreateTests : BunitContext
{
    private static readonly Dictionary<string, string> BaseLight = new(StringComparer.Ordinal)
    {
        ["background"] = "oklch(1 0 0)",
        ["foreground"] = "oklch(0.145 0 0)",
        ["primary"] = "oklch(0.205 0 0)",
        ["primary-foreground"] = "oklch(0.985 0 0)",
        ["muted"] = "oklch(0.97 0 0)",
        ["muted-foreground"] = "oklch(0.556 0 0)",
        ["radius"] = "0.625rem",
    };

    private static readonly Dictionary<string, string> BaseDark = new(StringComparer.Ordinal)
    {
        ["background"] = "oklch(0.145 0 0)",
        ["foreground"] = "oklch(0.985 0 0)",
        ["primary"] = "oklch(0.922 0 0)",
        ["primary-foreground"] = "oklch(0.205 0 0)",
        ["muted"] = "oklch(0.269 0 0)",
        ["muted-foreground"] = "oklch(0.708 0 0)",
    };

    private static readonly Dictionary<string, string> ThemeLight = new(StringComparer.Ordinal)
    {
        ["primary"] = "oklch(0.546 0.245 262.881)",
        ["primary-foreground"] = "oklch(0.97 0.014 254.604)",
        ["chart-1"] = "oklch(0.809 0.105 251.813)",
        ["chart-2"] = "oklch(0.623 0.214 259.815)",
    };

    private static readonly Dictionary<string, string> ThemeDark = new(StringComparer.Ordinal)
    {
        ["primary"] = "oklch(0.623 0.214 259.815)",
        ["primary-foreground"] = "oklch(0.97 0.014 254.604)",
        ["chart-1"] = "oklch(0.809 0.105 251.813)",
        ["chart-2"] = "oklch(0.623 0.214 259.815)",
    };

    public CreateTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void DefaultPreset_IsB0()
    {
        Assert.Equal("b0", PresetCodec.Encode(PresetCodec.Default));
        Assert.Equal("b0", CreateState.Default.Preset);
    }

    [Fact]
    public void PresetCode_DecodesOverTheVisualParams()
    {
        // b1Ymqvgiu is the upstream code for the blue theme/chart color.
        var state = CreateState.Parse("?preset=b1Ymqvgiu&item=preview-03&template=blazor-wasm");

        Assert.Equal("blue", state.Theme);
        Assert.Equal("blue", state.ChartColor);
        Assert.Equal("preview-03", state.Item);
        Assert.Equal("blazor-wasm", state.Template);
        Assert.Equal("b1Ymqvgiu", state.Preset);
    }

    [Fact]
    public void PresetCode_RoundTripsANonDefaultConfiguration()
    {
        var config = new PresetConfig(
            "sera", "taupe", "emerald", "violet", "phosphor", "playfair-display",
            "instrument-serif", "none", "subtle", "inverted-translucent");

        var code = PresetCodec.Encode(config);
        var decoded = PresetCodec.Decode(code);

        Assert.NotNull(decoded);
        Assert.Equal(config, decoded);

        var state = CreateState.Parse("?preset=" + Uri.EscapeDataString(code));
        Assert.Equal(code, state.Preset);
        Assert.Equal("sera", state.Style);
        Assert.Equal("instrument-serif", state.FontHeading);
    }

    [Fact]
    public void VersionOnePreset_UsesTheInheritHeadingSentinel()
    {
        var decoded = PresetCodec.Decode("a0");

        Assert.NotNull(decoded);
        Assert.Equal("inherit", decoded!.FontHeading);

        var state = CreateState.Parse("?preset=a0");
        Assert.Equal("inherit", state.FontHeading);
        Assert.Equal("neutral", state.ChartColor);
    }

    [Fact]
    public void Normalization_ConvertsTheBodyFontHeadingToInherit()
    {
        var state = (CreateState.Default with { Font = "lora", FontHeading = "lora" }).Normalized();

        Assert.Equal("inherit", state.FontHeading);
    }

    [Fact]
    public void Normalization_RejectsThemesThatDoNotBelongToTheBaseColor()
    {
        // `neutral` is a base color and cannot be a theme for another base color.
        var state = (CreateState.Default with
        {
            BaseColor = "stone",
            Theme = "neutral",
            ChartColor = "neutral",
        }).Normalized();

        Assert.Equal("stone", state.Theme);
        Assert.Equal("stone", state.ChartColor);
        Assert.True(CreateState.IsValidThemeFor(state.BaseColor, state.Theme));

        // Colored themes are valid for every base color.
        var colored = (CreateState.Default with { BaseColor = "stone", Theme = "blue", ChartColor = "violet" }).Normalized();
        Assert.Equal("blue", colored.Theme);
        Assert.Equal("violet", colored.ChartColor);
    }

    [Fact]
    public void Normalization_KeepsTheBaseColorThemeForItself()
    {
        var state = (CreateState.Default with { BaseColor = "taupe", Theme = "taupe", ChartColor = "taupe" }).Normalized();

        Assert.Equal("taupe", state.Theme);
        Assert.Equal("taupe", state.ChartColor);
    }

    [Fact]
    public void Normalization_DowngradesABoldAccentOnATranslucentMenu()
    {
        var state = (CreateState.Default with { MenuAccent = "bold", MenuColor = "inverted-translucent" }).Normalized();

        Assert.Equal("subtle", state.MenuAccent);
        Assert.Equal("inverted-translucent", state.MenuColor);

        var solid = (CreateState.Default with { MenuAccent = "bold", MenuColor = "inverted" }).Normalized();
        Assert.Equal("bold", solid.MenuAccent);
    }

    [Theory]
    [InlineData("lyra", "large", "none")]
    [InlineData("sera", "medium", "none")]
    [InlineData("sera", "none", "none")]
    [InlineData("rhea", "large", "default")]
    [InlineData("rhea", "small", "small")]
    [InlineData("nova", "large", "large")]
    public void Normalization_AppliesTheStyleRadiusRules(string style, string radius, string expected)
    {
        var state = (CreateState.Default with { Style = style, Radius = radius }).Normalized();

        Assert.Equal(expected, state.Radius);
    }

    [Fact]
    public void QueryString_SerializesThePresetAndTheNonVisualParams()
    {
        var state = CreateState.Default with
        {
            Item = "preview-03",
            Rtl = true,
            Pointer = true,
            Dark = true,
            Size = 80,
            Template = "maui-blazor",
        };

        var query = state.ToQueryString();

        Assert.Contains("preset=b0", query, StringComparison.Ordinal);
        Assert.Contains("item=preview-03", query, StringComparison.Ordinal);
        Assert.Contains("template=maui-blazor", query, StringComparison.Ordinal);
        Assert.Contains("rtl=true", query, StringComparison.Ordinal);
        Assert.Contains("pointer=true", query, StringComparison.Ordinal);
        Assert.Contains("dark=true", query, StringComparison.Ordinal);
        Assert.Contains("size=80", query, StringComparison.Ordinal);
        Assert.DoesNotContain("base=", query, StringComparison.Ordinal);

        var parsed = CreateState.Parse(query);
        Assert.Equal(state, parsed);
        Assert.True(parsed.Dark);
        Assert.Equal(80, parsed.Size);
    }

    [Fact]
    public void PresetCode_DoesNotCarryTheNonVisualParams()
    {
        // The dark mode, the zoom and the template are URL state; they must not change the preset.
        var light = CreateState.Default;
        var dark = light with { Dark = true, Size = 80, Template = CreateTemplates.BlazorWebAssembly };

        Assert.Equal(light.Preset, dark.Preset);
    }

    [Fact]
    public void LoadPreset_KeepsTheNonVisualParamsAndNormalizes()
    {
        var state = CreateState.Default with { Item = "preview-03", Template = "blazor-wasm" };
        var loaded = state.LoadPreset("b1Ymqvgiu");

        Assert.Equal("blue", loaded.Theme);
        Assert.Equal("preview-03", loaded.Item);
        Assert.Equal("blazor-wasm", loaded.Template);
    }

    [Fact]
    public void ParsePresetInput_AcceptsAFlagSnippet()
    {
        Assert.Equal("b1Ymqvgiu", CreateState.ParsePresetInput("b1Ymqvgiu"));
        Assert.Equal("b1Ymqvgiu", CreateState.ParsePresetInput(" --preset b1Ymqvgiu "));
        Assert.Null(CreateState.ParsePresetInput("not a preset"));
    }

    [Fact]
    public void Randomize_ProducesANormalizedValidState()
    {
        var random = new Random(7);
        var state = CreateState.Default;

        for (var index = 0; index < 40; index++)
        {
            var next = state.Randomize(random);

            Assert.NotEqual(state.Preset, next.Preset);
            Assert.True(CreateState.IsValidThemeFor(next.BaseColor, next.Theme));
            Assert.True(CreateState.IsValidThemeFor(next.BaseColor, next.ChartColor));
            Assert.NotEqual(next.Font, next.FontHeading);
            Assert.Equal(PresetCodec.Encode(next.ToPreset()), next.Preset);

            if (next.Style is "lyra" or "sera")
            {
                Assert.Equal("none", next.Radius);
            }

            if (next.Style == "rhea")
            {
                Assert.NotEqual("large", next.Radius);
            }

            state = next;
        }
    }

    [Fact]
    public void Reset_ReturnsToTheDefaultPreset()
    {
        var state = CreateState.Default with { Style = "sera", BaseColor = "taupe", Theme = "taupe" };
        Assert.Equal("b0", state.Reset().Preset);
    }

    [Fact]
    public void History_RecordsUndoAndRedoSnapshots()
    {
        var history = new CreateHistory();
        var first = CreateState.Default;
        var second = first with { Style = "luma" };
        var third = second with { Theme = "blue" };

        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);

        history.Record(first);
        history.Record(second);

        Assert.True(history.CanUndo);
        Assert.Equal(second, history.Undo(third));
        Assert.True(history.CanRedo);

        Assert.Equal(first, history.Undo(second));
        Assert.Equal(second, history.Redo(first));
        Assert.Equal(third, history.Redo(second));
    }

    [Fact]
    public void History_KeepsAtMostFiftyEntries()
    {
        var history = new CreateHistory();
        var state = CreateState.Default;

        for (var index = 0; index < 60; index++)
        {
            history.Record(state);
            state = state with { Size = 100 + index };
        }

        var steps = 0;
        while (history.CanUndo)
        {
            var previous = history.Undo(state);
            Assert.NotNull(previous);
            state = previous!;
            steps++;
        }

        Assert.Equal(CreateHistory.Capacity, steps);
    }

    [Fact]
    public void Css_MergesTheThemeOverTheBaseColorAndAppliesTheRadius()
    {
        var state = CreateState.Default with
        {
            Theme = "blue",
            ChartColor = "blue",
            Radius = "small",
            MenuAccent = "bold",
            Font = "lora",
            FontHeading = "inherit",
        };

        var css = DesignSystemCss.BuildPresetCss(state, Resolve, null);

        Assert.Contains(":root {", css, StringComparison.Ordinal);
        Assert.Contains(".dark {", css, StringComparison.Ordinal);
        // The theme wins over the base color.
        Assert.Contains("--primary: oklch(0.546 0.245 262.881);", css, StringComparison.Ordinal);
        // The chart color overrides chart-1..5.
        Assert.Contains("--chart-1: oklch(0.809 0.105 251.813);", css, StringComparison.Ordinal);
        // A small radius replaces the theme's 0.625rem.
        Assert.Contains("--radius: 0.45rem;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--radius: 0.625rem;", css, StringComparison.Ordinal);
        // A bold accent turns the accent into the primary color.
        Assert.Contains("--accent: oklch(0.546 0.245 262.881);", css, StringComparison.Ordinal);
        // The font variables and the style guidance are part of the output.
        Assert.Contains("--font-sans: var(--font-lora)", css, StringComparison.Ordinal);
        Assert.Contains("--font-heading: var(--font-lora);", css, StringComparison.Ordinal);
        Assert.Contains("style-nova base-color-neutral", css, StringComparison.Ordinal);
    }

    [Fact]
    public void FontVariables_DefineTheFacesTheChainReferences()
    {
        var state = CreateState.Default with
        {
            Font = "lora",
            FontHeading = "instrument-serif",
            MenuAccent = "subtle",
        };

        var css = DesignSystemCss.BuildPresetCss(state, Resolve, null);

        // Without the definitions the --font-sans chain is invalid at computed-value time and the
        // browser silently keeps the fallback font, so the picked face never shows.
        Assert.Contains("--font-lora: 'Lora', serif;", css, StringComparison.Ordinal);
        Assert.Contains("--font-instrument-serif: 'Instrument Serif', serif;", css, StringComparison.Ordinal);
        Assert.Contains("--font-geist-mono: 'Geist Mono', monospace;", css, StringComparison.Ordinal);
        Assert.Contains("--font-sans: var(--font-lora)", css, StringComparison.Ordinal);
        Assert.Contains("--font-heading: var(--font-instrument-serif)", css, StringComparison.Ordinal);
    }

    [Fact]
    public void PreviewCss_DefinesTheFontFaces()
    {
        var state = CreateState.Default with { Font = "lora", FontHeading = "inherit" };

        var css = DesignSystemCss.BuildPreviewCss(state, Resolve, null);

        Assert.Contains("--font-lora: 'Lora', serif;", css, StringComparison.Ordinal);
        Assert.Contains("--font-sans: var(--font-lora)", css, StringComparison.Ordinal);
        Assert.Contains("--font-heading: var(--font-lora);", css, StringComparison.Ordinal);
    }

    [Fact]
    public void PreviewCss_AppliesTheBodyFaceToTheRoot()
    {
        var css = DesignSystemCss.BuildPreviewCss(CreateState.Default with { Font = "lora" }, Resolve, null);

        // The frame document has its own demo body font, so the root must consume --font-sans.
        Assert.Contains("font-family: var(--font-sans);", css, StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratedTemplate_LoadsThePickedFontAndAppliesIt()
    {
        var state = CreateState.Default with { Font = "lora" };
        var css = DesignSystemCss.BuildPresetCss(state, Resolve, null);

        var snippet = CreateSnippets.ForTemplate(state, CreateTemplates.BlazorServer, css, null);

        // The document loads the Google face, defines the --font-* chain and applies it on <body>.
        Assert.Contains("family=Lora", snippet, StringComparison.Ordinal);
        Assert.Contains("--font-lora: 'Lora', serif;", snippet, StringComparison.Ordinal);
        Assert.Contains("<body class=\"bg-background text-foreground font-sans\">", snippet, StringComparison.Ordinal);
    }

    [Fact]
    public void UsageSnippet_AppliesTheBodyFace()
    {
        var usage = CreateSnippets.Usage(CreateState.Default with { Font = "lora" });

        Assert.Contains("class=\"style-nova base-color-neutral font-sans\"", usage, StringComparison.Ordinal);
    }

    [Fact]
    public void PreviewCss_IsScopedToThePreviewRoot()
    {
        var state = CreateState.Default with { Radius = "large", MenuColor = "inverted" };
        var css = DesignSystemCss.BuildPreviewCss(state, Resolve, null);

        Assert.Contains("[data-slot=\"create-preview-root\"] {", css, StringComparison.Ordinal);
        Assert.Contains("[data-slot=\"create-preview-root\"].dark {", css, StringComparison.Ordinal);
        Assert.Contains("--radius: 0.875rem;", css, StringComparison.Ordinal);
        Assert.Contains("--font-mono:", css, StringComparison.Ordinal);
        Assert.DoesNotContain(":root {", css, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultRadius_KeepsTheThemeValue()
    {
        var state = CreateState.Default with { Radius = "default" };
        var css = DesignSystemCss.BuildPresetCss(state, Resolve, null);

        Assert.Contains("--radius: 0.625rem;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void Customizer_RendersEveryPickerAndThePresetCode()
    {
        var cut = Render<CreateCustomizer>(parameters => parameters
            .Add(p => p.State, CreateState.Default)
            .Add(p => p.Themes, new List<CreateThemeOption>())
            .Add(p => p.Fonts, CreateOptions.Fonts));

        var rows = cut.FindAll("[data-slot='create-picker']");
        Assert.Equal(10, rows.Count);

        var text = cut.Markup;
        foreach (var label in new[]
                 {
                     "Style", "Base Color", "Theme", "Chart Color", "Heading Font", "Font",
                     "Icon Library", "Radius", "Menu Color", "Menu Accent",
                 })
        {
            Assert.Contains(label, text, StringComparison.Ordinal);
        }

        Assert.Contains("--preset b0", cut.Find("[data-slot='create-preset-code']").TextContent, StringComparison.Ordinal);
        Assert.Equal("Nova", cut.Find("[data-field='style'] .create-picker-value").TextContent.Trim());
        Assert.Equal("Inter", cut.Find("[data-field='font'] .create-picker-value").TextContent.Trim());
        Assert.Contains("Open Preset", text, StringComparison.Ordinal);
        Assert.Contains("Get Code", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Customizer_CommitsAStyleChange()
    {
        CreateState? committed = null;
        var cut = Render<CreateCustomizer>(parameters => parameters
            .Add(p => p.State, CreateState.Default)
            .Add(p => p.StateChanged, (CreateState state) => committed = state));

        var picker = cut.Find("[data-field='style']");
        picker.ParentElement!.Click();

        cut.FindAll("[data-slot='dropdown-menu-radio-item']")
            .First(item => item.TextContent.Trim() == "Luma")
            .Click();

        Assert.NotNull(committed);
        Assert.Equal("luma", committed!.Style);
        Assert.NotEqual("b0", committed.Preset);
    }

    private static CreateThemeVars? Resolve(string name) => name switch
    {
        "blue" => new CreateThemeVars(ThemeLight, ThemeDark),
        "neutral" or "stone" or "taupe" => new CreateThemeVars(BaseLight, BaseDark),
        _ => new CreateThemeVars(BaseLight, BaseDark),
    };
}
