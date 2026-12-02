using Starling.DependencyInjection.Internal;
using Starling.Strategies;

namespace Starling.DependencyInjection.Tests;

public sealed class ProfileLoadBalancerValidationTests
{
    [Fact]
    public void Constructor_rejects_a_null_candidate_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(null!, Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), new PriorityResolver(), new MetricsResolver(), new SelectionKeyResolver(), Array.Empty<IProfileSelectionTelemetrySink<Profile, string, string>>(), new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_eligibility_collection()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), null!, new WeightResolver(), new PriorityResolver(), new MetricsResolver(), new SelectionKeyResolver(), Array.Empty<IProfileSelectionTelemetrySink<Profile, string, string>>(), new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_weight_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), null!, new PriorityResolver(), new MetricsResolver(), new SelectionKeyResolver(), Array.Empty<IProfileSelectionTelemetrySink<Profile, string, string>>(), new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_priority_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), null!, new MetricsResolver(), new SelectionKeyResolver(), Array.Empty<IProfileSelectionTelemetrySink<Profile, string, string>>(), new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_metrics_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), new PriorityResolver(), null!, new SelectionKeyResolver(), Array.Empty<IProfileSelectionTelemetrySink<Profile, string, string>>(), new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_selection_key_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), new PriorityResolver(), new MetricsResolver(), null!, Array.Empty<IProfileSelectionTelemetrySink<Profile, string, string>>(), new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_telemetry_sink_collection()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), new PriorityResolver(), new MetricsResolver(), new SelectionKeyResolver(), null!, new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_strategy_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), new PriorityResolver(), new MetricsResolver(), new SelectionKeyResolver(), Array.Empty<IProfileSelectionTelemetrySink<Profile, string, string>>(), null!));
    }

    [Fact]
    public async Task Select_rejects_a_null_candidate_set_from_the_resolver()
    {
        var balancer = CreateBalancer(candidateResolver: new NullCandidateResolver());

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await balancer.SelectAsync("context"));
    }

    [Fact]
    public async Task Select_rejects_a_null_strategy_from_the_resolver()
    {
        var balancer = CreateBalancer(strategyResolver: new NullStrategyResolver());

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await balancer.SelectAsync("context"));
    }

    [Fact]
    public async Task Select_rejects_a_blank_selection_key_from_the_resolver()
    {
        var balancer = CreateBalancer(selectionKeyResolver: new BlankSelectionKeyResolver());

        await Assert.ThrowsAsync<ArgumentException>(async () => await balancer.SelectAsync("context"));
    }

    private static ProfileLoadBalancer<Profile, string, string> CreateBalancer(
        ICandidateResolver<Profile, string, string>? candidateResolver = null,
        IEnumerable<IProfileCandidateEligibility<Profile, string, string>>? eligibilities = null,
        IProfileCandidateWeightResolver<Profile, string, string>? weightResolver = null,
        IProfileCandidatePriorityResolver<Profile, string, string>? priorityResolver = null,
        IProfileCandidateMetricsResolver<Profile, string, string>? metricsResolver = null,
        IProfileSelectionKeyResolver<Profile, string, string>? selectionKeyResolver = null,
        IEnumerable<IProfileSelectionTelemetrySink<Profile, string, string>>? telemetrySinks = null,
        ISelectionStrategyResolver<Profile, string, string>? strategyResolver = null) =>
        new(
            candidateResolver ?? new CandidateResolver(),
            eligibilities ?? Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(),
            weightResolver ?? new WeightResolver(),
            priorityResolver ?? new PriorityResolver(),
            metricsResolver ?? new MetricsResolver(),
            selectionKeyResolver ?? new SelectionKeyResolver(),
            telemetrySinks ?? Array.Empty<IProfileSelectionTelemetrySink<Profile, string, string>>(),
            strategyResolver ?? new StrategyResolver());

    private sealed class Profile;

    private sealed class CandidateResolver : ICandidateResolver<Profile, string, string>
    {
        public ValueTask<CandidateSet<string>> ResolveAsync(string context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new CandidateSet<string>("scope", [new Candidate<string>("worker", "worker")]));
    }

    private sealed class NullCandidateResolver : ICandidateResolver<Profile, string, string>
    {
        public ValueTask<CandidateSet<string>> ResolveAsync(string context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<CandidateSet<string>>(null!);
    }

    private sealed class WeightResolver : IProfileCandidateWeightResolver<Profile, string, string>
    {
        public int GetWeight(string context, Candidate<string> candidate) => candidate.BaseWeight;
    }

    private sealed class PriorityResolver : IProfileCandidatePriorityResolver<Profile, string, string>
    {
        public int GetPriority(string context, Candidate<string> candidate) => candidate.BasePriority;
    }

    private sealed class MetricsResolver : IProfileCandidateMetricsResolver<Profile, string, string>
    {
        public CandidateMetrics GetMetrics(string context, Candidate<string> candidate) => CandidateMetrics.Empty;
    }

    private sealed class SelectionKeyResolver : IProfileSelectionKeyResolver<Profile, string, string>
    {
        public string Resolve(string context, CandidateSet<string> candidateSet) => candidateSet.Scope;
    }

    private sealed class BlankSelectionKeyResolver : IProfileSelectionKeyResolver<Profile, string, string>
    {
        public string Resolve(string context, CandidateSet<string> candidateSet) => " ";
    }

    private sealed class StrategyResolver : ISelectionStrategyResolver<Profile, string, string>
    {
        private readonly RoundRobinStrategy<string, string> _strategy = new(new InMemorySelectionStateStore());

        public ISelectionStrategy<string, string> Resolve(string context, CandidateSet<string> candidateSet) => _strategy;
    }

    private sealed class NullStrategyResolver : ISelectionStrategyResolver<Profile, string, string>
    {
        public ISelectionStrategy<string, string> Resolve(string context, CandidateSet<string> candidateSet) => null!;
    }
}
