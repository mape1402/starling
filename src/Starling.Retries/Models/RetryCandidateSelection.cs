namespace Starling.Retries;

/// <summary>Selection result and optional reservation that must remain held during retry execution.</summary>
public sealed class RetryCandidateSelection<TCandidate> : IAsyncDisposable
{
    private readonly IAsyncDisposable? _reservation;

    public RetryCandidateSelection(
        SelectionResult<TCandidate> result,
        IAsyncDisposable? reservation = null,
        long? fencingToken = null,
        CancellationToken lostToken = default)
    {
        Result = result ?? throw new ArgumentNullException(nameof(result));

        if (!result.HasTarget && (reservation is not null || fencingToken is not null))
        {
            throw new ArgumentException("A reservation or fencing token requires a selected candidate.", nameof(result));
        }

        if (fencingToken is not null && reservation is null)
        {
            throw new ArgumentException("A fencing token requires a reservation.", nameof(fencingToken));
        }

        _reservation = reservation;
        FencingToken = fencingToken;
        LostToken = lostToken;
    }

    public SelectionResult<TCandidate> Result { get; }

    public bool HasTarget => Result.HasTarget;

    public Candidate<TCandidate>? Target => Result.Target;

    public long? FencingToken { get; }

    public CancellationToken LostToken { get; }

    public ValueTask DisposeAsync() => _reservation?.DisposeAsync() ?? ValueTask.CompletedTask;
}
