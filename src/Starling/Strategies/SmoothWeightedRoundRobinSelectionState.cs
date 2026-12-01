namespace Starling.Strategies;

/// <summary>Persists accumulated weights for smooth weighted round-robin selection.</summary>
public sealed record SmoothWeightedRoundRobinSelectionState(string SnapshotId, IReadOnlyDictionary<string, long> CurrentWeights);
