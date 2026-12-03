namespace Starling.Retries;

/// <summary>Adapts a PangoLease Starling reservation into a retry execution reservation.</summary>
public sealed class PangoLeaseRetryCandidateSelector<TProfile, TContext, TCandidate>(
    Starling.PangoLease.IPangoLeaseLoadBalancer<TProfile, TContext, TCandidate> loadBalancer)
    : IRetryCandidateSelector<TProfile, TContext, TCandidate>
{
    public async ValueTask<RetryCandidateSelection<TCandidate>> SelectAsync(TContext context, CancellationToken cancellationToken = default)
    {
        var selection = await loadBalancer.ReserveAsync(context, cancellationToken).ConfigureAwait(false);
        if (!selection.HasTarget)
        {
            await selection.DisposeAsync().ConfigureAwait(false);
            return new RetryCandidateSelection<TCandidate>(selection.Result);
        }

        return new RetryCandidateSelection<TCandidate>(selection.Result, selection, selection.FencingToken, selection.LostToken);
    }
}
