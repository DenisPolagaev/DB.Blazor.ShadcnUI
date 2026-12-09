using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ThemeToggle : ShadcnComponent
{
    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>The accessible label; <c>Toggle theme</c> by default.</summary>
    [Parameter]
    public string AriaLabel { get; set; } = "Toggle theme";

    [CascadingParameter]
    private ShadcnTheme? Theme { get; set; }

    [CascadingParameter]
    private ShadcnThemeProvider? Provider { get; set; }

    private bool IsDark => (Theme ?? ShadcnTheme.Default).Mode == ShadcnThemeMode.Dark;

    private async Task ToggleAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args)
    {
        _ = args;

        if (Provider is not null)
        {
            await Provider.ToggleModeAsync();
            return;
        }

        var service = Services.GetService<IShadcnThemeService>();
        if (service is not null)
        {
            await service.ToggleModeAsync();
        }
    }
}
