using CrowCast.Configuration;

namespace Starling.Retries;

/// <summary>Registers Starling retry messages on a previously configured CrowCast builder.</summary>
public static class StarlingRetryCrowCastBuilderExtensions
{
    /// <summary>Wire identifier for advisory retry-scheduled wake notifications.</summary>
    public const string RetryScheduledMessageType = "starling.retry.scheduled.v1";

    /// <summary>Adds the advisory message handler that wakes local retry workers.</summary>
    public static CrowCastBuilder AddStarlingRetryMessages(this CrowCastBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddMessageHandler<StarlingRetryScheduled, RetryScheduledMessageHandler>(RetryScheduledMessageType);
    }
}
