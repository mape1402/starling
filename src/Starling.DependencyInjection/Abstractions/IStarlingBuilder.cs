using Microsoft.Extensions.DependencyInjection;

namespace Starling.DependencyInjection;

/// <summary>Configures Starling's DI integration.</summary>
public interface IStarlingBuilder
{
    IServiceCollection Services { get; }

    IStarlingBuilder UseStateStore<TStateStore>()
        where TStateStore : class, ISelectionStateStore;

    IStarlingProfileBuilder<TProfile, TContext, TCandidate> AddProfile<TProfile, TContext, TCandidate>();
}
