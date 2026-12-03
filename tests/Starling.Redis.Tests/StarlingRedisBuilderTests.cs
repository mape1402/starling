using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Starling.DependencyInjection;
using Starling.Redis;

namespace Starling.Redis.Tests;

public sealed class StarlingRedisBuilderTests
{
    [Fact]
    public void Use_redis_requires_a_preconfigured_connection_multiplexer()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddStarling().UseRedis());

        Assert.Equal("UseRedis requires IConnectionMultiplexer to be registered before AddStarling().UseRedis().", exception.Message);
    }

    [Fact]
    public void Use_redis_replaces_the_default_state_store_with_the_adapter()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConnectionMultiplexer>(DispatchProxy.Create<IConnectionMultiplexer, ConnectionMultiplexerProxy>());

        services.AddStarling().UseRedis();

        using var provider = services.BuildServiceProvider();
        Assert.IsType<RedisSelectionStateStore>(provider.GetRequiredService<ISelectionStateStore>());
    }

    private class ConnectionMultiplexerProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == "GetDatabase")
            {
                return DispatchProxy.Create<IDatabase, DatabaseProxy>();
            }

            throw new NotSupportedException();
        }
    }

    private class DatabaseProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException();
    }
}
