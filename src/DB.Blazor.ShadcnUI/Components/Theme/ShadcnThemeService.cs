using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Reads, persists and applies the shadcn/ui theme (preset, mode and contrast). Register it with
/// <c>AddShadcnTheming()</c>, or let <see cref="ShadcnThemeProvider"/> create one when the host
/// prefers not to register anything.
/// </summary>
/// <remarks>
/// Persistence is browser-side: a <c>dp-theme</c> cookie and a matching <c>localStorage</c> entry
/// are written by <c>dp-theme.js</c>. Precedence is "last explicit choice &gt; query string &gt;
/// default", so an app can deep-link <c>?theme=vega&amp;mode=dark&amp;contrast=wcag</c> without
/// fighting a stored preference. There is no ASP.NET dependency: the service only uses
/// <see cref="Microsoft.JSInterop.IJSRuntime"/> and <see cref="Microsoft.AspNetCore.Components.NavigationManager"/>.
/// </remarks>
public interface IShadcnThemeService
{
    /// <summary>Raised after <see cref="SetAsync"/> or <see cref="ToggleModeAsync"/> changes the theme.</summary>
    event Action<ShadcnTheme>? Changed;

    /// <summary>The last resolved theme, or <see cref="ShadcnTheme.Default"/> before the first read.</summary>
    ShadcnTheme Current { get; }

    /// <summary>
    /// Resolves the current theme (stored choice, then query string, then <see cref="ShadcnTheme.Default"/>)
    /// and applies it to <c>&lt;html&gt;</c> on the first call. The result is cached for the circuit.
    /// </summary>
    /// <param name="cancellationToken">Cancels the JavaScript interop.</param>
    Task<ShadcnTheme> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Stores, applies and broadcasts <paramref name="theme"/>.</summary>
    /// <param name="theme">The theme to persist.</param>
    /// <param name="cancellationToken">Cancels the JavaScript interop.</param>
    Task SetAsync(ShadcnTheme theme, CancellationToken cancellationToken = default);

    /// <summary>
    /// Flips the mode and returns the new theme: <see cref="ShadcnThemeMode.Light"/> ↔
    /// <see cref="ShadcnThemeMode.Dark"/>; <see cref="ShadcnThemeMode.System"/> becomes dark.
    /// </summary>
    /// <param name="cancellationToken">Cancels the JavaScript interop.</param>
    Task<ShadcnTheme> ToggleModeAsync(CancellationToken cancellationToken = default);
}

/// <summary>The default implementation of <see cref="IShadcnThemeService"/>.</summary>
public sealed class ShadcnThemeService : IShadcnThemeService
{
    /// <summary>The browser module that owns the cookie, storage and <c>&lt;html&gt;</c> attributes.</summary>
    public const string ThemeModulePath = "./_content/DB.Blazor.ShadcnUI/dp-theme.js";

    private readonly Microsoft.JSInterop.IJSRuntime _js;
    private readonly Microsoft.AspNetCore.Components.NavigationManager _navigation;
    private ShadcnTheme? _current;

    /// <summary>Creates the service for one circuit or WebAssembly application.</summary>
    /// <param name="js">The JS runtime used for the browser module.</param>
    /// <param name="navigation">The navigation manager whose query string is the fallback source.</param>
    public ShadcnThemeService(
        Microsoft.JSInterop.IJSRuntime js,
        Microsoft.AspNetCore.Components.NavigationManager navigation)
    {
        _js = js ?? throw new ArgumentNullException(nameof(js));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
    }

    /// <inheritdoc />
    public event Action<ShadcnTheme>? Changed;

    /// <inheritdoc />
    public ShadcnTheme Current => _current ?? ShadcnTheme.Default;

