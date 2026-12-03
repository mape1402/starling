namespace Starling.Retries.Internal;

internal sealed class RetryTelemetryPublisher(IEnumerable<IStarlingRetryTelemetrySink> sinks, TimeProvider timeProvider)
{
    private readonly IReadOnlyList<IStarlingRetryTelemetrySink> _sinks = sinks.ToArray();
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask PublishAsync(
        string profileId,
        Guid retryId,
        int attempt,
        RetryTelemetryOutcome outcome,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (_sinks.Count == 0)
        {
            return;
        }

        var telemetry = new RetryTelemetry(profileId, retryId, attempt, outcome, reason, _timeProvider.GetUtcNow());
        foreach (var sink in _sinks)
        {
            try
            {
                await sink.TrackAsync(telemetry, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Retry telemetry must not change durable retry behavior.
            }
        }
    }
}
