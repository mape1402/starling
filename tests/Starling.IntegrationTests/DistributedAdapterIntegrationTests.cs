using CrowCast.Backends;
using CrowCast.Configuration;
using CrowCast.DependencyInjection;
using CrowCast.Diagnostics;
using CrowCast.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PangoLease.DependencyInjection;
using StackExchange.Redis;
using Starling.CrowCast;
using Starling.DependencyInjection;
using Starling.PangoLease;
using Starling.Redis;
using Starling.Strategies;

namespace Starling.IntegrationTests;

public sealed class DistributedAdapterIntegrationTests
{
    private const string RedisConnectionVariable = "STARLING_REDIS_CONNECTION";

    [Fact]
    public async Task Redis_state_store_coordinates_compare_and_set_across_independent_instances()
    {
        using var connection = await ConnectRedisAsync();
        var key = new SelectionStateKey($"integration:{Guid.NewGuid():N}", "round-robin", "team:support");
        var firstStore = new RedisSelectionStateStore(connection);
        var secondStore = new RedisSelectionStateStore(connection);

        try
        {
            Assert.True(await firstStore.TrySetAsync(key, expectedVersion: null, new CursorState(1)));
            Assert.False(await secondStore.TrySetAsync(key, expectedVersion: null, new CursorState(2)));
            Assert.True(await secondStore.TrySetAsync(key, expectedVersion: 0, new CursorState(3)));

            var state = await firstStore.GetAsync<CursorState>(key);
            Assert.NotNull(state);
            Assert.Equal(1, state.Version);
            Assert.Equal(3, state.Value.Cursor);
        }
        finally
        {
            await connection.GetDatabase().KeyDeleteAsync(CreateRedisStateKey(key));
        }
    }

    [Fact]
    public async Task Pango_lease_redis_prevents_two_service_instances_from_claiming_one_candidate_slot()
    {
        using var connection = await ConnectRedisAsync();
        var resource = $"starling:integration:capacity:{Guid.NewGuid():N}";

        await using var firstProvider = CreatePangoProvider(connection, resource);
        await using var secondProvider = CreatePangoProvider(connection, resource);
        using var firstScope = firstProvider.CreateScope();
        using var secondScope = secondProvider.CreateScope();
        var firstBalancer = firstScope.ServiceProvider.GetRequiredService<IPangoLeaseLoadBalancer<ReservationProfile, ReservationContext, string>>();
        var secondBalancer = secondScope.ServiceProvider.GetRequiredService<IPangoLeaseLoadBalancer<ReservationProfile, ReservationContext, string>>();

        var selections = await Task.WhenAll(
            firstBalancer.ReserveAsync(new ReservationContext(resource)).AsTask(),
            secondBalancer.ReserveAsync(new ReservationContext(resource)).AsTask());
        var acquired = Assert.Single(selections, static selection => selection.HasTarget);
        var rejected = Assert.Single(selections, static selection => !selection.HasTarget);

        Assert.Equal("primary", acquired.Target!.Id);
        Assert.Null(rejected.Lease);

        await acquired.DisposeAsync();

        await using var retry = await firstBalancer.ReserveAsync(new ReservationContext(resource));
        Assert.True(retry.HasTarget);
        Assert.Equal("primary", retry.Target!.Id);
    }

