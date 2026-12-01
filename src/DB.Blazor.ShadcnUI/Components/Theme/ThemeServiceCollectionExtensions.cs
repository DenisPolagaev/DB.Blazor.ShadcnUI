using Microsoft.Extensions.DependencyInjection;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Registers the optional theming infrastructure.</summary>
public static class ThemeServiceCollectionExtensions
{
    /// <summary>
    /// Adds the scoped <see cref="ShadcnThemeService"/> and its <see cref="IShadcnThemeService"/>
    /// interface. Components do not need this call: <see cref="ShadcnThemeProvider"/> creates an
    /// unregistered service for its own subtree. Register it when the application also wants to
    /// read or change the theme outside a provider.
    /// </summary>
    /// <param name="services">The application's service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddShadcnTheming(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ShadcnThemeService>();
        services.AddScoped<IShadcnThemeService>(provider => provider.GetRequiredService<ShadcnThemeService>());
        return services;
    }
}
