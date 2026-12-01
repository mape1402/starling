namespace Starling;

/// <summary>Provides optimistic-concurrency state for stateful selection strategies.</summary>
public interface ISelectionStateStore
{
    ValueTask<VersionedSelectionState<TState>?> GetAsync<TState>(SelectionStateKey key, CancellationToken cancellationToken = default)
        where TState : class;

    ValueTask<bool> TrySetAsync<TState>(SelectionStateKey key, long? expectedVersion, TState value, CancellationToken cancellationToken = default)
        where TState : class;
}
