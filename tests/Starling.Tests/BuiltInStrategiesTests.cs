using Starling.Internal;
using Starling.Strategies;

namespace Starling.Tests;

public sealed class BuiltInStrategiesTests
{
    [Fact]
    public async Task Random_selects_the_index_supplied_by_its_random_source()
    {
        var result = await SelectAsync(new RandomStrategy<string, string>(new SequenceRandomSource(ints: [1])), [new("alpha", 1), new("bravo", 1)]);

        Assert.Equal("bravo", result.Target!.Id);
        Assert.Equal("random", result.Strategy);
    }

    [Fact]
    public async Task Weighted_random_uses_effective_capacity_and_has_a_safe_final_fallback()
    {
        var first = await SelectAsync(new WeightedRandomStrategy<string, string>(new SequenceRandomSource(longs: [0])), [new("alpha", 2), new("bravo", 3)]);
        var second = await SelectAsync(new WeightedRandomStrategy<string, string>(new SequenceRandomSource(longs: [3])), [new("alpha", 2), new("bravo", 3)]);
        var fallback = await SelectAsync(new WeightedRandomStrategy<string, string>(new SequenceRandomSource(longs: [5])), [new("alpha", 2), new("bravo", 3)]);

        Assert.Equal("alpha", first.Target!.Id);
        Assert.Equal("bravo", second.Target!.Id);
        Assert.Equal("bravo", fallback.Target!.Id);
    }

    [Fact]
    public async Task Priority_failover_selects_the_lowest_evaluated_priority()
    {
        var result = await SelectAsync(
            new PriorityFailoverStrategy<string, string>(),
            [new("secondary", 1, 4), new("primary", 1, 0)]);

        Assert.Equal("primary", result.Target!.Id);
    }

    [Fact]
    public async Task Rendezvous_hash_is_sticky_for_the_same_workload_key()
    {
        var strategy = new RendezvousHashStrategy<string, string>();
        var candidates = new[] { new CandidateSpec("alpha", 1), new CandidateSpec("bravo", 2), new CandidateSpec("charlie", 1) };

        var first = await SelectAsync(strategy, candidates, selectionKey: "ticket:100");
        var second = await SelectAsync(strategy, candidates, selectionKey: "ticket:100");

        Assert.Equal(first.Target!.Id, second.Target!.Id);
        Assert.Equal("rendezvous-hash", first.Strategy);
    }

    [Fact]
    public async Task Consistent_hash_selects_a_target_on_either_side_of_the_ring_boundary()
    {
        var strategy = new ConsistentHashStrategy<string, string>();
        var candidates = new[] { new CandidateSpec("alpha", 1), new CandidateSpec("bravo", 2) };
        var positions = candidates
            .SelectMany(candidate => Enumerable.Range(0, candidate.Weight * 32).Select(replica => StableHash.Of($"{candidate.Id}\u001F{replica}")))
            .ToArray();
        var highestPosition = positions.Max();
        var wrapKey = FindKey(hash => hash > highestPosition);
        var directKey = FindKey(hash => hash <= highestPosition);

        var wrapped = await SelectAsync(strategy, candidates, selectionKey: wrapKey);
        var direct = await SelectAsync(strategy, candidates, selectionKey: directKey);

        Assert.Contains(wrapped.Target!.Id, new[] { "alpha", "bravo" });
        Assert.Contains(direct.Target!.Id, new[] { "alpha", "bravo" });
    }

    [Fact]
    public async Task Least_active_selects_the_candidate_with_fewer_in_flight_assignments()
    {
        var result = await SelectAsync(
            new LeastActiveStrategy<string, string>(),
            [new("alpha", 1), new("bravo", 1)],
            metrics: new Dictionary<string, CandidateMetrics> { ["alpha"] = new(activeAssignments: 3), ["bravo"] = new(activeAssignments: 1) });

        Assert.Equal("bravo", result.Target!.Id);
    }

    [Fact]
    public async Task Least_load_normalizes_observed_load_by_capacity()
    {
        var result = await SelectAsync(
            new LeastLoadStrategy<string, string>(),
            [new("alpha", 4), new("bravo", 1)],
            metrics: new Dictionary<string, CandidateMetrics> { ["alpha"] = new(load: 2), ["bravo"] = new(load: 1) });

        Assert.Equal("alpha", result.Target!.Id);
    }

