namespace Starling.Tests;

public sealed class EvaluatedCandidateTests
{
    [Fact]
    public void Evaluated_candidate_exposes_its_evaluated_values()
    {
        var candidate = new Candidate<string>("worker-a", "worker-a");

        var metrics = new CandidateMetrics(activeAssignments: 2, load: 3.5);
        var evaluated = new EvaluatedCandidate<string>(candidate, 4, 8, metrics);

        Assert.Same(candidate, evaluated.Candidate);
        Assert.Equal(4, evaluated.EffectiveWeight);
        Assert.Equal(8, evaluated.EffectivePriority);
        Assert.Same(metrics, evaluated.Metrics);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Evaluated_candidate_rejects_non_positive_effective_weight(int weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EvaluatedCandidate<string>(new Candidate<string>("worker-a", "worker-a"), weight));
    }

    [Fact]
    public void Evaluated_candidate_rejects_a_null_candidate()
    {
        Assert.Throws<ArgumentNullException>(() => new EvaluatedCandidate<string>(null!, 1));
    }

    [Fact]
    public void Evaluated_candidate_uses_empty_metrics_when_none_are_supplied()
    {
        var evaluated = new EvaluatedCandidate<string>(new Candidate<string>("worker-a", "worker-a"), 1);

        Assert.Same(CandidateMetrics.Empty, evaluated.Metrics);
    }
}
