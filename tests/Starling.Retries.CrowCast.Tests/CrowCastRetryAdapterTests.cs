using System.Reflection;
using CrowCast;
using CrowCast.DependencyInjection;
using CrowCast.Membership;
using CrowCast.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Starling.DependencyInjection;
using Starling.Retries;

namespace Starling.Retries.CrowCast.Tests;

public sealed class CrowCastRetryAdapterTests
{
    [Fact]
    public void Builder_requires_a_preconfigured_crow_cast_connection()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddStarling().WithRetries(retries => retries.UseCrowCast()));

        Assert.Contains("ICrowCast", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Message_builder_registers_the_wire_contract_and_message_exposes_all_values()
    {
        Assert.Throws<ArgumentNullException>(() => StarlingRetryCrowCastBuilderExtensions.AddStarlingRetryMessages(null!));
        var services = new ServiceCollection();
        services.AddCrowCast().AddStarlingRetryMessages();
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType.FullName == "CrowCast.Internal.CrowCastMessageContractRegistration" &&
            string.Equals(descriptor.ImplementationInstance?.GetType().GetProperty("MessageType")?.GetValue(descriptor.ImplementationInstance) as string,
                StarlingRetryCrowCastBuilderExtensions.RetryScheduledMessageType,
                StringComparison.Ordinal));

        var scheduled = new StarlingRetryScheduled("profile", Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        Assert.Equal("profile", scheduled.ProfileId);
        Assert.NotEqual(Guid.Empty, scheduled.RetryId);
        Assert.Equal(DateTimeOffset.UnixEpoch, scheduled.AvailableAt);
    }

    [Fact]
    public async Task Publisher_sends_an_advisory_message_and_handler_wakes_local_workers()
    {
        var connection = DispatchProxy.Create<global::CrowCast.ICrowCast, CrowCastProxy>();
        var proxy = (CrowCastProxy)(object)connection;
        var services = new ServiceCollection();
        services.AddSingleton(connection);
        services.AddStarling().WithRetries(retries => retries.UseCrowCast());

        using var provider = services.BuildServiceProvider();
        var publisher = provider.GetRequiredService<IStarlingRetryNotificationPublisher>();
        var signal = provider.GetRequiredService<IStarlingRetryWakeSignal>();
        var wake = signal.WaitAsync(TimeSpan.FromSeconds(1)).AsTask();
        var retryId = Guid.NewGuid();
        await publisher.PublishScheduledAsync("profile", retryId, DateTimeOffset.UnixEpoch);

        Assert.Equal(retryId, proxy.Published!.RetryId);
        await new RetryScheduledMessageHandler(signal).HandleAsync(CreateContext(proxy.Published, connection), CancellationToken.None);
        await wake;
    }

    [Fact]
    public async Task Message_and_handler_validate_their_inputs_and_cancellation()
    {
        Assert.Throws<ArgumentException>(() => new StarlingRetryScheduled("", Guid.NewGuid(), DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => new StarlingRetryScheduled("profile", Guid.Empty, DateTimeOffset.UtcNow));
        var connection = DispatchProxy.Create<global::CrowCast.ICrowCast, CrowCastProxy>();
        var publisher = new CrowCastRetryNotificationPublisher(connection);
        await Assert.ThrowsAsync<ArgumentException>(async () => await publisher.PublishScheduledAsync("", Guid.NewGuid(), DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<ArgumentException>(async () => await publisher.PublishScheduledAsync("profile", Guid.Empty, DateTimeOffset.UtcNow));

        var signal = new SignalProbe();
        var handler = new RetryScheduledMessageHandler(signal);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await handler.HandleAsync(null!, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await handler.HandleAsync(CreateContext(new StarlingRetryScheduled("profile", Guid.NewGuid(), DateTimeOffset.UtcNow), connection), cancellation.Token));
        Assert.False(signal.Pulsed);
    }

    private static CrowCastMessageContext<StarlingRetryScheduled> CreateContext(StarlingRetryScheduled message, global::CrowCast.ICrowCast connection)
    {
        var node = new CrowCastNodeIdentity(new CrowCastNodeId(Guid.NewGuid()), new CrowCastNodeGeneration(Guid.NewGuid()));
        var envelope = new CrowCastMessage(
            new CrowCastMessageId(Guid.NewGuid()),
            StarlingRetryCrowCastBuilderExtensions.RetryScheduledMessageType,
            ReadOnlyMemory<byte>.Empty,
            DateTimeOffset.UtcNow,
            new Dictionary<string, string>(),
            node);
        return new CrowCastMessageContext<StarlingRetryScheduled>(message, envelope, DateTimeOffset.UtcNow, connection);
    }

    private sealed class SignalProbe : IStarlingRetryWakeSignal
    {
        public bool Pulsed { get; private set; }

        public void Pulse() => Pulsed = true;

        public ValueTask WaitAsync(TimeSpan timeout, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }

    private class CrowCastProxy : DispatchProxy
    {
        public StarlingRetryScheduled? Published { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == "PublishToAllAsync")
            {
                Published = args![0] as StarlingRetryScheduled;
                return ValueTask.CompletedTask;
            }

            throw new NotSupportedException(targetMethod?.Name);
        }
    }
}
