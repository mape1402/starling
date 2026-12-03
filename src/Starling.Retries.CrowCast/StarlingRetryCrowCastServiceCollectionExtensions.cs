using Microsoft.Extensions.DependencyInjection;

namespace Starling.Retries;

/// <summary>Uses CrowCast to notify peer retry workers after scheduling durable work.</summary>
public static class StarlingRetryCrowCastServiceCollectionExtensions
{
    /// <summary>Publishes advisory retry wake notifications through a previously configured CrowCast cluster.</summary>
    public static IStarlingRetryBuilder UseCrowCast(this IStarlingRetryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(global::CrowCast.ICrowCast)))
        {
            throw new InvalidOperationException("UseCrowCast requires ICrowCast to be registered before AddStarling().WithRetries(retries => retries.UseCrowCast()).");
        }

        RemovePublishers(builder.Services);
        builder.Services.AddSingleton<IStarlingRetryNotificationPublisher, CrowCastRetryNotificationPublisher>();
        return builder;
    }

    private static void RemovePublishers(IServiceCollection services)
    {
        for (var index = services.Count - 1; index >= 0; index--)
        {
            if (services[index].ServiceType == typeof(IStarlingRetryNotificationPublisher))
            {
                services.RemoveAt(index);
            }
        }
    }
}
