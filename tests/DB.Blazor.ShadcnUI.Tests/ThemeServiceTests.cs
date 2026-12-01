using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the P1 F9 theme contract: the resolved theme (default, cookie, query-string precedence and
/// invalid-value fallback), the JS persistence calls, both toggle directions, the provider's
/// cascading state/attributes and its event unsubscription.
/// </summary>
public class ThemeServiceTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;
    private readonly JSRuntimeInvocationHandler<ShadcnThemeStorage> _read;
    private readonly NavigationManager _navigation;
    private readonly ShadcnThemeService _service;

    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    public ThemeServiceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Strict;
        _module = JSInterop.SetupModule(ShadcnThemeService.ThemeModulePath);
        _read = _module.Setup<ShadcnThemeStorage>("readTheme");
        _read.SetResult(new ShadcnThemeStorage(null, null, null));
        _module.SetupVoid("applyTheme");
        _module.SetupVoid("writeTheme");

        _navigation = Services.GetRequiredService<NavigationManager>();
        _service = new ShadcnThemeService(Services.GetRequiredService<IJSRuntime>(), _navigation);
    }

    [Fact]
    public async Task GetAsync_UsesTheDefault_WhenNothingIsStoredOrQueried()
    {
        var theme = await _service.GetAsync(Token);

        Assert.Equal(ShadcnTheme.Default, theme);
        Assert.Equal(ShadcnThemePreset.Nova, theme.Preset);
        Assert.Equal(ShadcnThemeMode.System, theme.Mode);
        Assert.Equal(ShadcnThemeContrast.Normal, theme.Contrast);
    }

    [Fact]
    public async Task GetAsync_ReadsTheStoredCookieValue()
    {
        _read.SetResult(new ShadcnThemeStorage("vega", "dark", "more"));

        var theme = await _service.GetAsync(Token);

        Assert.Equal(new ShadcnTheme(ShadcnThemePreset.Vega, ShadcnThemeMode.Dark, ShadcnThemeContrast.More), theme);
    }

    [Fact]
    public async Task GetAsync_ParsesTheQueryString()
    {
        _navigation.NavigateTo("http://localhost/docs?theme=lyra&mode=dark&contrast=wcag");

        var theme = await _service.GetAsync(Token);

        Assert.Equal(new ShadcnTheme(ShadcnThemePreset.Lyra, ShadcnThemeMode.Dark, ShadcnThemeContrast.Wcag), theme);
    }

    [Fact]
    public async Task GetAsync_StoredChoiceWinsOverTheQueryString()
    {
        _read.SetResult(new ShadcnThemeStorage("luma", "light", "normal"));
        _navigation.NavigateTo("http://localhost/?theme=vega&mode=dark&contrast=wcag");

        var theme = await _service.GetAsync(Token);

        Assert.Equal(new ShadcnTheme(ShadcnThemePreset.Luma, ShadcnThemeMode.Light, ShadcnThemeContrast.Normal), theme);
    }

    [Fact]
    public async Task GetAsync_InvalidStoredFieldFallsBackToTheQueryField()
    {
        _read.SetResult(new ShadcnThemeStorage("not-a-preset", "dark", null));
        _navigation.NavigateTo("http://localhost/?theme=maia&mode=light");

        var theme = await _service.GetAsync(Token);

        Assert.Equal(new ShadcnTheme(ShadcnThemePreset.Maia, ShadcnThemeMode.Dark, ShadcnThemeContrast.Normal), theme);
    }

    [Fact]
    public async Task GetAsync_InvalidValuesFallBackToTheDefault()
    {
        _read.SetResult(new ShadcnThemeStorage("nope", "sideways", "loud"));
        _navigation.NavigateTo("http://localhost/?theme=also-nope&mode=also-nope&contrast=also-nope");

        var theme = await _service.GetAsync(Token);

        Assert.Equal(ShadcnTheme.Default, theme);
    }

    [Fact]
    public async Task GetAsync_AppliesTheResolvedThemeThroughTheBrowserModule()
    {
        _read.SetResult(new ShadcnThemeStorage("sera", "dark", "wcag"));

        await _service.GetAsync(Token);

        var apply = Assert.Single(_module.Invocations["applyTheme"]);
        var stored = Assert.IsType<ShadcnThemeStorage>(Assert.Single(apply.Arguments));
        Assert.Equal(new ShadcnThemeStorage("sera", "dark", "wcag"), stored);
    }

    [Fact]
    public async Task GetAsync_CachesTheResolvedTheme()
    {
        await _service.GetAsync(Token);
        await _service.GetAsync(Token);

        Assert.Single(_module.Invocations["readTheme"]);
        Assert.Single(_module.Invocations["applyTheme"]);
    }

    [Fact]
    public async Task SetAsync_PersistsTheNormalizedTheme()
    {
        var theme = new ShadcnTheme(ShadcnThemePreset.Vega, ShadcnThemeMode.Dark, ShadcnThemeContrast.Wcag);

        await _service.SetAsync(theme, Token);

        var write = Assert.Single(_module.Invocations["writeTheme"]);
        var stored = Assert.IsType<ShadcnThemeStorage>(Assert.Single(write.Arguments));
        Assert.Equal(new ShadcnThemeStorage("vega", "dark", "wcag"), stored);
        Assert.Equal(theme, _service.Current);
        Assert.Empty(_module.Invocations["applyTheme"]);
    }

    [Fact]
    public async Task SetAsync_RaisesChanged()
    {
        var changes = new List<ShadcnTheme>();
        _service.Changed += changes.Add;

        var theme = new ShadcnTheme(ShadcnThemePreset.Rhea, ShadcnThemeMode.Light, ShadcnThemeContrast.More);
        await _service.SetAsync(theme, Token);

        Assert.Equal(new[] { theme }, changes);
    }

    [Fact]
    public async Task SetAsync_NormalizesOutOfRangeEnums()
    {
        await _service.SetAsync(new ShadcnTheme((ShadcnThemePreset)99, (ShadcnThemeMode)99, (ShadcnThemeContrast)99), Token);

        Assert.Equal(ShadcnTheme.Default, _service.Current);
    }

    [Fact]
    public async Task ToggleModeAsync_LightBecomesDark()
    {
        _read.SetResult(new ShadcnThemeStorage("nova", "light", "normal"));

        var theme = await _service.ToggleModeAsync(Token);

        Assert.Equal(ShadcnThemeMode.Dark, theme.Mode);
        var write = Assert.Single(_module.Invocations["writeTheme"]);
        Assert.Equal("dark", Assert.IsType<ShadcnThemeStorage>(Assert.Single(write.Arguments)).Mode);
    }

    [Fact]
    public async Task ToggleModeAsync_DarkBecomesLight()
    {
        _read.SetResult(new ShadcnThemeStorage("nova", "dark", "normal"));

        var theme = await _service.ToggleModeAsync(Token);

        Assert.Equal(ShadcnThemeMode.Light, theme.Mode);
        Assert.Equal(ShadcnThemeMode.Light, _service.Current.Mode);
    }

    [Fact]
    public async Task ToggleModeAsync_SystemBecomesDark()
    {
        var theme = await _service.ToggleModeAsync(Token);

        Assert.Equal(ShadcnThemeMode.Dark, theme.Mode);
    }

    [Fact]
    public void ParseQuery_AcceptsThePresetAliasAndTheLastValueWins()
    {
        var query = ShadcnThemeService.ParseQuery(
            "http://localhost/?preset=luma&theme=vega&mode=light&mode=dark&contrast=more#section");

        Assert.Equal("vega", query.Preset);
        Assert.Equal("dark", query.Mode);
        Assert.Equal("more", query.Contrast);
    }

    [Fact]
    public void AddShadcnTheming_RegistersOneScopedService()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IJSRuntime>(new NullJsRuntime());
        services.AddSingleton<NavigationManager>(new TestNavigationManager());
        services.AddShadcnTheming();

        using var provider = services.BuildServiceProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        var service = first.ServiceProvider.GetRequiredService<IShadcnThemeService>();
        Assert.Same(service, first.ServiceProvider.GetRequiredService<ShadcnThemeService>());
        Assert.NotSame(service, second.ServiceProvider.GetRequiredService<IShadcnThemeService>());
    }

    private sealed class NullJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(
            string identifier,
            CancellationToken cancellationToken,
            object?[]? args) => throw new NotSupportedException();
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("http://localhost/", "http://localhost/");

        protected override void NavigateToCore(string uri, bool forceLoad)
        {
            Uri = ToAbsoluteUri(uri).ToString();
        }
    }
}

