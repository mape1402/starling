namespace Starling.DependencyInjection;

/// <summary>Resolves all configured collaborators and selects a destination for one workload.</summary>
public interface ILoadBalancer<TProfile, TContext, TCandidate>
{
    ValueTask<SelectionResult<TCandidate>> SelectAsync(TContext context, CancellationToken cancellationToken = default);
}
