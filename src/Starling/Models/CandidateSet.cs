namespace Starling;

/// <summary>Groups candidates that share an independent selection state.</summary>
public sealed class CandidateSet<TCandidate>
{
    public CandidateSet(string scope, IEnumerable<Candidate<TCandidate>> candidates)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        ArgumentNullException.ThrowIfNull(candidates);

        Scope = scope;
        Candidates = Array.AsReadOnly(candidates.ToArray());
    }

    /// <summary>Gets the application-defined state partition, such as <c>team:42</c>.</summary>
    public string Scope { get; }

    /// <summary>Gets the immutable candidate snapshot.</summary>
    public IReadOnlyList<Candidate<TCandidate>> Candidates { get; }
}