/// <summary>
/// Pins what <see cref="ShadcnThemeProvider"/> renders and does: the resolved theme attributes,
/// the apply call, the cascaded child content and the event unsubscription on dispose. The service
/// is registered before the first render, as a scope-consuming component requires.
/// </summary>
public class ThemeProviderTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;
    private readonly JSRuntimeInvocationHandler<ShadcnThemeStorage> _read;

    public ThemeProviderTests()
    {
        JSInterop.Mode = JSRuntimeMode.Strict;
        _module = JSInterop.SetupModule(ShadcnThemeService.ThemeModulePath);
        _read = _module.Setup<ShadcnThemeStorage>("readTheme");
        _read.SetResult(new ShadcnThemeStorage(null, null, null));
        _module.SetupVoid("applyTheme");
        _module.SetupVoid("writeTheme");
    }

    [Fact]
    public void Provider_RendersTheResolvedThemeAsDataAttributes()
    {
        _read.SetResult(new ShadcnThemeStorage("vega", "dark", "wcag"));
        Services.AddSingleton<IShadcnThemeService>(provider => new ShadcnThemeService(
            provider.GetRequiredService<IJSRuntime>(),
            provider.GetRequiredService<NavigationManager>()));

        var cut = Render<ShadcnThemeProvider>();
        cut.WaitForAssertion(() =>
        {
            var wrapper = cut.Find("[data-slot='theme-provider']");
            Assert.Equal("vega", wrapper.GetAttribute("data-theme"));
            Assert.Equal("dark", wrapper.GetAttribute("data-mode"));
            Assert.Equal("wcag", wrapper.GetAttribute("data-contrast"));
        });
    }

    [Fact]
    public void Provider_AppliesTheThemeAndCascadesIt()
    {
        _read.SetResult(new ShadcnThemeStorage("mira", "light", "more"));
        Services.AddSingleton<IShadcnThemeService>(provider => new ShadcnThemeService(
            provider.GetRequiredService<IJSRuntime>(),
            provider.GetRequiredService<NavigationManager>()));

        var cut = Render<ShadcnThemeProvider>(parameters => parameters
            .AddChildContent("<span data-testid='child'>child</span>"));

        cut.WaitForAssertion(() =>
        {
            var apply = Assert.Single(_module.Invocations["applyTheme"]);
            var stored = Assert.IsType<ShadcnThemeStorage>(Assert.Single(apply.Arguments));
            Assert.Equal(new ShadcnThemeStorage("mira", "light", "more"), stored);
            Assert.NotNull(cut.Find("[data-testid='child']"));
        });
    }

    [Fact]
    public void Provider_UnsubscribesFromTheServiceOnDispose()
    {
        var fake = new FakeThemeService();
        Services.AddSingleton<IShadcnThemeService>(fake);

        var cut = Render<ShadcnThemeProvider>();
        cut.WaitForAssertion(() => Assert.Equal(1, fake.Subscribers));

        cut.Instance.Dispose();

        Assert.Equal(0, fake.Subscribers);
    }

    private sealed class FakeThemeService : IShadcnThemeService
    {
        private Action<ShadcnTheme>? _changed;

        public event Action<ShadcnTheme>? Changed
        {
            add => _changed += value;
            remove => _changed -= value;
        }

        public int Subscribers => _changed?.GetInvocationList().Length ?? 0;

        public ShadcnTheme Current => ShadcnTheme.Default;

        public Task<ShadcnTheme> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ShadcnTheme.Default);

        public Task SetAsync(ShadcnTheme theme, CancellationToken cancellationToken = default)
        {
            _changed?.Invoke(theme);
            return Task.CompletedTask;
        }

        public Task<ShadcnTheme> ToggleModeAsync(CancellationToken cancellationToken = default) =>
            GetAsync(cancellationToken);
    }
}
