using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Create;

/// <summary>Behaviour of the design-system customizer card and its two dialogs.</summary>
public partial class CreateCustomizer
{
    /// <summary>The current design-system state.</summary>
    [Parameter]
    public CreateState State { get; set; } = CreateState.Default;

    /// <summary>Raised for every committed change (the page records history and updates the URL).</summary>
    [Parameter]
    public EventCallback<CreateState> StateChanged { get; set; }

    /// <summary>The theme catalog with CSS variables; when empty only names are shown.</summary>
    [Parameter]
    public IReadOnlyList<CreateThemeOption> Themes { get; set; } = [];

    /// <summary>The font catalog; when empty <see cref="CreateOptions.Fonts"/> is used.</summary>
    [Parameter]
    public IReadOnlyList<CreateFontOption> Fonts { get; set; } = [];

    /// <summary>Resolves a theme name to its CSS variables (used by "Get Code").</summary>
    [Parameter]
    public Func<string, CreateThemeVars?>? ThemeResolver { get; set; }

    /// <summary>True when the page has an undo step.</summary>
    [Parameter]
    public bool CanUndo { get; set; }

    /// <summary>True when the page has a redo step.</summary>
    [Parameter]
    public bool CanRedo { get; set; }

    /// <summary>Raised by the menu's Undo item.</summary>
    [Parameter]
    public EventCallback OnUndo { get; set; }

    /// <summary>Raised by the menu's Redo item.</summary>
    [Parameter]
    public EventCallback OnRedo { get; set; }

    private IReadOnlyList<CreateFontOption> FontCatalog => Fonts is { Count: > 0 } ? Fonts : CreateOptions.Fonts;

    private IReadOnlyList<CreateThemeOption> ThemeCatalog => Themes;

    private IReadOnlyList<CreateThemeOption> AvailableThemes
    {
        get
        {
            if (Themes.Count > 0)
            {
                return Themes
                    .Where(theme => CreateState.IsValidThemeFor(State.BaseColor, theme.Name))
                    .ToList();
            }

            return PresetCodec.Themes
                .Where(theme => CreateState.IsValidThemeFor(State.BaseColor, theme))
                .Select(theme => new CreateThemeOption(theme, TitleCase(theme), CreateThemeVars.Empty))
                .ToList();
        }
    }

    private string BodyTitle => CreateOptions.FindFont(FontCatalog, State.Font)?.Title ?? State.Font;

    private string HeadingTitle => string.Equals(State.FontHeading, "inherit", StringComparison.Ordinal)
        ? BodyTitle
        : CreateOptions.FindFont(FontCatalog, State.FontHeading)?.Title ?? State.FontHeading;

    private IReadOnlyList<FontGroup> FontGroups => FontCatalog
        .GroupBy(font => font.Type, StringComparer.Ordinal)
        .Select(group => new FontGroup(
            char.ToUpperInvariant(group.Key[0]) + group.Key[1..],
            group.ToList()))
        .ToList();

    private bool IsRadiusLocked => State.Style is "lyra" or "sera";

    private string MenuColorChoice =>
        State.MenuColor.StartsWith("inverted", StringComparison.Ordinal) ? "inverted" : "default";

    private string MenuSurfaceChoice =>
        CreateState.IsTranslucentMenu(State.MenuColor) ? "translucent" : "solid";

    private string PresetCss => DesignSystemCss.BuildPresetCss(State, ThemeResolver, FontCatalog);

    private string UsageSnippet => CreateSnippets.Usage(State);

    private string TemplateSnippet => CreateSnippets.ForTemplate(State, State.Template, PresetCss, FontCatalog);

