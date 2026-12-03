using System.Globalization;
using System.Text;
using System.Text.Json;
using StackExchange.Redis;

namespace Starling.Retries;

/// <summary>Redis implementation of durable retry storage with atomic idempotency and claim transitions.</summary>
public sealed class RedisRetryStore<TProfile, TContext>(
    IConnectionMultiplexer connectionMultiplexer,
    IRetryPayloadSerializer<TProfile, TContext> serializer)
    : IStarlingRetryStore<TProfile, TContext>
{
    private const string ScheduleScript = """
        if redis.call('EXISTS', KEYS[1]) == 1 then
            return { 0, redis.call('GET', KEYS[1]) }
        end
        redis.call('SET', KEYS[1], ARGV[1])
        redis.call('SET', KEYS[2], ARGV[2])
        redis.call('ZADD', KEYS[3], ARGV[3], ARGV[1])
        return { 1, ARGV[1] }
        """;
    private const string ClaimScript = """
        local candidates = redis.call('ZRANGEBYSCORE', KEYS[1], '-inf', ARGV[1], 'LIMIT', 0, 128)
        for _, id in ipairs(candidates) do
            local workKey = ARGV[2] .. id
            local claimKey = ARGV[3] .. id
            local work = redis.call('GET', workKey)
            if not work then
                redis.call('ZREM', KEYS[1], id)
            elseif redis.call('SET', claimKey, ARGV[4], 'NX', 'PX', ARGV[5]) then
                return work
            end
        end
        return false
        """;
    private const string CompleteScript = """
        if redis.call('GET', KEYS[1]) ~= ARGV[1] then
            return 0
        end
        redis.call('DEL', KEYS[1])
        redis.call('DEL', KEYS[2])
        redis.call('ZREM', KEYS[3], ARGV[2])
        return 1
        """;
    private const string RescheduleScript = """
        if redis.call('GET', KEYS[1]) ~= ARGV[1] then
            return 0
        end
        redis.call('DEL', KEYS[1])
        redis.call('SET', KEYS[2], ARGV[3])
        redis.call('ZADD', KEYS[3], ARGV[4], ARGV[2])
        return 1
        """;
    private const string DeadLetterScript = """
        if redis.call('GET', KEYS[1]) ~= ARGV[1] then
            return 0
        end
        redis.call('DEL', KEYS[1])
        redis.call('DEL', KEYS[2])
        redis.call('ZREM', KEYS[3], ARGV[2])
        redis.call('SET', KEYS[4], ARGV[3])
        return 1
        """;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly IDatabase _database = (connectionMultiplexer ?? throw new ArgumentNullException(nameof(connectionMultiplexer))).GetDatabase();
    private readonly IRetryPayloadSerializer<TProfile, TContext> _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
    private readonly string _prefix = CreatePrefix();

    public async ValueTask<RetryScheduleResult> ScheduleAsync(RetryWorkItem<TContext> work, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        cancellationToken.ThrowIfCancellationRequested();

        var stored = ToStoredWork(work);
        var result = (RedisResult[])(await _database.ScriptEvaluateAsync(
            ScheduleScript,
            [IdempotencyKey(work.IdempotencyKey), WorkKey(work.Id), DueKey],
            [work.Id.ToString("N"), JsonSerializer.Serialize(stored, SerializerOptions), ToScore(work.AvailableAt)]).ConfigureAwait(false))!;
        cancellationToken.ThrowIfCancellationRequested();
        var existingId = result[1].ToString();
        if (!Guid.TryParseExact(existingId, "N", out var retryId))
        {
            throw new InvalidOperationException($"Retry idempotency data stored under '{_prefix}' is invalid.");
        }

        return new RetryScheduleResult(retryId, (int)result[0] == 1);
    }

    public async ValueTask<RetryClaim<TContext>?> TryClaimDueAsync(string workerId, DateTimeOffset now, TimeSpan leaseDuration, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workerId);
        if (leaseDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(leaseDuration), leaseDuration, "Lease duration must be positive.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var token = Guid.NewGuid().ToString("N");
        var payload = await _database.ScriptEvaluateAsync(
            ClaimScript,
            [DueKey],
            [ToScore(now), _prefix + ":work:", _prefix + ":claim:", token, ToMilliseconds(leaseDuration)]).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (payload.IsNull)
        {
            return null;
        }

        var stored = JsonSerializer.Deserialize<StoredRetryWork>(payload.ToString(), SerializerOptions)
            ?? throw new InvalidOperationException($"Retry work stored under '{_prefix}' is invalid.");
        var work = FromStoredWork(stored);
        return new RetryClaim<TContext>(work, token, now + leaseDuration);
    }

    public async ValueTask CompleteAsync(RetryClaim<TContext> claim, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claim);
        cancellationToken.ThrowIfCancellationRequested();
        await EnsureTransitionAsync(CompleteScript, [ClaimKey(claim.Work.Id), WorkKey(claim.Work.Id), DueKey], [claim.Token, claim.Work.Id.ToString("N")], claim.Work.Id, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask RescheduleAsync(RetryClaim<TContext> claim, RetryWorkItem<TContext> next, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(next);
        if (claim.Work.Id != next.Id || !string.Equals(claim.Work.IdempotencyKey, next.IdempotencyKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("Rescheduled work must preserve retry identity.", nameof(next));
        }

        cancellationToken.ThrowIfCancellationRequested();
        await EnsureTransitionAsync(
            RescheduleScript,
            [ClaimKey(claim.Work.Id), WorkKey(claim.Work.Id), DueKey],
            [claim.Token, next.Id.ToString("N"), JsonSerializer.Serialize(ToStoredWork(next), SerializerOptions), ToScore(next.AvailableAt)],
            claim.Work.Id,
            cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DeadLetterAsync(RetryClaim<TContext> claim, RetryDeadLetter<TContext> deadLetter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(deadLetter);
        if (claim.Work.Id != deadLetter.Work.Id)
        {
            throw new ArgumentException("Dead-lettered work must preserve retry identity.", nameof(deadLetter));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var stored = new StoredDeadLetter(ToStoredWork(deadLetter.Work), deadLetter.Reason, deadLetter.FailedAt);
        await EnsureTransitionAsync(
            DeadLetterScript,
            [ClaimKey(claim.Work.Id), WorkKey(claim.Work.Id), DueKey, DeadLetterKey(claim.Work.Id)],
            [claim.Token, claim.Work.Id.ToString("N"), JsonSerializer.Serialize(stored, SerializerOptions)],
            claim.Work.Id,
            cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask EnsureTransitionAsync(string script, RedisKey[] keys, RedisValue[] values, Guid retryId, CancellationToken cancellationToken)
    {
        var result = await _database.ScriptEvaluateAsync(script, keys, values).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if ((int)result != 1)
        {
            throw new InvalidOperationException($"Retry '{retryId}' is no longer claimed by this worker.");
        }
    }

    private StoredRetryWork ToStoredWork(RetryWorkItem<TContext> work) => new(
        work.Id,
        work.IdempotencyKey,
        _serializer.Serialize(work.Context),
        work.Attempt,
        work.AvailableAt,
        work.LastFailure);

    private RetryWorkItem<TContext> FromStoredWork(StoredRetryWork stored) => new(
        stored.Id,
        stored.IdempotencyKey,
        _serializer.Deserialize(stored.Payload),
        stored.Attempt,
        stored.AvailableAt,
        stored.LastFailure);

    private RedisKey DueKey => _prefix + ":due";

    private RedisKey IdempotencyKey(string idempotencyKey) => _prefix + ":idempotency:" + Encode(idempotencyKey);

    private RedisKey WorkKey(Guid retryId) => _prefix + ":work:" + retryId.ToString("N");

    private RedisKey ClaimKey(Guid retryId) => _prefix + ":claim:" + retryId.ToString("N");

    private RedisKey DeadLetterKey(Guid retryId) => _prefix + ":dead:" + retryId.ToString("N");

    private static string CreatePrefix() => $"starling:retries:v1:{Encode(typeof(TProfile).FullName!)}:{Encode(typeof(TContext).FullName!)}";

    private static string Encode(string value) => Convert.ToHexString(Encoding.UTF8.GetBytes(value));

    private static string ToScore(DateTimeOffset value) => value.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

    private static string ToMilliseconds(TimeSpan value) => Math.Ceiling(value.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);

    private sealed record StoredRetryWork(Guid Id, string IdempotencyKey, string Payload, int Attempt, DateTimeOffset AvailableAt, string? LastFailure);

    private sealed record StoredDeadLetter(StoredRetryWork Work, string Reason, DateTimeOffset FailedAt);
}
