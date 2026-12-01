namespace Starling.DependencyInjection;

/// <summary>Builds the candidate snapshot for one configured balancing profile.</summary>
public interface ICandidateResolver<TProfile, TContext, TCandidate>
{
    ValueTask<CandidateSet<TCandidate>> ResolveAsync(TContext context, CancellationToken cancellationToken = default);
}
