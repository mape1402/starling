using Starling.Strategies;

namespace Starling.Tests;

public sealed class SelectionTelemetryTests
{
    [Fact]
    public async Task Telemetry_captures_a_successful_selection_snapshot()
    {
        var sink = new RecordingSink();
        var request = CreateRequest();
        var pipeline = new SelectionPipeline<string, string>(
            new RoundRobinStrategy<string, string>(new InMemorySelectionStateStore()),
            telemetrySinks: [sink],
            timeProvider: TimeProvider.System);

        var result = await pipeline.SelectAsync(request);

        var telemetry = Assert.Single(sink.Events);
        Assert.Equal(SelectionTelemetryOutcome.Selected, telemetry.Outcome);
        Assert.Same(request, telemetry.Request);
        Assert.Same(result, telemetry.Result);
        Assert.Null(telemetry.Exception);
        Assert.Equal("round-robin", telemetry.Strategy);
        Assert.Equal("tests.telemetry", telemetry.ProfileId);
        Assert.Equal("workers", telemetry.Scope);
        Assert.Equal(2, telemetry.CandidateCount);
        Assert.Equal(2, telemetry.EligibleCandidates.Count);
        Assert.Equal(2, telemetry.EligibleCandidateCount);
        Assert.NotNull(telemetry.SnapshotId);
        Assert.Equal(result.Target!.Id, telemetry.SelectedCandidateId);
        Assert.True(telemetry.CompletedAt <= DateTimeOffset.UtcNow);
        Assert.True(telemetry.Duration >= TimeSpan.Zero);
    }

    [Fact]
    public async Task Telemetry_captures_a_controlled_no_target_outcome()
    {
        var sink = new RecordingSink();
        var pipeline = new SelectionPipeline<string, string>(
            new RoundRobinStrategy<string, string>(new InMemorySelectionStateStore()),
            [new RejectAllEligibility()],
            telemetrySinks: [sink]);

        var result = await pipeline.SelectAsync(CreateRequest());

        var telemetry = Assert.Single(sink.Events);
        Assert.False(result.HasTarget);
        Assert.Equal(SelectionTelemetryOutcome.NoTarget, telemetry.Outcome);
        Assert.Same(result, telemetry.Result);
        Assert.Empty(telemetry.EligibleCandidates);
        Assert.Equal(0, telemetry.EligibleCandidateCount);
        Assert.Null(telemetry.SnapshotId);
        Assert.Null(telemetry.SelectedCandidateId);
    }

    [Fact]
    public async Task Telemetry_captures_a_no_target_result_returned_by_a_strategy()
    {
        var sink = new RecordingSink();
        var pipeline = new SelectionPipeline<string, string>(new NoTargetStrategy(), telemetrySinks: [sink]);

        await pipeline.SelectAsync(CreateRequest());

        var telemetry = Assert.Single(sink.Events);
        Assert.Equal(SelectionTelemetryOutcome.NoTarget, telemetry.Outcome);
        Assert.NotEmpty(telemetry.EligibleCandidates);
        Assert.NotNull(telemetry.SnapshotId);
    }

    [Fact]
    public async Task Telemetry_captures_a_fault_without_replacing_the_original_exception()
    {
        var sink = new RecordingSink();
        var pipeline = new SelectionPipeline<string, string>(new ThrowingStrategy(), telemetrySinks: [sink]);

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await pipeline.SelectAsync(CreateRequest()));

        var telemetry = Assert.Single(sink.Events);
        Assert.Equal(SelectionTelemetryOutcome.Faulted, telemetry.Outcome);
        Assert.Null(telemetry.Result);
        Assert.IsType<InvalidOperationException>(telemetry.Exception);
        Assert.Equal(2, telemetry.EligibleCandidates.Count);
    }

    [Fact]
    public async Task Telemetry_captures_a_cancelled_attempt()
    {
        var sink = new RecordingSink();
        var pipeline = new SelectionPipeline<string, string>(new NoTargetStrategy(), telemetrySinks: [sink]);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pipeline.SelectAsync(CreateRequest(), cancellationSource.Token));

        var telemetry = Assert.Single(sink.Events);
        Assert.Equal(SelectionTelemetryOutcome.Cancelled, telemetry.Outcome);
        Assert.IsAssignableFrom<OperationCanceledException>(telemetry.Exception);
    }

    [Fact]
    public async Task A_failing_telemetry_sink_cannot_change_a_selection()
    {
        var pipeline = new SelectionPipeline<string, string>(
            new RoundRobinStrategy<string, string>(new InMemorySelectionStateStore()),
            telemetrySinks: [new ThrowingSink()]);

        var result = await pipeline.SelectAsync(CreateRequest());

        Assert.True(result.HasTarget);
    }

    private static SelectionRequest<string, string> CreateRequest() =>
        new("tests.telemetry", "context", new CandidateSet<string>("workers", [new Candidate<string>("alpha", "alpha"), new Candidate<string>("bravo", "bravo")]));

    private sealed class RejectAllEligibility : ICandidateEligibility<string, string>
    {
        public bool IsEligible(string context, Candidate<string> candidate) => false;
    }

    private sealed class NoTargetStrategy : ISelectionStrategy<string, string>
    {
        public string Name => "no-target";

        public ValueTask<SelectionResult<string>> SelectAsync(SelectionContext<string, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(SelectionResult<string>.NoTarget(Name, "No route."));
    }

    private sealed class ThrowingStrategy : ISelectionStrategy<string, string>
    {
        public string Name => "throwing";

        public ValueTask<SelectionResult<string>> SelectAsync(SelectionContext<string, string> context, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The strategy failed.");
    }

    private sealed class RecordingSink : ISelectionTelemetrySink<string, string>
    {
        public List<SelectionTelemetry<string, string>> Events { get; } = [];

        public ValueTask TrackAsync(SelectionTelemetry<string, string> telemetry, CancellationToken cancellationToken = default)
        {
            Events.Add(telemetry);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ThrowingSink : ISelectionTelemetrySink<string, string>
    {
        public ValueTask TrackAsync(SelectionTelemetry<string, string> telemetry, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Telemetry is unavailable.");
    }
}
