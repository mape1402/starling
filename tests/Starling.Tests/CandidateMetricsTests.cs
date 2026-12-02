namespace Starling.Tests;

public sealed class CandidateMetricsTests
{
    [Fact]
    public void Metrics_expose_valid_observations()
    {
        var metrics = new CandidateMetrics(2, 3.5, 12, 0.25);

        Assert.Equal(2, metrics.ActiveAssignments);
        Assert.Equal(3.5, metrics.Load);
        Assert.Equal(12, metrics.LatencyMilliseconds);
        Assert.Equal(0.25, metrics.ErrorRate);
        Assert.NotNull(CandidateMetrics.Empty);
    }

    [Theory]
    [InlineData(-1)]
    public void Metrics_reject_negative_active_assignments(int activeAssignments)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CandidateMetrics(activeAssignments));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(double.NaN)]
    public void Metrics_reject_invalid_load(double load)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CandidateMetrics(load: load));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(double.PositiveInfinity)]
    public void Metrics_reject_invalid_latency(double latency)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CandidateMetrics(latencyMilliseconds: latency));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Metrics_reject_invalid_error_rates(double errorRate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CandidateMetrics(errorRate: errorRate));
    }
}
