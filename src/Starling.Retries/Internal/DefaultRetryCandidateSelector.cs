using Starling.DependencyInjection;

namespace Starling.Retries.Internal;

internal sealed class DefaultRetryCandidateSelector<TProfile, TContext, TCandidate>(
    ILoadBalancer<TProfile, TContext, TCandidate> loadBalancer)
    : IRetryCandidateSelector<TProfile, TContext, TCandidate>
{
    public async ValueTask<RetryCandidateSelection<TCandidate>> SelectAsync(TContext context, CancellationToken cancellationToken = default) =>
        new(await loadBalancer.SelectAsync(context, cancellationToken).ConfigureAwait(false));
}
