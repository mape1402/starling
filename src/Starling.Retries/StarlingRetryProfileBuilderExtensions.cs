using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Starling.DependencyInjection;
using Starling.Retries.Internal;

namespace Starling.Retries;

/// <summary>Configures durable retry processing for one Starling profile.</summary>
public static class StarlingRetryProfileBuilderExtensions
{
    public static IStarlingProfileBuilder<TProfile, TContext, TCandidate> EnableRetries<TProfile, TContext, TCandidate>(
        this IStarlingProfileBuilder<TProfile, TContext, TCandidate> builder,
        Action<IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate>> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);
        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(StarlingRetryBuilderExtensions.RetryRegistrationMarker)))
        {
            throw new InvalidOperationException("EnableRetries requires AddStarling().WithRetries(...) to be configured first.");
        }

        configure(new StarlingRetryProfileBuilder<TProfile, TContext, TCandidate>(builder.Services));

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(IStarlingRetryHandler<TProfile, TContext, TCandidate>)))
        {
            throw new InvalidOperationException($"EnableRetries requires {typeof(IStarlingRetryHandler<TProfile, TContext, TCandidate>).Name} to be registered first.");
        }

        builder.Services.TryAddScoped<IRetryPolicy<TProfile, TContext>, ExponentialBackoffRetryPolicy<TProfile, TContext>>();
        builder.Services.TryAddScoped<IStarlingRetryDispatcher<TProfile, TContext>, StarlingRetryDispatcher<TProfile, TContext>>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, StarlingRetryWorker<TProfile, TContext, TCandidate>>());
        return builder;
    }

}
