namespace Starling.Retries;

/// <summary>Receives provider-neutral retry lifecycle events.</summary>
public interface IStarlingRetryTelemetrySink
{
    ValueTask TrackAsync(RetryTelemetry telemetry, CancellationToken cancellationToken = default);
}
