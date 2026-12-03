using Starling.Retries.Internal;

namespace Starling.Retries.Tests;

public sealed class RetryModelsAndInfrastructureTests
{
    [Fact]
    public void Models_enforce_stable_retry_identity_and_meaningful_results()
    {
        Assert.Throws<ArgumentException>(() => new RetryWorkItem<string>(Guid.Empty, "key", "context", 0, DateTimeOffset.UtcNow, null));
        Assert.Throws<ArgumentException>(() => new RetryWorkItem<string>(Guid.NewGuid(), "", "context", 0, DateTimeOffset.UtcNow, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetryWorkItem<string>(Guid.NewGuid(), "key", "context", -1, DateTimeOffset.UtcNow, null));
        Assert.Throws<ArgumentException>(() => new RetryScheduleResult(Guid.Empty, true));
        Assert.Throws<ArgumentNullException>(() => new RetryClaim<string>(null!, "token", DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => new RetryClaim<string>(Work(), "", DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentNullException>(() => new RetryDeadLetter<string>(null!, "reason", DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => new RetryDeadLetter<string>(Work(), "", DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => new RetryFailure(RetryFailureKind.NoTarget, ""));
        Assert.Throws<ArgumentException>(() => RetryPolicyDecision.DeadLetter(""));
        Assert.Throws<ArgumentException>(() => RetryExecutionResult.Retryable(""));
        Assert.Throws<ArgumentException>(() => RetryExecutionResult.Terminal(""));
        Assert.Equal(RetryExecutionStatus.Succeeded, RetryExecutionResult.Succeeded().Status);
        Assert.Equal(RetryExecutionStatus.RetryableFailure, RetryExecutionResult.Retryable("temporary").Status);
        Assert.Equal(RetryExecutionStatus.TerminalFailure, RetryExecutionResult.Terminal("terminal").Status);
        Assert.Throws<ArgumentNullException>(() => new RetryExecutionContext<Profile, string, string>(null!, new Candidate<string>("a", "A"), null, default));
        Assert.Throws<ArgumentNullException>(() => new RetryExecutionContext<Profile, string, string>(Work(), null!, null, default));
        using var reservationLost = new CancellationTokenSource();
        var executionContext = new RetryExecutionContext<Profile, string, string>(Work(), new Candidate<string>("a", "A"), 12, reservationLost.Token);
        Assert.Equal("payload", executionContext.Context);
        Assert.Equal(12, executionContext.FencingToken);
        Assert.Equal(reservationLost.Token, executionContext.ReservationLostToken);
        var telemetry = new RetryTelemetry("profile", Guid.NewGuid(), 1, RetryTelemetryOutcome.Claimed, "reason", DateTimeOffset.UtcNow);
        Assert.Equal(RetryTelemetryOutcome.Claimed, telemetry.Outcome);
        Assert.Equal("profile", telemetry.ProfileId);
        Assert.NotEqual(Guid.Empty, telemetry.RetryId);
        Assert.Equal(1, telemetry.Attempt);
        Assert.Equal("reason", telemetry.Reason);
        Assert.NotEqual(default, telemetry.OccurredAt);
        var failure = new RetryFailure(RetryFailureKind.HandlerThrew, "failure");
        Assert.Equal(RetryFailureKind.HandlerThrew, failure.Kind);
        Assert.Equal("failure", failure.Reason);
        var deadLetter = new RetryDeadLetter<string>(Work(), "dead", DateTimeOffset.UtcNow);
        Assert.Equal("dead", deadLetter.Reason);
        Assert.NotEqual(default, deadLetter.FailedAt);
    }

    [Fact]
    public async Task Candidate_selection_accepts_no_target_and_disposes_a_real_reservation()
    {
        var noTarget = new RetryCandidateSelection<string>(SelectionResult<string>.NoTarget("test", "empty"));
        Assert.False(noTarget.HasTarget);
        await noTarget.DisposeAsync();

        var reservation = new DisposableReservation();
        var selected = new RetryCandidateSelection<string>(SelectionResult<string>.Selected(new Candidate<string>("a", "A"), "test"), reservation, 7);
        Assert.True(selected.HasTarget);
        Assert.Equal(7, selected.FencingToken);
        await selected.DisposeAsync();
        Assert.True(reservation.Disposed);

        Assert.Throws<ArgumentException>(() => new RetryCandidateSelection<string>(SelectionResult<string>.NoTarget("test", "empty"), reservation));
        Assert.Throws<ArgumentException>(() => new RetryCandidateSelection<string>(SelectionResult<string>.Selected(new Candidate<string>("a", "A"), "test"), null, 7));
        Assert.Throws<ArgumentNullException>(() => new RetryCandidateSelection<string>(null!));
    }

    [Fact]
    public async Task Wake_signal_returns_for_a_pulse_or_timeout()
    {
        using var signal = new RetryWakeSignal();
        signal.Pulse();
        await signal.WaitAsync(TimeSpan.FromSeconds(1));
        await signal.WaitAsync(TimeSpan.FromMilliseconds(1));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await signal.WaitAsync(TimeSpan.FromSeconds(1), cancellation.Token));
    }

    [Fact]
    public async Task Wake_signal_coalesces_concurrent_pulses_without_overflowing()
    {
        using var signal = new RetryWakeSignal();
        await Task.WhenAll(Enumerable.Range(0, 64).Select(_ => Task.Run(signal.Pulse)));

        await signal.WaitAsync(TimeSpan.FromSeconds(1));
        await signal.WaitAsync(TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public void Exponential_policy_reschedules_with_jitter_then_dead_letters()
    {
        var policy = new ExponentialBackoffRetryPolicy<Profile, string>(new FixedRandom());
        var rescheduled = policy.Decide(Work(attempt: 1), new RetryFailure(RetryFailureKind.NoTarget, "none"), DateTimeOffset.UnixEpoch);
        var deadLettered = policy.Decide(Work(attempt: 5), new RetryFailure(RetryFailureKind.NoTarget, "none"), DateTimeOffset.UnixEpoch);

        Assert.Equal(DateTimeOffset.UnixEpoch.AddSeconds(2), Assert.IsType<RetryRescheduleDecision>(rescheduled).AvailableAt);
        Assert.Contains("limit", Assert.IsType<RetryDeadLetterDecision>(deadLettered).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Worker_options_reject_non_positive_values()
    {
        var claimDuration = new RetryWorkerOptions { ClaimLeaseDuration = TimeSpan.Zero };
        var idleDelay = new RetryWorkerOptions { IdleDelay = TimeSpan.Zero };

        Assert.Throws<InvalidOperationException>(claimDuration.Validate);
        Assert.Throws<InvalidOperationException>(idleDelay.Validate);
    }

    [Fact]
    public async Task Telemetry_publisher_handles_empty_and_faulting_sinks_without_affecting_the_caller()
    {
        var empty = new RetryTelemetryPublisher([], TimeProvider.System);
        await empty.PublishAsync("profile", Guid.NewGuid(), 0, RetryTelemetryOutcome.Claimed, null, CancellationToken.None);

        var publisher = new RetryTelemetryPublisher([new ThrowingSink(), new RecordingSink()], TimeProvider.System);
        await publisher.PublishAsync("profile", Guid.NewGuid(), 1, RetryTelemetryOutcome.Succeeded, "done", CancellationToken.None);
        Assert.True(RecordingSink.WasCalled);
    }

    [Fact]
    public void Json_payload_serializer_round_trips_and_rejects_invalid_data()
    {
        var serializer = new SystemTextJsonRetryPayloadSerializer<Profile, Payload>();
        Assert.Equal(new Payload("T-1"), serializer.Deserialize(serializer.Serialize(new Payload("T-1"))));
        Assert.Throws<ArgumentNullException>(() => serializer.Deserialize(null!));
        Assert.ThrowsAny<Exception>(() => serializer.Deserialize("null"));
    }

    private static RetryWorkItem<string> Work(int attempt = 0) => new(Guid.NewGuid(), "key", "payload", attempt, DateTimeOffset.UtcNow, null);

    private sealed class Profile;

    private sealed record Payload(string Id);

    private sealed class FixedRandom : IRandomSource
    {
        public int NextInt32(int maxExclusive) => 0;

        public long NextInt64(long maxExclusive) => 0;
    }

    private sealed class DisposableReservation : IAsyncDisposable
    {
        public bool Disposed { get; private set; }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ThrowingSink : IStarlingRetryTelemetrySink
    {
        public ValueTask TrackAsync(RetryTelemetry telemetry, CancellationToken cancellationToken = default) =>
            ValueTask.FromException(new InvalidOperationException("telemetry unavailable"));
    }

    private sealed class RecordingSink : IStarlingRetryTelemetrySink
    {
        public static bool WasCalled { get; private set; }

        public ValueTask TrackAsync(RetryTelemetry telemetry, CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            return ValueTask.CompletedTask;
        }
    }
}