    /// <inheritdoc />
    public async Task<ShadcnTheme> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_current is { } cached)
        {
            return cached;
        }

        var stored = await ReadStoredAsync(cancellationToken).ConfigureAwait(false);
        var query = ParseQuery(_navigation.Uri);
        var resolved = Resolve(stored, query);

        _current = resolved;
        await ApplyAsync(resolved, persist: false, cancellationToken).ConfigureAwait(false);
        return resolved;
    }

    /// <inheritdoc />
    public async Task SetAsync(ShadcnTheme theme, CancellationToken cancellationToken = default)
    {
        var normalized = ShadcnThemeNames.Normalize(theme);
        _current = normalized;

        await ApplyAsync(normalized, persist: true, cancellationToken).ConfigureAwait(false);
        Changed?.Invoke(normalized);
    }

    /// <inheritdoc />
    public async Task<ShadcnTheme> ToggleModeAsync(CancellationToken cancellationToken = default)
    {
        var current = await GetAsync(cancellationToken).ConfigureAwait(false);
        var next = current with
        {
            Mode = current.Mode == ShadcnThemeMode.Dark
                ? ShadcnThemeMode.Light
                : ShadcnThemeMode.Dark,
        };

        await SetAsync(next, cancellationToken).ConfigureAwait(false);
        return next;
    }

    /// <summary>
    /// Merges the stored and query values field by field. A valid stored value wins over a valid
    /// query value, which wins over <see cref="ShadcnTheme.Default"/>; invalid values are ignored.
    /// </summary>
    /// <param name="stored">The cookie/localStorage value, or <c>null</c>.</param>
    /// <param name="query">The values parsed from the URL query, or <c>null</c>.</param>
    internal static ShadcnTheme Resolve(ShadcnThemeStorage? stored, ShadcnThemeStorage? query)
    {
        var preset = ShadcnTheme.Default.Preset;
        var mode = ShadcnTheme.Default.Mode;
        var contrast = ShadcnTheme.Default.Contrast;

        if (ShadcnThemeNames.TryParsePreset(query?.Preset, out var queryPreset))
        {
            preset = queryPreset;
        }

        if (ShadcnThemeNames.TryParseMode(query?.Mode, out var queryMode))
        {
            mode = queryMode;
        }

        if (ShadcnThemeNames.TryParseContrast(query?.Contrast, out var queryContrast))
        {
            contrast = queryContrast;
        }

        if (ShadcnThemeNames.TryParsePreset(stored?.Preset, out var storedPreset))
        {
            preset = storedPreset;
        }

        if (ShadcnThemeNames.TryParseMode(stored?.Mode, out var storedMode))
        {
            mode = storedMode;
        }

        if (ShadcnThemeNames.TryParseContrast(stored?.Contrast, out var storedContrast))
        {
            contrast = storedContrast;
        }

        return new ShadcnTheme(preset, mode, contrast);
    }

    /// <summary>
    /// Parses <c>?theme=…&amp;mode=…&amp;contrast=…</c>. <c>preset</c> is accepted as an alias for
    /// <c>theme</c>; with repeated keys the last value wins. Unknown keys are ignored.
    /// </summary>
    /// <param name="uri">The absolute or relative URI.</param>
    internal static ShadcnThemeStorage ParseQuery(string? uri)
    {
        string? preset = null;
        string? mode = null;
        string? contrast = null;

        if (string.IsNullOrEmpty(uri))
        {
            return new ShadcnThemeStorage(preset, mode, contrast);
        }

        var queryIndex = uri.IndexOf('?', StringComparison.Ordinal);
        if (queryIndex < 0 || queryIndex == uri.Length - 1)
        {
            return new ShadcnThemeStorage(preset, mode, contrast);
        }

        var fragmentIndex = uri.IndexOf('#', queryIndex);
        var query = fragmentIndex < 0
            ? uri[(queryIndex + 1)..]
            : uri[(queryIndex + 1)..fragmentIndex];

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
            {
                continue;
            }

            var key = Decode(pair[..separator]);
            var value = Decode(pair[(separator + 1)..]);
            if (value.Length == 0)
            {
                continue;
            }

            if (string.Equals(key, "theme", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, "preset", StringComparison.OrdinalIgnoreCase))
            {
                preset = value;
            }
            else if (string.Equals(key, "mode", StringComparison.OrdinalIgnoreCase))
            {
                mode = value;
            }
            else if (string.Equals(key, "contrast", StringComparison.OrdinalIgnoreCase))
            {
                contrast = value;
            }
        }

        return new ShadcnThemeStorage(preset, mode, contrast);
    }

    private static string Decode(string value)
    {
        try
        {
            return Uri.UnescapeDataString(value.Replace('+', ' ')).Trim();
        }
        catch (UriFormatException)
        {
            return value.Trim();
        }
    }

    private async Task<ShadcnThemeStorage?> ReadStoredAsync(CancellationToken cancellationToken)
    {
        try
        {
            var module = await ShadcnJs.ImportAsync(_js, ThemeModulePath).ConfigureAwait(false);
            return await module
                .InvokeAsync<ShadcnThemeStorage?>("readTheme", cancellationToken, null)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Prerender has no browser, a disconnected circuit has no JS, and a strict host may
            // block the module: the query/default path still works, so a failed read is not fatal.
            return null;
        }
    }

    private async Task ApplyAsync(
        ShadcnTheme theme,
        bool persist,
        CancellationToken cancellationToken)
    {
        var storage = new ShadcnThemeStorage(
            theme.Preset.ToDataValue(),
            theme.Mode.ToDataValue(),
            theme.Contrast.ToDataValue());

        try
        {
            var module = await ShadcnJs.ImportAsync(_js, ThemeModulePath).ConfigureAwait(false);
            await ShadcnJs
                .InvokeVoidAsync(module, persist ? "writeTheme" : "applyTheme", storage)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Same as the read: a missing browser module must not break a server render.
            _ = exception;
        }
    }

    /// <inheritdoc />
    public override string ToString() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{Current.Preset.ToDataValue()}/{Current.Mode.ToDataValue()}/{Current.Contrast.ToDataValue()}");
}
