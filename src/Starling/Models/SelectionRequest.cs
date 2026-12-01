namespace Starling;

/// <summary>Contains the workload context and candidate snapshot for a selection.</summary>
public sealed class SelectionRequest<TContext, TCandidate>
{
    public SelectionRequest(string profileId, TContext context, CandidateSet<TCandidate> candidateSet)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        ArgumentNullException.ThrowIfNull(candidateSet);

        ProfileId = profileId;
        Context = context;
        CandidateSet = candidateSet;
    }

    /// <summary>Gets the logical operation profile that owns this selection.</summary>
    public string ProfileId { get; }

    /// <summary>Gets the application-owned workload context.</summary>
    public TContext Context { get; }

    /// <summary>Gets the candidates available for this selection.</summary>
    public CandidateSet<TCandidate> CandidateSet { get; }
}