    [Fact]
    public async Task Power_of_two_choices_handles_a_single_candidate()
    {
        var result = await SelectAsync(new PowerOfTwoChoicesStrategy<string, string>(new SequenceRandomSource()), [new("alpha", 1)]);

        Assert.Equal("alpha", result.Target!.Id);
    }

    [Fact]
    public async Task Power_of_two_choices_samples_distinct_candidates_and_prefers_the_lower_score()
    {
        var selectedFirst = await SelectAsync(
            new PowerOfTwoChoicesStrategy<string, string>(new SequenceRandomSource(ints: [0, 0])),
            [new("alpha", 1), new("bravo", 1)],
            metrics: new Dictionary<string, CandidateMetrics> { ["alpha"] = new(load: 1), ["bravo"] = new(load: 3) });
        var selectedSecond = await SelectAsync(
            new PowerOfTwoChoicesStrategy<string, string>(new SequenceRandomSource(ints: [1, 0])),
            [new("alpha", 1), new("bravo", 1)],
            metrics: new Dictionary<string, CandidateMetrics> { ["alpha"] = new(load: 1), ["bravo"] = new(load: 4) });

        Assert.Equal("alpha", selectedFirst.Target!.Id);
        Assert.Equal("alpha", selectedSecond.Target!.Id);
    }

    [Fact]
    public async Task Adaptive_least_load_uses_dynamic_health_metrics()
    {
        var result = await SelectAsync(
            new AdaptiveLeastLoadStrategy<string, string>(),
            [new("alpha", 1), new("bravo", 1)],
            metrics: new Dictionary<string, CandidateMetrics>
            {
                ["alpha"] = new(load: 1, latencyMilliseconds: 25, errorRate: 0),
                ["bravo"] = new(load: 0, latencyMilliseconds: 500, errorRate: 0.5)
            });

        Assert.Equal("alpha", result.Target!.Id);
        Assert.Equal("adaptive-least-load", result.Strategy);
    }

    [Theory]
    [InlineData("random")]
    [InlineData("weighted-random")]
    [InlineData("power-of-two-choices")]
    public void Stochastic_strategies_reject_a_null_random_source(string strategy)
    {
        Assert.Throws<ArgumentNullException>(() => strategy switch
        {
            "random" => new RandomStrategy<string, string>(null!),
            "weighted-random" => new WeightedRandomStrategy<string, string>(null!),
            _ => new PowerOfTwoChoicesStrategy<string, string>(null!)
        });
    }

    private static async Task<SelectionResult<string>> SelectAsync(
        ISelectionStrategy<string, string> strategy,
        IEnumerable<CandidateSpec> candidates,
        IReadOnlyDictionary<string, CandidateMetrics>? metrics = null,
        string? selectionKey = null)
    {
        var pipeline = new SelectionPipeline<string, string>(strategy, metricsResolver: new DictionaryMetricsResolver(metrics));
        var candidateSet = new CandidateSet<string>("team:42", candidates.Select(candidate => new Candidate<string>(candidate.Id, candidate.Id, candidate.Weight, candidate.Priority)));
        return await pipeline.SelectAsync(new SelectionRequest<string, string>("tests.strategies", "context", candidateSet, selectionKey));
    }

    private static string FindKey(Func<ulong, bool> predicate)
    {
        for (var index = 0; index < 10_000; index++)
        {
            var key = $"key:{index}";
            if (predicate(StableHash.Of(key)))
            {
                return key;
            }
        }

        throw new InvalidOperationException("A deterministic hash key could not be found.");
    }

    private sealed record CandidateSpec(string Id, int Weight, int Priority = 0);

    private sealed class DictionaryMetricsResolver(IReadOnlyDictionary<string, CandidateMetrics>? metrics) : ICandidateMetricsResolver<string, string>
    {
        public CandidateMetrics GetMetrics(string context, Candidate<string> candidate) =>
            metrics is not null && metrics.TryGetValue(candidate.Id, out var value) ? value : CandidateMetrics.Empty;
    }

    private sealed class SequenceRandomSource(IEnumerable<int>? ints = null, IEnumerable<long>? longs = null) : IRandomSource
    {
        private readonly Queue<int> _ints = new(ints ?? []);
        private readonly Queue<long> _longs = new(longs ?? []);

        public int NextInt32(int maxExclusive) => _ints.Dequeue();

        public long NextInt64(long maxExclusive) => _longs.Dequeue();
    }
}
