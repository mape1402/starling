namespace Starling.Tests;

public sealed class SelectionResultTests
{
    [Fact]
    public void Selected_result_contains_the_target_and_strategy()
    {
        var candidate = new Candidate<string>("worker-a", "worker-a");

        var result = SelectionResult<string>.Selected(candidate, "test-strategy");

        Assert.True(result.HasTarget);
        Assert.Same(candidate, result.Target);
        Assert.Equal("test-strategy", result.Strategy);
        Assert.Null(result.Reason);
    }

    [Fact]
    public void No_target_result_contains_the_strategy_and_reason()
    {
        var result = SelectionResult<string>.NoTarget("test-strategy", "No candidates.");

        Assert.False(result.HasTarget);
        Assert.Null(result.Target);
        Assert.Equal("test-strategy", result.Strategy);
        Assert.Equal("No candidates.", result.Reason);
    }
}
