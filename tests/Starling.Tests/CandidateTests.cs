namespace Starling.Tests;

public sealed class CandidateTests
{
    [Fact]
    public void Candidate_exposes_its_identity_value_capacity_and_priority_hints()
    {
        var value = new object();

        var candidate = new Candidate<object>("worker-a", value, 3, 7);

        Assert.Equal("worker-a", candidate.Id);
        Assert.Same(value, candidate.Value);
        Assert.Equal(3, candidate.BaseWeight);
        Assert.Equal(7, candidate.BasePriority);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Candidate_rejects_non_positive_base_weight(int weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Candidate<string>("worker-a", "worker-a", weight));
    }

    [Fact]
    public void Candidate_rejects_a_blank_identifier()
    {
        Assert.Throws<ArgumentException>(() => new Candidate<string>(" ", "worker-a"));
    }
}
