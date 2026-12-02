namespace Starling.Tests;

public sealed class EvaluatedCandidateTests
{
    [Fact]
    public void Evaluated_candidate_exposes_the_candidate_and_effective_weight()
    {
        var candidate = new Candidate<string>("worker-a", "worker-a");

        var evaluated = new EvaluatedCandidate<string>(candidate, 4);

        Assert.Same(candidate, evaluated.Candidate);
        Assert.Equal(4, evaluated.EffectiveWeight);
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
}
