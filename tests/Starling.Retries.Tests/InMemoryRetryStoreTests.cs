using Starling.Retries.Internal;

namespace Starling.Retries.Tests;

public sealed class InMemoryRetryStoreTests
{
    [Fact]
    public async Task Store_deduplicates_schedules_claims_due_work_and_completes_it()
    {
        var store = new InMemoryRetryStore<Profile, string>();
        var work = CreateWork("one");

        var scheduled = await store.ScheduleAsync(work);
        var duplicate = await store.ScheduleAsync(CreateWork("one"));
        var claim = await store.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1));

        Assert.True(scheduled.IsNew);
        Assert.False(duplicate.IsNew);
        Assert.Equal(scheduled.RetryId, duplicate.RetryId);
        Assert.NotNull(claim);
        await store.CompleteAsync(claim!);
        Assert.Null(await store.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task Store_recovers_expired_claims_and_reschedules_with_the_same_identity()
    {
        var store = new InMemoryRetryStore<Profile, string>();
        var work = CreateWork("two");
        await store.ScheduleAsync(work);
        var first = await store.TryClaimDueAsync("worker-a", DateTimeOffset.UtcNow, TimeSpan.FromMilliseconds(1));
        Assert.NotNull(first);

        var second = await store.TryClaimDueAsync("worker-b", DateTimeOffset.UtcNow.AddSeconds(1), TimeSpan.FromSeconds(1));
        Assert.NotNull(second);
        Assert.Equal(work.Id, second!.Work.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.CompleteAsync(first!));

        var next = second.Work with { Attempt = 2, AvailableAt = DateTimeOffset.UtcNow.AddSeconds(1), LastFailure = "no target" };
        await store.RescheduleAsync(second, next);
        Assert.Null(await store.TryClaimDueAsync("worker-c", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1)));
        var resumed = await store.TryClaimDueAsync("worker-c", next.AvailableAt, TimeSpan.FromSeconds(1));
        Assert.Equal(2, resumed!.Work.Attempt);
    }

    [Fact]
    public async Task Store_validates_claim_transitions_and_dead_letters_current_work()
    {
        var store = new InMemoryRetryStore<Profile, string>();
        var work = CreateWork("three");
        await store.ScheduleAsync(work);
        var claim = (await store.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1)))!;
        var replacement = claim.Work with { IdempotencyKey = "other" };
        var otherId = claim.Work with { Id = Guid.NewGuid() };

        await Assert.ThrowsAsync<ArgumentException>(async () => await store.RescheduleAsync(claim, replacement));
        await Assert.ThrowsAsync<ArgumentException>(async () => await store.RescheduleAsync(claim, otherId));
        await Assert.ThrowsAsync<ArgumentException>(async () => await store.DeadLetterAsync(claim, new RetryDeadLetter<string>(CreateWork("other"), "terminal", DateTimeOffset.UtcNow)));
        await store.DeadLetterAsync(claim, new RetryDeadLetter<string>(claim.Work, "terminal", DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.CompleteAsync(claim));
    }

    [Fact]
    public async Task Store_rejects_invalid_arguments_and_cancellation()
    {
        var store = new InMemoryRetryStore<Profile, string>();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var work = CreateWork("four");

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.ScheduleAsync(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.RescheduleAsync(null!, work));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.DeadLetterAsync(null!, new RetryDeadLetter<string>(work, "terminal", DateTimeOffset.UtcNow)));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await store.ScheduleAsync(work, cancellation.Token));
        await Assert.ThrowsAsync<ArgumentException>(async () => await store.TryClaimDueAsync("", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await store.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.Zero));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await store.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1), cancellation.Token));
    }

    private static RetryWorkItem<string> CreateWork(string idempotencyKey) =>
        new(Guid.NewGuid(), idempotencyKey, "payload", 0, DateTimeOffset.UtcNow, null);

    private sealed class Profile;
}
