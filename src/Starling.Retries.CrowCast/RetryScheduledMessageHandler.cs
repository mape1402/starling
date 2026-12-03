using CrowCast.Messaging;

namespace Starling.Retries;

/// <summary>Turns an advisory peer notification into a local worker wake signal.</summary>
public sealed class RetryScheduledMessageHandler(IStarlingRetryWakeSignal wakeSignal)
    : ICrowCastMessageHandler<StarlingRetryScheduled>
{
    public ValueTask HandleAsync(
        CrowCastMessageContext<StarlingRetryScheduled> context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        wakeSignal.Pulse();
        return ValueTask.CompletedTask;
    }
}
