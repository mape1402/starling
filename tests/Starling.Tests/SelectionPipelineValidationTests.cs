namespace Starling.Tests;

public sealed class SelectionPipelineValidationTests
{
    [Fact]
    public async Task Pipeline_uses_a_custom_weight_resolver_for_the_strategy_context()
    {
        var strategy = new RecordingStrategy();
        var pipeline = new SelectionPipeline<string, string>(
            strategy,
            weightResolver: new FixedWeightResolver(7),
            priorityResolver: new FixedPriorityResolver(3),
            metricsResolver: new FixedMetricsResolver());

        await pipeline.SelectAsync(CreateRequest(("worker-a", 1)));

        Assert.NotNull(strategy.LastContext);
        Assert.Equal(7, strategy.LastContext!.Candidates.Single().EffectiveWeight);
        Assert.Equal(3, strategy.LastContext.Candidates.Single().EffectivePriority);
        Assert.Equal(2, strategy.LastContext.Candidates.Single().Metrics.ActiveAssignments);
    }

    [Fact]
    public async Task Pipeline_rejects_duplicate_candidate_identifiers()
    {
        var pipeline = new SelectionPipeline<string, string>(new RecordingStrategy());
        var request = CreateRequest(("worker-a", 1), ("worker-a", 1));

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await pipeline.SelectAsync(request));
    }

    [Fact]
    public async Task Pipeline_returns_no_target_for_an_empty_candidate_set()
    {
        var pipeline = new SelectionPipeline<string, string>(new RecordingStrategy());
        var request = new SelectionRequest<string, string>("tests", "context", new CandidateSet<string>("scope", Array.Empty<Candidate<string>>()));

        var result = await pipeline.SelectAsync(request);

        Assert.False(result.HasTarget);
        Assert.Equal("recording", result.Strategy);
    }

    [Fact]
    public void Pipeline_rejects_a_null_strategy()
    {
        Assert.Throws<ArgumentNullException>(() => new SelectionPipeline<string, string>(null!));
    }

    [Fact]
    public async Task Pipeline_rejects_a_null_metrics_value_from_a_resolver()
    {
        var pipeline = new SelectionPipeline<string, string>(new RecordingStrategy(), metricsResolver: new NullMetricsResolver());

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pipeline.SelectAsync(CreateRequest(("worker-a", 1))));
    }

    private static SelectionRequest<string, string> CreateRequest(params (string Id, int Weight)[] candidates)
    {
        return new SelectionRequest<string, string>(
            "tests.validation",
            "context",
            new CandidateSet<string>("scope", candidates.Select(candidate => new Candidate<string>(candidate.Id, candidate.Id, candidate.Weight))));
    }

    private sealed class FixedWeightResolver(int weight) : ICandidateWeightResolver<string, string>
    {
        public int GetWeight(string context, Candidate<string> candidate) => weight;
    }

    private sealed class RecordingStrategy : ISelectionStrategy<string, string>
    {
        public string Name => "recording";

        public SelectionContext<string, string>? LastContext { get; private set; }

        public ValueTask<SelectionResult<string>> SelectAsync(SelectionContext<string, string> context, CancellationToken cancellationToken = default)
        {
            LastContext = context;
            return ValueTask.FromResult(SelectionResult<string>.Selected(context.Candidates[0].Candidate, Name));
        }
    }

    private sealed class FixedPriorityResolver(int priority) : ICandidatePriorityResolver<string, string>
    {
        public int GetPriority(string context, Candidate<string> candidate) => priority;
    }

    private sealed class FixedMetricsResolver : ICandidateMetricsResolver<string, string>
    {
        public CandidateMetrics GetMetrics(string context, Candidate<string> candidate) => new(activeAssignments: 2);
    }

    private sealed class NullMetricsResolver : ICandidateMetricsResolver<string, string>
    {
        public CandidateMetrics GetMetrics(string context, Candidate<string> candidate) => null!;
    }
}