    [Fact]
    public async Task Crow_cast_delivers_a_starling_invalidation_through_a_running_host()
    {
        var serializer = new SystemTextJsonCrowCastMessageSerializer();
        var serializationProbe = new StarlingCandidateSetInvalidated("serialization.profile", "team:serialization");
        var deserialized = serializer.Deserialize<StarlingCandidateSetInvalidated>(serializer.Serialize(serializationProbe));
        Assert.Equal(serializationProbe, deserialized);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICrowCastBackend, LoopbackCrowCastBackend>();
        var crowCast = services.AddCrowCast(options => options.ClusterName = "starling-integration");
        crowCast.AddStarlingMessages();
        services.AddSingleton<InvalidationProbe>();
        services.AddSingleton<IStarlingCandidateSetInvalidationHandler>(provider => provider.GetRequiredService<InvalidationProbe>());
        services.AddStarling().UseCrowCast();

        await using var provider = services.BuildServiceProvider();
        using (var scope = provider.CreateScope())
        {
            Assert.Single(scope.ServiceProvider.GetServices<ICrowCastMessageHandler<StarlingCandidateSetInvalidated>>());
        }

        var hostedService = Assert.Single(provider.GetServices<IHostedService>());
        await hostedService.StartAsync(CancellationToken.None);

        try
        {
            var publisher = provider.GetRequiredService<IStarlingCandidateSetInvalidationPublisher>();
            var probe = provider.GetRequiredService<InvalidationProbe>();
            var invalidation = new StarlingCandidateSetInvalidated("integration.profile", "team:support");

            await publisher.PublishAsync(invalidation);

            var diagnostics = provider.GetRequiredService<ICrowCastDiagnostics>().GetSnapshot();
            Assert.Equal(1, diagnostics.MessagesPublished);
            Assert.Equal(1, diagnostics.MessagesReceived);
            Assert.Equal(invalidation, await probe.Next.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            await hostedService.StopAsync(CancellationToken.None);
        }
    }

    private static async ValueTask<IConnectionMultiplexer> ConnectRedisAsync()
    {
        var configuration = Environment.GetEnvironmentVariable(RedisConnectionVariable);
        if (string.IsNullOrWhiteSpace(configuration))
        {
            throw new InvalidOperationException(
                $"{RedisConnectionVariable} must point to an integration Redis instance. " +
                "For local execution, use a disposable Redis container and set the variable before running this project.");
        }

        return await ConnectionMultiplexer.ConnectAsync(configuration);
    }

    private static ServiceProvider CreatePangoProvider(IConnectionMultiplexer connection, string resource)
    {
        var services = new ServiceCollection();
        services.AddPangoLeaseRedis(connection, keyPrefix: resource);
        services.AddStarling()
            .UsePangoLease()
            .AddProfile<ReservationProfile, ReservationContext, string>()
            .UseCandidateResolver<ReservationCandidateResolver>()
            .UsePangoLeaseReservationResolver<ReservationProfile, ReservationContext, string, ReservationResolver>()
            .UseStrategy<RoundRobinStrategy<ReservationContext, string>>();

        return services.BuildServiceProvider();
    }

    private static RedisKey CreateRedisStateKey(SelectionStateKey key) =>
        "starling:selection-state:v1:" +
        Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(key.ProfileId)) + ":" +
        Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(key.Strategy)) + ":" +
        Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(key.Scope));

    private sealed record CursorState(int Cursor);

    private sealed class ReservationProfile;

    private sealed record ReservationContext(string Resource);

    private sealed class ReservationCandidateResolver : ICandidateResolver<ReservationProfile, ReservationContext, string>
    {
        public ValueTask<CandidateSet<string>> ResolveAsync(ReservationContext context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new CandidateSet<string>(context.Resource, [new Candidate<string>("primary", "Primary")]));
    }

    private sealed class ReservationResolver : IPangoLeaseCandidateReservationResolver<ReservationProfile, ReservationContext, string>
    {
        public PangoLeaseCandidateReservation Resolve(ReservationContext context, string scope, Candidate<string> candidate) =>
            new(context.Resource + ":" + candidate.Id, capacity: 1);
    }

    private sealed class InvalidationProbe : IStarlingCandidateSetInvalidationHandler
    {
        public TaskCompletionSource<StarlingCandidateSetInvalidated> Next { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask HandleAsync(StarlingCandidateSetInvalidated invalidation, CancellationToken cancellationToken = default)
        {
            Next.TrySetResult(invalidation);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class LoopbackCrowCastBackend : ICrowCastBackend
    {
        private CrowCastBackendContext? _context;

        public ValueTask StartAsync(CrowCastBackendContext context, CancellationToken cancellationToken)
        {
            _context = context;
            return ValueTask.CompletedTask;
        }

        public ValueTask PublishAsync(CrowCastMessage message, CrowCastMessageTarget target, CancellationToken cancellationToken) =>
            (_context ?? throw new InvalidOperationException("CrowCast backend has not started."))
            .NotifyAsync(new CrowCastBackendMessageReceived(message), cancellationToken);

        public ValueTask StopAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
