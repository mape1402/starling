using Starling.DependencyInjection;

namespace Starling.PangoLease.Internal;

internal sealed class PangoLeaseLoadBalancer<TProfile, TContext, TCandidate>(
    IProfileSelectionExecutor<TProfile, TContext, TCandidate> selectionExecutor,
    IPangoLeaseCandidateReservationResolver<TProfile, TContext, TCandidate> reservationResolver,
    global::PangoLease.IPangoLeaseProvider leaseProvider)
    : IPangoLeaseLoadBalancer<TProfile, TContext, TCandidate>
{
    public async ValueTask<PangoLeaseSelection<TCandidate>> ReserveAsync(
        TContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(selectionExecutor);
        ArgumentNullException.ThrowIfNull(reservationResolver);
        ArgumentNullException.ThrowIfNull(leaseProvider);

        var excludedCandidateIds = new HashSet<string>(StringComparer.Ordinal);

        while (true)
        {
            var selection = await selectionExecutor.SelectWithExclusionsAsync(context, excludedCandidateIds, cancellationToken).ConfigureAwait(false);
            if (!selection.Result.HasTarget)
            {
                return PangoLeaseSelection<TCandidate>.NoTarget(selection.Result);
            }

            var candidate = selection.Result.Target!;
            var reservation = reservationResolver.Resolve(context, selection.Scope, candidate)
                ?? throw new InvalidOperationException($"The PangoLease reservation resolver for profile '{typeof(TProfile).FullName}' returned null.");

            for (var slot = 0; slot < reservation.Capacity; slot++)
            {
                var lease = await leaseProvider.TryAcquireAsync($"{reservation.Resource}:slot:{slot}", cancellationToken: cancellationToken).ConfigureAwait(false);
                if (lease is not null)
                {
                    return PangoLeaseSelection<TCandidate>.Reserved(selection.Result, lease);
                }
            }

            excludedCandidateIds.Add(candidate.Id);
        }
    }
}
