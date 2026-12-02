using System.Threading.Channels;

namespace Starling.Samples.Dashboard.Infrastructure;

/// <summary>Projects provider-neutral Starling telemetry into a bounded, browser-safe map snapshot.</summary>
public sealed class BalanceMapStore
{
    private static readonly TimeSpan StaleCandidateRetention = TimeSpan.FromSeconds(20);
    private readonly object _sync = new();
    private readonly Dictionary<string, ProfileProjection> _profiles = new(StringComparer.Ordinal);
    private readonly HashSet<ChannelWriter<BalanceMapSnapshot>> _subscribers = [];
    private long _revision;

    public void Record<TContext, TCandidate>(SelectionTelemetry<TContext, TCandidate> telemetry)
    {
        ArgumentNullException.ThrowIfNull(telemetry);

        lock (_sync)
        {
            var profile = GetOrCreate(_profiles, telemetry.ProfileId, static id => new ProfileProjection(id));
            var scope = GetOrCreate(profile.Scopes, telemetry.Scope, static id => new ScopeProjection(id));
            var supplied = telemetry.Request.CandidateSet.Candidates;
            var suppliedIds = new HashSet<string>(supplied.Select(candidate => candidate.Id), StringComparer.Ordinal);
            var eligible = telemetry.EligibleCandidates.ToDictionary(candidate => candidate.Candidate.Id, StringComparer.Ordinal);

            foreach (var candidate in scope.Candidates.Values.Where(candidate => !suppliedIds.Contains(candidate.Id)))
            {
                candidate.Status = "stale";
            }

            foreach (var candidate in supplied)
            {
                var projection = GetOrCreate(scope.Candidates, candidate.Id, static id => new CandidateProjection(id));
                projection.BaseWeight = candidate.BaseWeight;
                projection.BasePriority = candidate.BasePriority;
                projection.LastSeen = telemetry.CompletedAt;

                if (eligible.TryGetValue(candidate.Id, out var evaluated))
                {
                    projection.Status = "eligible";
                    projection.EffectiveWeight = evaluated.EffectiveWeight;
                    projection.EffectivePriority = evaluated.EffectivePriority;
                    projection.ActiveAssignments = evaluated.Metrics.ActiveAssignments;
                    projection.Load = evaluated.Metrics.Load;
                    projection.LatencyMilliseconds = evaluated.Metrics.LatencyMilliseconds;
                    projection.ErrorRate = evaluated.Metrics.ErrorRate;
                }
                else
                {
                    projection.Status = "filtered";
                    projection.EffectiveWeight = candidate.BaseWeight;
                    projection.EffectivePriority = candidate.BasePriority;
                }
            }

            scope.Strategy = telemetry.Strategy;
            scope.SnapshotId = telemetry.SnapshotId;
            scope.SelectionCount++;
            profile.SelectionCount++;

            switch (telemetry.Outcome)
            {
                case SelectionTelemetryOutcome.Selected:
                    if (telemetry.SelectedCandidateId is { } selectedId && scope.Candidates.TryGetValue(selectedId, out var selected))
                    {
                        selected.SelectionCount++;
                        selected.LastSelectedAt = telemetry.CompletedAt;
                    }

                    break;
                case SelectionTelemetryOutcome.NoTarget:
                    profile.NoTargetCount++;
                    break;
                case SelectionTelemetryOutcome.Faulted:
                case SelectionTelemetryOutcome.Cancelled:
                    profile.FaultedCount++;
                    break;
            }

            Prune(telemetry.CompletedAt);
        }
    }

    public BalanceMapSubscription Subscribe()
    {
        var channel = Channel.CreateBounded<BalanceMapSnapshot>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        lock (_sync)
        {
            _subscribers.Add(channel.Writer);
            channel.Writer.TryWrite(CreateSnapshotUnsafe(DateTimeOffset.UtcNow));
        }

        return new BalanceMapSubscription(channel.Reader, () => RemoveSubscriber(channel.Writer));
    }

    public BalanceMapSnapshot CreateSnapshot()
    {
        lock (_sync)
        {
            return CreateSnapshotUnsafe(DateTimeOffset.UtcNow);
        }
    }

    public void Publish()
    {
        lock (_sync)
        {
            var snapshot = CreateSnapshotUnsafe(DateTimeOffset.UtcNow);
            foreach (var subscriber in _subscribers)
            {
                subscriber.TryWrite(snapshot);
            }
        }
    }

    private static TValue GetOrCreate<TKey, TValue>(Dictionary<TKey, TValue> items, TKey key, Func<TKey, TValue> factory)
        where TKey : notnull
    {
        if (!items.TryGetValue(key, out var item))
        {
            item = factory(key);
            items.Add(key, item);
        }

        return item;
    }

