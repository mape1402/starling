using System.Collections.Concurrent;

namespace Starling;

/// <summary>Thread-safe, process-local state storage for stateful strategies.</summary>
public sealed class InMemorySelectionStateStore : ISelectionStateStore
{
    private sealed record Entry(long Version, object Value);

    private readonly ConcurrentDictionary<SelectionStateKey, Entry> _entries = new();
    private readonly ConcurrentDictionary<SelectionStateKey, object> _gates = new();

    public ValueTask<VersionedSelectionState<TState>?> GetAsync<TState>(SelectionStateKey key, CancellationToken cancellationToken = default)
        where TState : class
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();

        lock (GetGate(key))
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                return ValueTask.FromResult<VersionedSelectionState<TState>?>(null);
            }

            if (entry.Value is not TState state)
            {
                throw new InvalidOperationException($"The state stored at '{key}' is not a {typeof(TState).FullName}.");
            }

            return ValueTask.FromResult<VersionedSelectionState<TState>?>(new VersionedSelectionState<TState>(entry.Version, state));
        }
    }

    public ValueTask<bool> TrySetAsync<TState>(SelectionStateKey key, long? expectedVersion, TState value, CancellationToken cancellationToken = default)
        where TState : class
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();

        lock (GetGate(key))
        {
            if (!_entries.TryGetValue(key, out var current))
            {
                if (expectedVersion is not null)
                {
                    return ValueTask.FromResult(false);
                }

                _entries[key] = new Entry(0, value);
                return ValueTask.FromResult(true);
            }

            if (expectedVersion != current.Version)
            {
                return ValueTask.FromResult(false);
            }

            _entries[key] = new Entry(checked(current.Version + 1), value);
            return ValueTask.FromResult(true);
        }
    }

    private object GetGate(SelectionStateKey key) => _gates.GetOrAdd(key, static _ => new object());
}
