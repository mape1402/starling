using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Starling.DependencyInjection;
using Starling.Retries;

namespace Starling.Retries.Redis.Tests;

public sealed class RedisRetryStoreTests
{
    [Fact]
    public async Task Store_schedules_deduplicates_claims_reschedules_completes_and_dead_letters()
    {
        var (store, _) = CreateStore();
        var work = Work("one", DateTimeOffset.UnixEpoch);

        var scheduled = await store.ScheduleAsync(work);
        var duplicate = await store.ScheduleAsync(work with { Id = Guid.NewGuid() });
        var firstClaim = await store.TryClaimDueAsync("worker", DateTimeOffset.UnixEpoch, TimeSpan.FromSeconds(1));
        Assert.True(scheduled.IsNew);
        Assert.False(duplicate.IsNew);
        Assert.NotNull(firstClaim);

        var next = firstClaim!.Work with { Attempt = 1, AvailableAt = DateTimeOffset.UnixEpoch.AddMinutes(1), LastFailure = "temporary" };
        await store.RescheduleAsync(firstClaim, next);
        Assert.Null(await store.TryClaimDueAsync("worker", DateTimeOffset.UnixEpoch, TimeSpan.FromSeconds(1)));
        var secondClaim = await store.TryClaimDueAsync("worker", next.AvailableAt, TimeSpan.FromSeconds(1));
        Assert.NotNull(secondClaim);
        await store.CompleteAsync(secondClaim!);

        var deadWork = Work("two", DateTimeOffset.UnixEpoch);
        await store.ScheduleAsync(deadWork);
        var deadClaim = (await store.TryClaimDueAsync("worker", DateTimeOffset.UnixEpoch, TimeSpan.FromSeconds(1)))!;
        await store.DeadLetterAsync(deadClaim, new RetryDeadLetter<Payload>(deadClaim.Work, "terminal", DateTimeOffset.UnixEpoch));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.CompleteAsync(deadClaim));
    }

    [Fact]
    public async Task Store_validates_inputs_claim_identity_and_cancellation()
    {
        var (store, _) = CreateStore();
        var work = Work("three", DateTimeOffset.UnixEpoch);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.ScheduleAsync(null!));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await store.ScheduleAsync(work, cancellation.Token));
        await Assert.ThrowsAsync<ArgumentException>(async () => await store.TryClaimDueAsync("", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await store.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.Zero));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await store.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1), cancellation.Token));

        await store.ScheduleAsync(work);
        var claim = (await store.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1)))!;
        await Assert.ThrowsAsync<ArgumentException>(async () => await store.RescheduleAsync(claim, claim.Work with { IdempotencyKey = "other" }));
        await Assert.ThrowsAsync<ArgumentException>(async () => await store.RescheduleAsync(claim, claim.Work with { Id = Guid.NewGuid() }));
        await Assert.ThrowsAsync<ArgumentException>(async () => await store.DeadLetterAsync(claim, new RetryDeadLetter<Payload>(Work("other", DateTimeOffset.UtcNow), "bad", DateTimeOffset.UtcNow)));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await store.CompleteAsync(claim, cancellation.Token));
    }

    [Fact]
    public void Redis_retry_builder_requires_a_connection_and_replaces_the_default_store()
    {
        var services = new ServiceCollection();
        var exception = Assert.Throws<InvalidOperationException>(() => services.AddStarling().WithRetries(retries => retries.UseRedis()));
        Assert.Contains("IConnectionMultiplexer", exception.Message, StringComparison.Ordinal);

        var connection = DispatchProxy.Create<IConnectionMultiplexer, ConnectionProxy>();
        ((ConnectionProxy)(object)connection).Database = DispatchProxy.Create<IDatabase, DatabaseProxy>();
        services.AddSingleton(connection);
        services.AddStarling().WithRetries(retries => retries.UseRedis());
        var descriptor = Assert.Single(services, static item => item.ServiceType == typeof(IStarlingRetryStore<,>));
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        Assert.Equal(typeof(RedisRetryStore<,>), descriptor.ImplementationType);
    }

    [Fact]
    public async Task Store_rejects_invalid_durable_data_and_null_dependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new RedisRetryStore<Profile, Payload>(null!, new PayloadSerializer()));
        var connection = DispatchProxy.Create<IConnectionMultiplexer, ConnectionProxy>();
        ((ConnectionProxy)(object)connection).Database = DispatchProxy.Create<IDatabase, DatabaseProxy>();
        Assert.Throws<ArgumentNullException>(() => new RedisRetryStore<Profile, Payload>(connection, null!));

        var (store, database) = CreateStore();
        database.InvalidScheduleId = true;
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.ScheduleAsync(Work("invalid-id", DateTimeOffset.UtcNow)));

        var (invalidPayloadStore, invalidPayloadDatabase) = CreateStore();
        invalidPayloadDatabase.ClaimPayloadOverride = "null";
        await invalidPayloadStore.ScheduleAsync(Work("invalid-payload", DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await invalidPayloadStore.TryClaimDueAsync("worker", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1)));
    }

    private static (RedisRetryStore<Profile, Payload> Store, DatabaseProxy Database) CreateStore()
    {
        var databaseConnection = DispatchProxy.Create<IDatabase, DatabaseProxy>();
        var database = (DatabaseProxy)(object)databaseConnection;
        var connection = DispatchProxy.Create<IConnectionMultiplexer, ConnectionProxy>();
        ((ConnectionProxy)(object)connection).Database = databaseConnection;
        return (new RedisRetryStore<Profile, Payload>(connection, new PayloadSerializer()), database);
    }

    private static RetryWorkItem<Payload> Work(string idempotencyKey, DateTimeOffset availableAt) =>
        new(Guid.NewGuid(), idempotencyKey, new Payload(idempotencyKey), 0, availableAt, null);

    private sealed class Profile;

    private sealed record Payload(string Id);

    private sealed class PayloadSerializer : IRetryPayloadSerializer<Profile, Payload>
    {
        public string Serialize(Payload context) => context.Id;

        public Payload Deserialize(string payload) => new(payload);
    }

    private class ConnectionProxy : DispatchProxy
    {
        public IDatabase Database { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "GetDatabase" ? Database : throw new NotSupportedException(targetMethod?.Name);
    }

    private class DatabaseProxy : DispatchProxy
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<string, double>> _due = new(StringComparer.Ordinal);

        public bool InvalidScheduleId { get; set; }

        public string? ClaimPayloadOverride { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != "ScriptEvaluateAsync")
            {
                throw new NotSupportedException(targetMethod?.Name);
            }

            var script = (string)args![0]!;
            var keys = (RedisKey[])args[1]!;
            var values = (RedisValue[])args[2]!;
            return Task.FromResult(Evaluate(script, keys, values));
        }

        private RedisResult Evaluate(string script, RedisKey[] keys, RedisValue[] values)
        {
            if (script.Contains("EXISTS", StringComparison.Ordinal))
            {
                var idempotencyKey = keys[0].ToString();
                if (_values.TryGetValue(idempotencyKey, out var existing))
                {
                    return RedisResult.Create([Integer(0), Text(InvalidScheduleId ? "invalid" : existing)]);
                }

                var scheduledId = values[0].ToString();
                _values[idempotencyKey] = scheduledId;
                _values[keys[1].ToString()] = values[1].ToString();
                AddDue(keys[2].ToString(), scheduledId, double.Parse(values[2].ToString(), System.Globalization.CultureInfo.InvariantCulture));
                return RedisResult.Create([Integer(1), Text(InvalidScheduleId ? "invalid" : scheduledId)]);
            }

            if (script.Contains("ZRANGEBYSCORE", StringComparison.Ordinal))
            {
                var now = double.Parse(values[0].ToString(), System.Globalization.CultureInfo.InvariantCulture);
                var due = _due.TryGetValue(keys[0].ToString(), out var entries) ? entries : [];
                foreach (var entry in due.Where(entry => entry.Value <= now).OrderBy(entry => entry.Value).ToArray())
                {
                    var workKey = values[1].ToString() + entry.Key;
                    var candidateClaimKey = values[2].ToString() + entry.Key;
                    if (!_values.TryGetValue(workKey, out var payload))
                    {
                        due.Remove(entry.Key);
                        continue;
                    }

                    if (_values.ContainsKey(candidateClaimKey))
                    {
                        continue;
                    }

                    _values[candidateClaimKey] = values[3].ToString();
                    return Text(ClaimPayloadOverride ?? payload);
                }

                return RedisResult.Create(RedisValue.Null, ResultType.Null);
            }

            var claimKey = keys[0].ToString();
            if (!_values.TryGetValue(claimKey, out var token) || token != values[0].ToString())
            {
                return Integer(0);
            }

            var id = values[1].ToString();
            _values.Remove(claimKey);
            _values.Remove(keys[1].ToString());
            _due.GetValueOrDefault(keys[2].ToString())?.Remove(id);
            if (script.Contains("ZADD", StringComparison.Ordinal))
            {
                _values[keys[1].ToString()] = values[2].ToString();
                AddDue(keys[2].ToString(), id, double.Parse(values[3].ToString(), System.Globalization.CultureInfo.InvariantCulture));
            }
            else if (script.Contains("KEYS[4]", StringComparison.Ordinal))
            {
                _values[keys[3].ToString()] = values[2].ToString();
            }

            return Integer(1);
        }

        private void AddDue(string key, string id, double score)
        {
            if (!_due.TryGetValue(key, out var values))
            {
                values = [];
                _due.Add(key, values);
            }

            values[id] = score;
        }

        private static RedisResult Integer(int value) => RedisResult.Create((RedisValue)value, ResultType.Integer);

        private static RedisResult Text(string value) => RedisResult.Create((RedisValue)value);
    }
}
