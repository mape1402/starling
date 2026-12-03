namespace Starling.Retries;

/// <summary>Provides an application retry handler with durable work and the selected candidate.</summary>
public sealed class RetryExecutionContext<TProfile, TContext, TCandidate>
{
    public RetryExecutionContext(
        RetryWorkItem<TContext> work,
        Candidate<TCandidate> target,
        long? fencingToken,
        CancellationToken reservationLostToken)
    {
        Work = work ?? throw new ArgumentNullException(nameof(work));
        Target = target ?? throw new ArgumentNullException(nameof(target));
        FencingToken = fencingToken;
        ReservationLostToken = reservationLostToken;
    }

    public RetryWorkItem<TContext> Work { get; }

    public TContext Context => Work.Context;

    public Candidate<TCandidate> Target { get; }

    public long? FencingToken { get; }

    public CancellationToken ReservationLostToken { get; }
}
