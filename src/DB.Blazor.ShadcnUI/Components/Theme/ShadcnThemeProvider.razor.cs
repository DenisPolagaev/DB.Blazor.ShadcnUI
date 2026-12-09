using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Microsoft.Extensions.DependencyInjection;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ShadcnThemeProvider : ShadcnComponent
{
    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    /// <summary>
    /// Optional controlled theme. When set, the provider uses it instead of reading the stored
    /// value and persists it once; leave it <c>null</c> to let the service resolve and own the state.
    /// </summary>
    [Parameter]
    public ShadcnTheme? Theme { get; set; }

    /// <summary>The subtree that receives the cascaded theme.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private IShadcnThemeService? _service;
    private ShadcnTheme _state = ShadcnTheme.Default;
    private bool _initialized;
    private bool _disposed;

    /// <summary>The resolved theme; the value cascaded to the subtree.</summary>
    public ShadcnTheme State => Theme ?? _state;

    /// <summary>The service behind the provider; available after the first render.</summary>
    public IShadcnThemeService? Service => _service;

    /// <summary>Stores and applies a theme. Safe to call from a child control or the page.</summary>
    /// <param name="theme">The theme to store.</param>
    public Task SetAsync(ShadcnTheme theme) => EnsureService().SetAsync(theme);

    /// <summary>Changes only the preset and keeps the current mode and contrast.</summary>
    /// <param name="preset">The new preset.</param>
    public Task SetPresetAsync(ShadcnThemePreset preset) =>
        SetAsync(State with { Preset = preset });

    /// <summary>Changes only the contrast overlay and keeps the current preset and mode.</summary>
    /// <param name="contrast">The new contrast level.</param>
    public Task SetContrastAsync(ShadcnThemeContrast contrast) =>
        SetAsync(State with { Contrast = contrast });

    /// <summary>Flips light/dark (system becomes dark) and returns the new theme.</summary>
    public Task<ShadcnTheme> ToggleModeAsync() => EnsureService().ToggleModeAsync();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (Theme is { } controlled)
        {
            _state = ShadcnThemeNames.Normalize(controlled);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || _initialized)
        {
            return;
        }

        _initialized = true;
        _service = EnsureService();
        _service.Changed += OnServiceChanged;

        if (Theme is { } controlled)
        {
            _state = ShadcnThemeNames.Normalize(controlled);
            await _service.SetAsync(_state);
        }
        else
        {
            _state = await _service.GetAsync();
        }

        if (!_disposed)
        {
            StateHasChanged();
        }
    }

    private IShadcnThemeService EnsureService()
    {
        if (_service is not null)
        {
            return _service;
        }

        _service = Services.GetService<IShadcnThemeService>()
            ?? new ShadcnThemeService(Js, Navigation);
        return _service;
    }

    private void OnServiceChanged(ShadcnTheme theme)
    {
        if (Theme is not null || _disposed)
        {
            return;
        }

        _state = theme;
        _ = InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        if (_service is not null)
        {
            _service.Changed -= OnServiceChanged;
        }
    }
}
