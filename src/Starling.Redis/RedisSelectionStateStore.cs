using System.Text.Json;
using StackExchange.Redis;

namespace Starling.Redis;

/// <summary>Redis-backed optimistic-concurrency storage for stateful Starling strategies.</summary>
public sealed class RedisSelectionStateStore : ISelectionStateStore
{
    private const string KeyPrefix = "starling:selection-state:v1:";
    private const string MissingVersion = "<missing>";
    private const string CompareAndSetScript = """
        local current = redis.call('GET', KEYS[1])
        if not current then
            if ARGV[1] ~= '<missing>' then
                return 0
            end

            redis.call('SET', KEYS[1], ARGV[2])
            return 1
        end

        local envelope = cjson.decode(current)
        if tostring(envelope.version) ~= ARGV[1] then
            return 0
        end

        redis.call('SET', KEYS[1], ARGV[2])
        return 1
        """;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly IDatabase _database;

    public RedisSelectionStateStore(IConnectionMultiplexer connectionMultiplexer)
    {
        ArgumentNullException.ThrowIfNull(connectionMultiplexer);
        _database = connectionMultiplexer.GetDatabase();
    }

    public async ValueTask<VersionedSelectionState<TState>?> GetAsync<TState>(SelectionStateKey key, CancellationToken cancellationToken = default)
        where TState : class
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();

        var stored = await _database.StringGetAsync(CreateKey(key)).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        if (stored.IsNullOrEmpty)
        {
            return null;
        }

        var envelope = JsonSerializer.Deserialize<StoredState<TState>>(stored.ToString(), SerializerOptions)
            ?? throw new InvalidOperationException($"The selection state stored at '{key}' is invalid.");

        if (!string.Equals(envelope.StateType, typeof(TState).AssemblyQualifiedName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The state stored at '{key}' is not a {typeof(TState).FullName}.");
        }

        return new VersionedSelectionState<TState>(envelope.Version, envelope.Value
            ?? throw new InvalidOperationException($"The selection state stored at '{key}' is invalid."));
    }

    public async ValueTask<bool> TrySetAsync<TState>(SelectionStateKey key, long? expectedVersion, TState value, CancellationToken cancellationToken = default)
        where TState : class
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();

        var nextVersion = expectedVersion is null ? 0 : checked(expectedVersion.Value + 1);
        var envelope = new StoredState<TState>(nextVersion, typeof(TState).AssemblyQualifiedName!, value);
        var payload = JsonSerializer.Serialize(envelope, SerializerOptions);
        var expected = expectedVersion?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? MissingVersion;
        var result = await _database.ScriptEvaluateAsync(
            CompareAndSetScript,
            [CreateKey(key)],
            [expected, payload]).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return (int)result == 1;
    }

    private static RedisKey CreateKey(SelectionStateKey key) =>
        $"{KeyPrefix}{Encode(key.ProfileId)}:{Encode(key.Strategy)}:{Encode(key.Scope)}";

    private static string Encode(string value) => Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(value));

    private sealed record StoredState<TState>(long Version, string StateType, TState? Value)
        where TState : class;
}
