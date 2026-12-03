using System.Reflection;
using System.Text.Json;
using StackExchange.Redis;
using Starling.Redis;

namespace Starling.Redis.Tests;

public sealed class RedisSelectionStateStoreTests
{
    [Fact]
    public void Constructor_rejects_a_null_connection_multiplexer()
    {
        Assert.Throws<ArgumentNullException>(() => new RedisSelectionStateStore(null!));
    }

    [Fact]
    public async Task Get_returns_null_when_the_key_is_not_stored()
    {
        var (databaseConnection, _) = DatabaseProxy.Create();
        var store = CreateStore(databaseConnection);

        var state = await store.GetAsync<CursorState>(CreateKey());

        Assert.Null(state);
    }

    [Fact]
    public async Task Get_deserializes_a_matching_state_type()
    {
        var (databaseConnection, _) = DatabaseProxy.Create();
        var store = CreateStore(databaseConnection);
        var key = CreateKey();

        Assert.True(await store.TrySetAsync(key, expectedVersion: null, new CursorState(12)));
        var state = await store.GetAsync<CursorState>(key);

        Assert.NotNull(state);
        Assert.Equal(0, state.Version);
        Assert.Equal(12, state.Value.Cursor);
    }

    [Fact]
    public async Task Get_rejects_invalid_or_incompatible_values()
    {
        var (databaseConnection, database) = DatabaseProxy.Create();
        var store = CreateStore(databaseConnection);
        var key = CreateKey();

        database.Set(key, "null");
        var invalid = await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.GetAsync<CursorState>(key));
        Assert.Contains("is invalid", invalid.Message, StringComparison.Ordinal);

        database.Set(key, JsonSerializer.Serialize(new StoredEnvelope(0, typeof(string).AssemblyQualifiedName!, new { cursor = 1 })));
        var incompatible = await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.GetAsync<CursorState>(key));
        Assert.Contains("is not a", incompatible.Message, StringComparison.Ordinal);

        database.Set(key, JsonSerializer.Serialize(new StoredEnvelope(0, typeof(CursorState).AssemblyQualifiedName!, null)));
        var noValue = await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.GetAsync<CursorState>(key));
        Assert.Contains("is invalid", noValue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Try_set_uses_compare_and_set_versions()
    {
        var (databaseConnection, database) = DatabaseProxy.Create();
        var store = CreateStore(databaseConnection);
        var key = CreateKey();

        Assert.True(await store.TrySetAsync(key, expectedVersion: null, new CursorState(3)));
        Assert.False(await store.TrySetAsync(key, expectedVersion: null, new CursorState(4)));
        Assert.False(await store.TrySetAsync(key, expectedVersion: 9, new CursorState(5)));
        Assert.True(await store.TrySetAsync(key, expectedVersion: 0, new CursorState(6)));

        var state = await store.GetAsync<CursorState>(key);
        Assert.NotNull(state);
        Assert.Equal(1, state.Version);
        Assert.Equal(6, state.Value.Cursor);
        Assert.Equal("starling:selection-state:v1:50726F66696C65:726F756E642D726F62696E:7465616D3A737570706F7274", database.LastKey);
    }

    [Fact]
    public async Task State_operations_validate_arguments_and_cancellation()
    {
        var (databaseConnection, _) = DatabaseProxy.Create();
        var store = CreateStore(databaseConnection);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.GetAsync<CursorState>(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.TrySetAsync<CursorState>(null!, null, new CursorState(1)));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.TrySetAsync<CursorState>(CreateKey(), null, null!));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await store.GetAsync<CursorState>(CreateKey(), cancellation.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await store.TrySetAsync(CreateKey(), null, new CursorState(1), cancellation.Token));
        await Assert.ThrowsAsync<OverflowException>(async () => await store.TrySetAsync(CreateKey(), long.MaxValue, new CursorState(1)));
    }

    [Fact]
    public async Task State_operations_observe_cancellation_after_redis_completes()
    {
        using var getCancellation = new CancellationTokenSource();
        var (getDatabaseConnection, getDatabase) = DatabaseProxy.Create();
        getDatabase.CancelAfterRead = getCancellation;
        var getStore = CreateStore(getDatabaseConnection);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await getStore.GetAsync<CursorState>(CreateKey(), getCancellation.Token));

        using var setCancellation = new CancellationTokenSource();
        var (setDatabaseConnection, setDatabase) = DatabaseProxy.Create();
        setDatabase.CancelAfterScript = setCancellation;
        var setStore = CreateStore(setDatabaseConnection);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await setStore.TrySetAsync(CreateKey(), null, new CursorState(1), setCancellation.Token));
    }

    private static RedisSelectionStateStore CreateStore(IDatabase database)
    {
        var multiplexer = DispatchProxy.Create<IConnectionMultiplexer, ConnectionMultiplexerProxy>();
        ((ConnectionMultiplexerProxy)(object)multiplexer).Database = database;
        return new RedisSelectionStateStore(multiplexer);
    }

    private static SelectionStateKey CreateKey() => new("Profile", "round-robin", "team:support");

    private sealed record CursorState(int Cursor);

    private sealed record StoredEnvelope(long Version, string StateType, object? Value);

    private class ConnectionMultiplexerProxy : DispatchProxy
    {
        public IDatabase Database { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "GetDatabase"
                ? Database
                : throw new NotSupportedException(targetMethod?.Name);
    }

    private class DatabaseProxy : DispatchProxy
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public CancellationTokenSource? CancelAfterRead { get; set; }

        public CancellationTokenSource? CancelAfterScript { get; set; }

        public string? LastKey { get; private set; }

        public static (IDatabase Connection, DatabaseProxy Proxy) Create()
        {
            var connection = DispatchProxy.Create<IDatabase, DatabaseProxy>();
            return (connection, (DatabaseProxy)(object)connection);
        }

        public void Set(SelectionStateKey key, string value) => _values[CreateRedisKey(key)] = value;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod?.Name)
            {
                case "StringGetAsync":
                    var readKey = args![0]?.ToString() ?? throw new InvalidOperationException("Redis requires a key.");
                    LastKey = readKey;
                    _values.TryGetValue(readKey, out var value);
                    CancelAfterRead?.Cancel();
                    return Task.FromResult((RedisValue)value);

                case "ScriptEvaluateAsync":
                    var keys = (RedisKey[])args![1]!;
                    var values = (RedisValue[])args[2]!;
                    var key = keys[0].ToString();
                    LastKey = key;
                    var expected = values[0].ToString();
                    var payload = values[1].ToString();
                    var result = CanSet(key, expected) ? 1 : 0;
                    if (result == 1)
                    {
                        _values[key] = payload;
                    }

                    CancelAfterScript?.Cancel();
                    return Task.FromResult(RedisResult.Create((RedisValue)result, ResultType.Integer));

                default:
                    throw new NotSupportedException(targetMethod?.Name);
            }
        }

        private bool CanSet(string key, string expected)
        {
            if (!_values.TryGetValue(key, out var current))
            {
                return expected == "<missing>";
            }

            using var document = JsonDocument.Parse(current);
            return document.RootElement.GetProperty("version").GetInt64().ToString(System.Globalization.CultureInfo.InvariantCulture) == expected;
        }

        private static string CreateRedisKey(SelectionStateKey key) =>
            "starling:selection-state:v1:" +
            Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(key.ProfileId)) + ":" +
            Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(key.Strategy)) + ":" +
            Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(key.Scope));
    }
}
