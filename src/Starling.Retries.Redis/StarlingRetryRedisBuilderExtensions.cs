using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Starling.Retries;

/// <summary>Adds Redis-backed durable retry storage using a previously registered Redis connection.</summary>
public static class StarlingRetryRedisBuilderExtensions
{
    /// <summary>Uses Redis for durable retry scheduling, idempotency and cross-instance claims.</summary>
    public static IStarlingRetryBuilder UseRedis(this IStarlingRetryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(IConnectionMultiplexer)))
        {
            throw new InvalidOperationException("UseRedis requires IConnectionMultiplexer to be registered before AddStarling().WithRetries(retries => retries.UseRedis()).");
        }

        RemoveStores(builder.Services);
        // The store is scoped so a profile-scoped payload serializer is never
        // captured by a singleton adapter. Durable state lives in Redis, not
        // in the store instance, so scope-local instances remain safe across
        // workers and processes.
        builder.Services.AddScoped(typeof(IStarlingRetryStore<,>), typeof(RedisRetryStore<,>));
        return builder;
    }

    private static void RemoveStores(IServiceCollection services)
    {
        for (var index = services.Count - 1; index >= 0; index--)
        {
            if (services[index].ServiceType == typeof(IStarlingRetryStore<,>))
            {
                services.RemoveAt(index);
            }
        }
    }
}
