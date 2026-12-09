using Microsoft.Extensions.DependencyInjection;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Registers the programmatic context-menu service.</summary>
public static class ContextMenuServiceCollectionExtensions
{
    /// <summary>
    /// Adds the scoped <see cref="ContextMenuService"/>. Render <see cref="ContextMenuHost"/> once
    /// in the layout afterwards; the declarative <see cref="ContextMenu"/> composition needs
    /// neither.
    /// </summary>
    /// <param name="services">The application's service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddShadcnContextMenus(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<ContextMenuService>();
        return services;
    }
}
