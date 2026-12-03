using Microsoft.Extensions.DependencyInjection;

namespace Starling.Retries;

/// <summary>Configures retry execution for one already-registered Starling profile.</summary>
public interface IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate>
{
    IServiceCollection Services { get; }

    IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate> UseHandler<THandler>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where THandler : class, IStarlingRetryHandler<TProfile, TContext, TCandidate>;

    IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate> UsePolicy<TPolicy>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TPolicy : class, IRetryPolicy<TProfile, TContext>;

    IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate> UsePayloadSerializer<TSerializer>(ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TSerializer : class, IRetryPayloadSerializer<TProfile, TContext>;
}
