using Microsoft.Extensions.DependencyInjection;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Registers the programmatic tooltip service.</summary>
public static class TooltipServiceCollectionExtensions
{
    /// <summary>
    /// Adds the scoped <see cref="TooltipService"/>. Render <see cref="TooltipHost"/> once in the
    /// layout afterwards; the declarative <see cref="Tooltip"/> composition needs neither.
    /// </summary>
    /// <param name="services">The application's service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddShadcnTooltips(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<TooltipService>();
        return services;
    }
}
