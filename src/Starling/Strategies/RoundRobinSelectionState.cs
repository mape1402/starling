namespace Starling.Strategies;

/// <summary>Persists the next index for a round-robin candidate snapshot.</summary>
public sealed record RoundRobinSelectionState(string SnapshotId, int NextIndex);
