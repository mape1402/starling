namespace Starling.CrowCast.Internal;

internal sealed class CrowCastCandidateSetInvalidationPublisher(global::CrowCast.ICrowCast crowCast)
    : IStarlingCandidateSetInvalidationPublisher
{
    public ValueTask PublishAsync(StarlingCandidateSetInvalidated invalidation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invalidation);
        return crowCast.PublishToAllAsync(invalidation, cancellationToken);
    }
}
