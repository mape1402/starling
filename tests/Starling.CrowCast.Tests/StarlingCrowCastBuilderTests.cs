using System.Reflection;
using CrowCast;
using CrowCast.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Starling.CrowCast;
using Starling.DependencyInjection;

namespace Starling.CrowCast.Tests;

public sealed class StarlingCrowCastBuilderTests
{
    [Fact]
    public void Use_crow_cast_requires_a_preconfigured_cluster()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddStarling().UseCrowCast());

        Assert.Equal("UseCrowCast requires ICrowCast to be registered before AddStarling().UseCrowCast().", exception.Message);
    }

    [Fact]
    public void Use_crow_cast_registers_only_the_starling_publisher_adapter()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICrowCast>(DispatchProxy.Create<ICrowCast, EmptyCrowCastProxy>());

        services.AddStarling().UseCrowCast();

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IStarlingCandidateSetInvalidationPublisher));
    }

    [Fact]
    public void Add_starling_messages_registers_the_stable_message_contract()
    {
        var services = new ServiceCollection();
        var builder = services.AddCrowCast();

        builder.AddStarlingMessages();

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType.FullName == "CrowCast.Internal.CrowCastMessageContractRegistration" &&
            string.Equals(
                descriptor.ImplementationInstance?.GetType().GetProperty("MessageType")?.GetValue(descriptor.ImplementationInstance) as string,
                StarlingCrowCastBuilderExtensions.CandidateSetInvalidatedMessageType,
                StringComparison.Ordinal));
    }

    private class EmptyCrowCastProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException();
    }
}
