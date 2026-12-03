using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Starling.Retries.Internal;

internal sealed class StarlingRetryProfileBuilder<TProfile, TContext, TCandidate>(IServiceCollection services)
    : IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate>
{
    public IServiceCollection Services { get; } = services ?? throw new ArgumentNullException(nameof(services));

    public IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate> UseHandler<THandler>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where THandler : class, IStarlingRetryHandler<TProfile, TContext, TCandidate>
    {
        Services.RemoveAll<IStarlingRetryHandler<TProfile, TContext, TCandidate>>();
        Services.Add(new ServiceDescriptor(typeof(IStarlingRetryHandler<TProfile, TContext, TCandidate>), typeof(THandler), lifetime));
        return this;
    }

    public IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate> UsePolicy<TPolicy>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TPolicy : class, IRetryPolicy<TProfile, TContext>
    {
        Services.RemoveAll<IRetryPolicy<TProfile, TContext>>();
        Services.Add(new ServiceDescriptor(typeof(IRetryPolicy<TProfile, TContext>), typeof(TPolicy), lifetime));
        return this;
    }

    public IStarlingRetryProfileBuilder<TProfile, TContext, TCandidate> UsePayloadSerializer<TSerializer>(ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TSerializer : class, IRetryPayloadSerializer<TProfile, TContext>
    {
        Services.RemoveAll<IRetryPayloadSerializer<TProfile, TContext>>();
        Services.Add(new ServiceDescriptor(typeof(IRetryPayloadSerializer<TProfile, TContext>), typeof(TSerializer), lifetime));
        return this;
    }
}
