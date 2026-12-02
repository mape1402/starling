namespace Starling;

/// <summary>Provides a strategy with the evaluated snapshot it may select from.</summary>
public sealed class SelectionContext<TContext, TCandidate>
{
    internal SelectionContext(SelectionRequest<TContext, TCandidate> request, IReadOnlyList<EvaluatedCandidate<TCandidate>> candidates, string snapshotId)
    {
        Request = request;
        Candidates = candidates;
        SnapshotId = snapshotId;
    }

    public SelectionRequest<TContext, TCandidate> Request { get; }

    public IReadOnlyList<EvaluatedCandidate<TCandidate>> Candidates { get; }

    /// <summary>Gets the stable workload key used by affinity-based strategies.</summary>
    public string SelectionKey => Request.SelectionKey;

    /// <summary>Gets the deterministic identifier for the candidate membership snapshot.</summary>
    public string SnapshotId { get; }
}
