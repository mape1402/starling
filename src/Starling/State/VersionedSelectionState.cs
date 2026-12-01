namespace Starling;

/// <summary>Associates a state value with an optimistic-concurrency version.</summary>
public sealed record VersionedSelectionState<TState>(long Version, TState Value)
    where TState : class;
