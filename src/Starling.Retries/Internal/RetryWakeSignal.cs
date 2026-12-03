namespace Starling.Retries.Internal;

internal sealed class RetryWakeSignal : IStarlingRetryWakeSignal, IDisposable
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void Pulse()
    {
        lock (_gate)
        {
            if (_signal.CurrentCount == 0)
            {
                _signal.Release();
            }
        }
    }

    public async ValueTask WaitAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        await _signal.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose() => _signal.Dispose();
}
