namespace Starling.Retries;

/// <summary>Wakes local retry workers after new work becomes available.</summary>
public interface IStarlingRetryWakeSignal
{
    void Pulse();

    ValueTask WaitAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
}
