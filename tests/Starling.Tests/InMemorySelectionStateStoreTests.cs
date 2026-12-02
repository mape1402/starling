namespace Starling.Tests;

public sealed class InMemorySelectionStateStoreTests
{
    [Fact]
    public async Task State_store_reads_writes_and_versions_a_state_value()
    {
        var store = new InMemorySelectionStateStore();
        var key = new SelectionStateKey("profile", "strategy", "scope");

        Assert.Null(await store.GetAsync<TestState>(key));
        Assert.True(await store.TrySetAsync(key, null, new TestState("first")));

        var first = await store.GetAsync<TestState>(key);

        Assert.NotNull(first);
        Assert.Equal(0, first.Version);
        Assert.Equal("first", first.Value.Name);
        Assert.True(await store.TrySetAsync(key, first.Version, new TestState("second")));

        var second = await store.GetAsync<TestState>(key);

        Assert.NotNull(second);
        Assert.Equal(1, second.Version);
        Assert.Equal("second", second.Value.Name);
    }

    [Fact]
    public async Task State_store_rejects_an_unexpected_version_for_a_missing_or_existing_state()
    {
        var store = new InMemorySelectionStateStore();
        var key = new SelectionStateKey("profile", "strategy", "scope");

        Assert.False(await store.TrySetAsync(key, 0, new TestState("first")));
        Assert.True(await store.TrySetAsync(key, null, new TestState("first")));
        Assert.False(await store.TrySetAsync(key, 42, new TestState("second")));
    }

    [Fact]
    public async Task State_store_rejects_a_read_with_a_different_state_type()
    {
        var store = new InMemorySelectionStateStore();
        var key = new SelectionStateKey("profile", "strategy", "scope");
        await store.TrySetAsync(key, null, new TestState("first"));

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.GetAsync<OtherState>(key));
    }

    private sealed record TestState(string Name);

    private sealed record OtherState(string Name);
}
