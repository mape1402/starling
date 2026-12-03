using Microsoft.Extensions.DependencyInjection;
using Starling.DependencyInjection.Internal;

namespace Starling.DependencyInjection;

/// <summary>Default implementation of the Starling registration builder.</summary>
public sealed class StarlingBuilder : IStarlingBuilder
{
    public StarlingBuilder(IServiceCollection services)
    {
        Services = services ?? throw new ArgumentNullException(nameof(services));
    }

    public IServiceCollection Services { get; }

    public IStarlingBuilder UseStateStore<TStateStore>()
        where TStateStore : class, ISelectionStateStore
    {
        RemoveAll(typeof(ISelectionStateStore));
        Services.AddSingleton<ISelectionStateStore, TStateStore>();
        return this;
    }

    public IStarlingProfileBuilder<TProfile, TContext, TCandidate> AddProfile<TProfile, TContext, TCandidate>()
    {
        Services.AddScoped<ProfileLoadBalancer<TProfile, TContext, TCandidate>>();
        Services.AddScoped<ILoadBalancer<TProfile, TContext, TCandidate>>(static provider => provider.GetRequiredService<ProfileLoadBalancer<TProfile, TContext, TCandidate>>());
        Services.AddScoped<IProfileSelectionExecutor<TProfile, TContext, TCandidate>>(static provider => provider.GetRequiredService<ProfileLoadBalancer<TProfile, TContext, TCandidate>>());
        Services.AddScoped<IProfileCandidateWeightResolver<TProfile, TContext, TCandidate>, BaseCandidateWeightResolver<TProfile, TContext, TCandidate>>();
        Services.AddScoped<IProfileCandidatePriorityResolver<TProfile, TContext, TCandidate>, BaseCandidatePriorityResolver<TProfile, TContext, TCandidate>>();
        Services.AddScoped<IProfileCandidateMetricsResolver<TProfile, TContext, TCandidate>, EmptyCandidateMetricsResolver<TProfile, TContext, TCandidate>>();
        Services.AddScoped<IProfileSelectionKeyResolver<TProfile, TContext, TCandidate>, CandidateSetScopeSelectionKeyResolver<TProfile, TContext, TCandidate>>();

        return new StarlingProfileBuilder<TProfile, TContext, TCandidate>(Services);
    }

    private void RemoveAll(Type serviceType)
    {
        for (var index = Services.Count - 1; index >= 0; index--)
        {
            if (Services[index].ServiceType == serviceType)
            {
                Services.RemoveAt(index);
            }
        }
    }
}
