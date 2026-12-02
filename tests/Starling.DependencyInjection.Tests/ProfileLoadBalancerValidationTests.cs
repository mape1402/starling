using Starling.DependencyInjection.Internal;
using Starling.Strategies;

namespace Starling.DependencyInjection.Tests;

public sealed class ProfileLoadBalancerValidationTests
{
    [Fact]
    public void Constructor_rejects_a_null_candidate_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(null!, Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_eligibility_collection()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), null!, new WeightResolver(), new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_weight_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), null!, new StrategyResolver()));
    }

    [Fact]
    public void Constructor_rejects_a_null_strategy_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), null!));
    }

    [Fact]
    public async Task Select_rejects_a_null_candidate_set_from_the_resolver()
    {
        var balancer = new ProfileLoadBalancer<Profile, string, string>(new NullCandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), new StrategyResolver());

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await balancer.SelectAsync("context"));
    }

    [Fact]
    public async Task Select_rejects_a_null_strategy_from_the_resolver()
    {
        var balancer = new ProfileLoadBalancer<Profile, string, string>(new CandidateResolver(), Array.Empty<IProfileCandidateEligibility<Profile, string, string>>(), new WeightResolver(), new NullStrategyResolver());

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await balancer.SelectAsync("context"));
    }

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
