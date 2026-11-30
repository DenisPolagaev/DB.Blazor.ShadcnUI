using Microsoft.Extensions.DependencyInjection;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Registers the dialog service and the host's dependencies.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the scoped <see cref="ShadcnDialogService"/> and its <see cref="IShadcnDialogService"/>
    /// interface. Render <see cref="DialogHost"/> once in the layout afterwards.
    /// </summary>
    /// <param name="services">The application's service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddShadcnDialogs(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ShadcnDialogService>();
        services.AddScoped<IShadcnDialogService>(provider => provider.GetRequiredService<ShadcnDialogService>());
        return services;
    }
}
