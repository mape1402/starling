using Microsoft.Extensions.DependencyInjection;

namespace Starling.DependencyInjection;

/// <summary>Configures one strongly typed balancing operation.</summary>
public interface IStarlingProfileBuilder<TProfile, TContext, TCandidate>
{
    IServiceCollection Services { get; }

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseCandidateResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, ICandidateResolver<TProfile, TContext, TCandidate>;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> AddEligibilityResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileCandidateEligibility<TProfile, TContext, TCandidate>;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseWeightResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileCandidateWeightResolver<TProfile, TContext, TCandidate>;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> UsePriorityResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileCandidatePriorityResolver<TProfile, TContext, TCandidate>;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseMetricsResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileCandidateMetricsResolver<TProfile, TContext, TCandidate>;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseSelectionKeyResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, IProfileSelectionKeyResolver<TProfile, TContext, TCandidate>;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> AddTelemetrySink<TSink>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TSink : class, IProfileSelectionTelemetrySink<TProfile, TContext, TCandidate>;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseStrategy<TStrategy>(ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TStrategy : class, ISelectionStrategy<TContext, TCandidate>;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> UseStrategyResolver<TResolver>(ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, ISelectionStrategyResolver<TProfile, TContext, TCandidate>;
}
