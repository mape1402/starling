using Microsoft.Extensions.DependencyInjection;
using Starling.DependencyInjection.Internal;

namespace Starling.DependencyInjection;

/// <summary>Default implementation of a strongly typed profile builder.</summary>
public sealed class StarlingProfileBuilder<TProfile, TContext, TCandidate> : IStarlingProfileBuilder<TProfile, TContext, TCandidate>
{
    private readonly IServiceCollection _services;

    internal StarlingProfileBuilder(IServiceCollection services)
    {
        _services = services;
    }

    public IServiceCollection Services => _services;

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseCandidateResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, ICandidateResolver<TProfile, TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(ICandidateResolver<TProfile, TContext, TCandidate>), typeof(TResolver), lifetime));
        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> AddEligibilityResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileCandidateEligibility<TProfile, TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(IProfileCandidateEligibility<TProfile, TContext, TCandidate>), typeof(TResolver), lifetime));
        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseWeightResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileCandidateWeightResolver<TProfile, TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(IProfileCandidateWeightResolver<TProfile, TContext, TCandidate>), typeof(TResolver), lifetime));
        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> UsePriorityResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileCandidatePriorityResolver<TProfile, TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(IProfileCandidatePriorityResolver<TProfile, TContext, TCandidate>), typeof(TResolver), lifetime));
        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseMetricsResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileCandidateMetricsResolver<TProfile, TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(IProfileCandidateMetricsResolver<TProfile, TContext, TCandidate>), typeof(TResolver), lifetime));
        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseSelectionKeyResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileSelectionKeyResolver<TProfile, TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(IProfileSelectionKeyResolver<TProfile, TContext, TCandidate>), typeof(TResolver), lifetime));
        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> AddTelemetrySink<TSink>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TSink : class, IProfileSelectionTelemetrySink<TProfile, TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(IProfileSelectionTelemetrySink<TProfile, TContext, TCandidate>), typeof(TSink), lifetime));
        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseStrategy<TStrategy>(ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TStrategy : class, ISelectionStrategy<TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(TStrategy), typeof(TStrategy), lifetime));
        _services.Add(new ServiceDescriptor(
            typeof(ISelectionStrategyResolver<TProfile, TContext, TCandidate>),
            provider => new StaticSelectionStrategyResolver<TProfile, TContext, TCandidate>(provider.GetRequiredService<TStrategy>()),
            lifetime));

        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseStrategyResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, ISelectionStrategyResolver<TProfile, TContext, TCandidate>
    {
        _services.Add(new ServiceDescriptor(typeof(ISelectionStrategyResolver<TProfile, TContext, TCandidate>), typeof(TResolver), lifetime));
        return this;
    }
}
