using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Starling.DependencyInjection;

/// <summary>Adds Redis-backed Starling state using a previously configured Redis connection.</summary>
public static class StarlingRedisBuilderExtensions
{
    public static IStarlingBuilder UseRedis(this IStarlingBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(IConnectionMultiplexer)))
        {
            throw new InvalidOperationException("UseRedis requires IConnectionMultiplexer to be registered before AddStarling().UseRedis().");
        }

        return builder.UseStateStore<Starling.Redis.RedisSelectionStateStore>();
    }
}
