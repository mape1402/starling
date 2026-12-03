namespace Starling.PangoLease;

/// <summary>Selects a candidate and acquires a distributed PangoLease capacity claim for it.</summary>
public interface IPangoLeaseLoadBalancer<TProfile, TContext, TCandidate>
{
    ValueTask<PangoLeaseSelection<TCandidate>> ReserveAsync(
        TContext context,
        CancellationToken cancellationToken = default);
}
