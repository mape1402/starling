namespace Starling.PangoLease;

/// <summary>Represents a selected candidate and, when successful, the capacity lease that protects its work.</summary>
public sealed class PangoLeaseSelection<TCandidate> : IAsyncDisposable
{
    private readonly global::PangoLease.IPangoLease? _lease;

    private PangoLeaseSelection(SelectionResult<TCandidate> result, global::PangoLease.IPangoLease? lease)
    {
        Result = result;
        _lease = lease;
    }

    public SelectionResult<TCandidate> Result { get; }

    public bool HasTarget => Result.HasTarget && _lease is not null;

    public Candidate<TCandidate>? Target => Result.Target;

    public global::PangoLease.IPangoLease? Lease => _lease;

    public long? FencingToken => _lease?.FencingToken;

    public CancellationToken LostToken => _lease?.LostToken ?? CancellationToken.None;

    public static PangoLeaseSelection<TCandidate> Reserved(SelectionResult<TCandidate> result, global::PangoLease.IPangoLease lease)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(lease);

        if (!result.HasTarget)
        {
            throw new ArgumentException("A lease can only protect a selected candidate.", nameof(result));
        }

        return new PangoLeaseSelection<TCandidate>(result, lease);
    }

    public static PangoLeaseSelection<TCandidate> NoTarget(SelectionResult<TCandidate> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.HasTarget)
        {
            throw new ArgumentException("A no-target reservation cannot contain a selected candidate.", nameof(result));
        }

        return new PangoLeaseSelection<TCandidate>(result, null);
    }

    public ValueTask DisposeAsync() => _lease?.DisposeAsync() ?? ValueTask.CompletedTask;
}
