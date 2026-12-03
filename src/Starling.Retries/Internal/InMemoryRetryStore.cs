namespace Starling.Retries.Internal;

internal sealed class InMemoryRetryStore<TProfile, TContext> : IStarlingRetryStore<TProfile, TContext>
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, RetryWorkItem<TContext>> _pending = [];
    private readonly Dictionary<Guid, RetryClaim<TContext>> _claims = [];
    private readonly Dictionary<Guid, RetryDeadLetter<TContext>> _deadLetters = [];
    private readonly Dictionary<string, Guid> _idempotency = new(StringComparer.Ordinal);

    public ValueTask<RetryScheduleResult> ScheduleAsync(RetryWorkItem<TContext> work, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (_idempotency.TryGetValue(work.IdempotencyKey, out var existing))
            {
                return ValueTask.FromResult(new RetryScheduleResult(existing, false));
            }

            _pending.Add(work.Id, work);
            _idempotency.Add(work.IdempotencyKey, work.Id);
            return ValueTask.FromResult(new RetryScheduleResult(work.Id, true));
        }
    }

    public ValueTask<RetryClaim<TContext>?> TryClaimDueAsync(string workerId, DateTimeOffset now, TimeSpan leaseDuration, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workerId);
        cancellationToken.ThrowIfCancellationRequested();

        if (leaseDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(leaseDuration), leaseDuration, "Lease duration must be positive.");
        }

        lock (_gate)
        {
            foreach (var expired in _claims.Values.Where(claim => claim.LeaseExpiresAt <= now).ToArray())
            {
                _claims.Remove(expired.Work.Id);
                _pending[expired.Work.Id] = expired.Work with { AvailableAt = now };
            }

            var work = _pending.Values
                .Where(item => item.AvailableAt <= now)
                .OrderBy(item => item.AvailableAt)
                .ThenBy(item => item.Id)
                .FirstOrDefault();
            if (work is null)
            {
                return ValueTask.FromResult<RetryClaim<TContext>?>(null);
            }

            _pending.Remove(work.Id);
            var claim = new RetryClaim<TContext>(work, Guid.NewGuid().ToString("N"), now + leaseDuration);
            _claims.Add(work.Id, claim);
            return ValueTask.FromResult<RetryClaim<TContext>?>(claim);
        }
    }

    public ValueTask CompleteAsync(RetryClaim<TContext> claim, CancellationToken cancellationToken = default)
    {
        ValidateClaimArguments(claim, cancellationToken);
        lock (_gate)
        {
            EnsureCurrentClaimLocked(claim);
            _claims.Remove(claim.Work.Id);
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask RescheduleAsync(RetryClaim<TContext> claim, RetryWorkItem<TContext> next, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(next);
        if (claim.Work.Id != next.Id || !string.Equals(claim.Work.IdempotencyKey, next.IdempotencyKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("Rescheduled work must preserve retry identity.", nameof(next));
        }

        ValidateClaimArguments(claim, cancellationToken);
        lock (_gate)
        {
            EnsureCurrentClaimLocked(claim);
            _claims.Remove(claim.Work.Id);
            _pending.Add(next.Id, next);
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask DeadLetterAsync(RetryClaim<TContext> claim, RetryDeadLetter<TContext> deadLetter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(deadLetter);
        if (claim.Work.Id != deadLetter.Work.Id)
        {
            throw new ArgumentException("Dead-lettered work must preserve retry identity.", nameof(deadLetter));
        }

        ValidateClaimArguments(claim, cancellationToken);
        lock (_gate)
        {
            EnsureCurrentClaimLocked(claim);
            _claims.Remove(claim.Work.Id);
            _deadLetters.Add(claim.Work.Id, deadLetter);
        }

        return ValueTask.CompletedTask;
    }

    private static void ValidateClaimArguments(RetryClaim<TContext> claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private void EnsureCurrentClaimLocked(RetryClaim<TContext> claim)
    {
        if (!_claims.TryGetValue(claim.Work.Id, out var current) || !string.Equals(current.Token, claim.Token, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Retry '{claim.Work.Id}' is no longer claimed by this worker.");
        }
    }
}