    private void RemoveSubscriber(ChannelWriter<BalanceMapSnapshot> subscriber)
    {
        lock (_sync)
        {
            _subscribers.Remove(subscriber);
            subscriber.TryComplete();
        }
    }

    private BalanceMapSnapshot CreateSnapshotUnsafe(DateTimeOffset now)
    {
        Prune(now);
        var profiles = _profiles.Values
            .OrderBy(profile => profile.Id, StringComparer.Ordinal)
            .Select(profile => new BalanceProfileSnapshot(
                profile.Id,
                profile.SelectionCount,
                profile.NoTargetCount,
                profile.FaultedCount,
                profile.Scopes.Values
                    .OrderBy(scope => scope.Id, StringComparer.Ordinal)
                    .Select(scope => new BalanceScopeSnapshot(
                        scope.Id,
                        scope.Strategy,
                        scope.SnapshotId,
                        scope.SelectionCount,
                        scope.Candidates.Values
                            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
                            .Select(candidate => new BalanceCandidateSnapshot(
                                candidate.Id,
                                candidate.Status,
                                candidate.BaseWeight,
                                candidate.BasePriority,
                                candidate.EffectiveWeight,
                                candidate.EffectivePriority,
                                candidate.ActiveAssignments,
                                candidate.Load,
                                candidate.LatencyMilliseconds,
                                candidate.ErrorRate,
                                candidate.SelectionCount,
                                candidate.LastSeen,
                                candidate.LastSelectedAt))
                            .ToArray()))
                    .ToArray()))
            .ToArray();

        return new BalanceMapSnapshot(now, ++_revision, profiles);
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var profile in _profiles.Values)
        {
            foreach (var scope in profile.Scopes.Values)
            {
                var expired = scope.Candidates.Values
                    .Where(candidate => candidate.Status == "stale" && now - candidate.LastSeen > StaleCandidateRetention)
                    .Select(candidate => candidate.Id)
                    .ToArray();

                foreach (var candidateId in expired)
                {
                    scope.Candidates.Remove(candidateId);
                }
            }
        }
    }

    private sealed class ProfileProjection(string id)
    {
        public string Id { get; } = id;
        public long SelectionCount { get; set; }
        public long NoTargetCount { get; set; }
        public long FaultedCount { get; set; }
        public Dictionary<string, ScopeProjection> Scopes { get; } = new(StringComparer.Ordinal);
    }

    private sealed class ScopeProjection(string id)
    {
        public string Id { get; } = id;
        public string Strategy { get; set; } = "waiting";
        public string? SnapshotId { get; set; }
        public long SelectionCount { get; set; }
        public Dictionary<string, CandidateProjection> Candidates { get; } = new(StringComparer.Ordinal);
    }

    private sealed class CandidateProjection(string id)
    {
        public string Id { get; } = id;
        public string Status { get; set; } = "stale";
        public int BaseWeight { get; set; } = 1;
        public int BasePriority { get; set; }
        public int EffectiveWeight { get; set; } = 1;
        public int EffectivePriority { get; set; }
        public int ActiveAssignments { get; set; }
        public double Load { get; set; }
        public double LatencyMilliseconds { get; set; }
        public double ErrorRate { get; set; }
        public long SelectionCount { get; set; }
        public DateTimeOffset LastSeen { get; set; }
        public DateTimeOffset? LastSelectedAt { get; set; }
    }
}

public sealed class BalanceMapSubscription(ChannelReader<BalanceMapSnapshot> reader, Action dispose) : IDisposable
{
    private readonly Action _dispose = dispose;

    public ChannelReader<BalanceMapSnapshot> Reader { get; } = reader;

    public void Dispose() => _dispose();
}

public sealed record BalanceMapSnapshot(DateTimeOffset GeneratedAt, long Revision, IReadOnlyList<BalanceProfileSnapshot> Profiles);

public sealed record BalanceProfileSnapshot(string ProfileId, long SelectionCount, long NoTargetCount, long FaultedCount, IReadOnlyList<BalanceScopeSnapshot> Scopes);

public sealed record BalanceScopeSnapshot(string Scope, string Strategy, string? SnapshotId, long SelectionCount, IReadOnlyList<BalanceCandidateSnapshot> Candidates);

public sealed record BalanceCandidateSnapshot(
    string Id,
    string Status,
    int BaseWeight,
    int BasePriority,
    int EffectiveWeight,
    int EffectivePriority,
    int ActiveAssignments,
    double Load,
    double LatencyMilliseconds,
    double ErrorRate,
    long SelectionCount,
    DateTimeOffset LastSeen,
    DateTimeOffset? LastSelectedAt);
