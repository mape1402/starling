using Starling.Strategies;

namespace Starling.Tests;

public sealed class StatefulStrategyValidationTests
{
    [Fact]
    public void Round_robin_rejects_a_null_state_store()
    {
        Assert.Throws<ArgumentNullException>(() => new RoundRobinStrategy<string, string>(null!));
    }

    [Fact]
    public void Weighted_round_robin_rejects_a_null_state_store()
    {
        Assert.Throws<ArgumentNullException>(() => new SmoothWeightedRoundRobinStrategy<string, string>(null!));
    }

    [Fact]
    public async Task Round_robin_throws_when_compare_and_set_never_succeeds()
    {
        var pipeline = new SelectionPipeline<string, string>(new RoundRobinStrategy<string, string>(new RejectingStateStore()));

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await pipeline.SelectAsync(CreateRequest()));
    }

    [Fact]
    public async Task Weighted_round_robin_throws_when_compare_and_set_never_succeeds()
    {
        var pipeline = new SelectionPipeline<string, string>(new SmoothWeightedRoundRobinStrategy<string, string>(new RejectingStateStore()));

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await pipeline.SelectAsync(CreateRequest()));
    }

    private static SelectionRequest<string, string> CreateRequest()
    {
        return new SelectionRequest<string, string>(
            "tests.retry",
            "context",
            new CandidateSet<string>("scope", [new Candidate<string>("worker-a", "worker-a")]));
    }

    private sealed class RejectingStateStore : ISelectionStateStore
    {
        public ValueTask<VersionedSelectionState<TState>?> GetAsync<TState>(SelectionStateKey key, CancellationToken cancellationToken = default)
            where TState : class => ValueTask.FromResult<VersionedSelectionState<TState>?>(null);

        public ValueTask<bool> TrySetAsync<TState>(SelectionStateKey key, long? expectedVersion, TState value, CancellationToken cancellationToken = default)
            where TState : class => ValueTask.FromResult(false);
    }
}
