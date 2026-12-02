namespace Starling.Tests;

public sealed class SelectionStateKeyTests
{
    [Fact]
    public void State_key_exposes_all_identity_parts()
    {
        var key = new SelectionStateKey("ticket-assignment", "round-robin", "team:42");

        Assert.Equal("ticket-assignment", key.ProfileId);
        Assert.Equal("round-robin", key.Strategy);
        Assert.Equal("team:42", key.Scope);
    }

    [Theory]
    [InlineData(" ", "strategy", "scope")]
    [InlineData("profile", " ", "scope")]
    [InlineData("profile", "strategy", " ")]
    public void State_key_rejects_blank_identity_parts(string profile, string strategy, string scope)
    {
        Assert.Throws<ArgumentException>(() => new SelectionStateKey(profile, strategy, scope));
    }
}