    private static string TitleCase(string value) =>
        string.Join(' ', value.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    private bool IsBaseColor(string name) => CreateState.BaseColors.Contains(name);

    private string ThemeTitle(string? name) =>
        ThemeCatalog.FirstOrDefault(theme => string.Equals(theme.Name, name, StringComparison.Ordinal))?.Title
        ?? (name is null ? string.Empty : TitleCase(name));

    private string? DotStyle(string? name)
    {
        var theme = ThemeCatalog.FirstOrDefault(option => string.Equals(option.Name, name, StringComparison.Ordinal));
        if (theme is null)
        {
            return null;
        }

        var key = IsBaseColor(name ?? string.Empty) ? "muted-foreground" : "primary";
        return theme.Vars.Dark.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? $"background-color: {value}"
            : null;
    }

    private Task CommitAsync(CreateState next)
    {
        var normalized = next.Normalized();
        if (EqualityComparer<CreateState>.Default.Equals(normalized, State))
        {
            return Task.CompletedTask;
        }

        if (StateChanged.HasDelegate)
        {
            return StateChanged.InvokeAsync(normalized);
        }

        State = normalized;
        return InvokeAsync(StateHasChanged);
    }

    private Task OnStyleAsync(string? value) => CommitAsync(State with { Style = value ?? State.Style });

    private Task OnBaseColorAsync(string? value) => CommitAsync(State with { BaseColor = value ?? State.BaseColor });

    private Task OnThemeAsync(string? value) => CommitAsync(State with { Theme = value ?? State.Theme });

    private Task OnChartColorAsync(string? value) => CommitAsync(State with { ChartColor = value ?? State.ChartColor });

    private Task OnFontAsync(string? value) => CommitAsync(State with { Font = value ?? State.Font });

    private Task OnFontHeadingAsync(string? value) => CommitAsync(State with { FontHeading = value ?? State.FontHeading });

    private Task OnRadiusAsync(string? value) => CommitAsync(State with { Radius = value ?? State.Radius });

    private Task OnIconLibraryAsync(string? value) => CommitAsync(State with { IconLibrary = value ?? State.IconLibrary });

    private Task OnMenuAccentAsync(string? value) => CommitAsync(State with { MenuAccent = value ?? State.MenuAccent });

    private Task OnMenuColorChoiceAsync(string? value) =>
        SetMenuAsync(string.Equals(value, "inverted", StringComparison.Ordinal), CreateState.IsTranslucentMenu(State.MenuColor));

    private Task OnMenuSurfaceAsync(string? value) =>
        SetMenuAsync(MenuColorChoice == "inverted", string.Equals(value, "translucent", StringComparison.Ordinal));

    private Task SetMenuAsync(bool inverted, bool translucent)
    {
        var menuColor = (inverted ? "inverted" : "default") + (translucent ? "-translucent" : string.Empty);
        return CommitAsync(State with
        {
            MenuColor = menuColor,
            MenuAccent = translucent ? "subtle" : State.MenuAccent,
        });
    }

    private Task OnTemplateAsync(string template) =>
        CreateTemplates.IsKnown(template)
            ? CommitAsync(State with { Template = template })
            : Task.CompletedTask;

    private Task OnRtlAsync(bool value) => CommitAsync(State with { Rtl = value });

    private Task OnPointerAsync(bool value) => CommitAsync(State with { Pointer = value });

    private async Task RandomizeAsync() => await CommitAsync(State.Randomize());

    private Task ResetAsync() => CommitAsync(State.Reset() with { Item = State.Item, Template = State.Template });

    private async Task UndoAsync()
    {
        if (OnUndo.HasDelegate)
        {
            await OnUndo.InvokeAsync();
        }
    }

    private async Task RedoAsync()
    {
        if (OnRedo.HasDelegate)
        {
            await OnRedo.InvokeAsync();
        }
    }

    private Task OpenPresetAsync()
    {
        _openPresetOpen = true;
        return Task.CompletedTask;
    }

    private Task CloseOpenPresetAsync()
    {
        _openPresetOpen = false;
        _presetInput = string.Empty;
        return Task.CompletedTask;
    }

    private async Task ApplyPresetAsync()
    {
        var code = CreateState.ParsePresetInput(_presetInput);
        if (code is null)
        {
            return;
        }

        await CommitAsync(State.LoadPreset(code));
        await CloseOpenPresetAsync();
    }

    private Task OpenGetCodeAsync()
    {
        _getCodeOpen = true;
        return Task.CompletedTask;
    }

    private Task CloseGetCodeAsync()
    {
        _getCodeOpen = false;
        return Task.CompletedTask;
    }

    private Task CopyPresetAsync() => CopyAsync("--preset " + State.Preset);

    private Task CopyCssAsync() => CopyAsync(PresetCss);

    private Task CopyUsageAsync() => CopyAsync(UsageSnippet);

    private Task CopyTemplateAsync() => CopyAsync(TemplateSnippet);

    private Task ShareAsync()
    {
        var baseUri = Navigation.BaseUri.TrimEnd('/');
        return CopyAsync(baseUri + "/create" + State.ToQueryString());
    }

    private async Task CopyAsync(string text)
    {
        // dp-create.js ships with the library: it writes through the async clipboard API and falls
        // back to a hidden textarea on insecure origins.
        try
        {
            var module = await Js.InvokeAsync<IJSObjectReference>(
                "import", "/_content/DB.Blazor.ShadcnUI/dp-create.js");
            await module.InvokeVoidAsync("copyText", text);
            return;
        }
        catch (Exception)
        {
            // JS is unavailable (unit tests) or the module import failed.
        }

        try
        {
            await Js.InvokeVoidAsync("navigator.clipboard.writeText", text);
        }
        catch (Exception)
        {
            // The clipboard API is unavailable; the button stays harmless rather than throwing.
        }
    }

    /// <summary>One font group in the picker (sans, serif or mono).</summary>
    /// <param name="Label">The group heading.</param>
    /// <param name="Items">The fonts of that class.</param>
    private sealed record FontGroup(string Label, IReadOnlyList<CreateFontOption> Items);
}
