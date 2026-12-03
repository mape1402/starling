namespace Starling.CrowCast;

/// <summary>Receives an advisory notification that one dynamic candidate set should be refreshed.</summary>
public interface IStarlingCandidateSetInvalidationHandler
{
    ValueTask HandleAsync(StarlingCandidateSetInvalidated invalidation, CancellationToken cancellationToken = default);
}
