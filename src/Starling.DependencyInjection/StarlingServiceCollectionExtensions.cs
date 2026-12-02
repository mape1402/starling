using Microsoft.Extensions.DependencyInjection;

namespace Starling.DependencyInjection;

/// <summary>Registers Starling's DI integration.</summary>
public static class StarlingServiceCollectionExtensions
{
    public static IStarlingBuilder AddStarling(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (!services.Any(descriptor => descriptor.ServiceType == typeof(ISelectionStateStore)))
        {
            services.AddSingleton<ISelectionStateStore, InMemorySelectionStateStore>();
        }

        if (!services.Any(descriptor => descriptor.ServiceType == typeof(IRandomSource)))
        {
            services.AddSingleton<IRandomSource, SystemRandomSource>();
        }

        return new StarlingBuilder(services);
    }

    public static IStarlingBuilder AddModule<TModule>(this IStarlingBuilder builder)
        where TModule : IStarlingModule, new()
    {
        ArgumentNullException.ThrowIfNull(builder);
        new TModule().Configure(builder);
        return builder;
    }
}
