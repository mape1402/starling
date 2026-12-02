using Microsoft.Extensions.DependencyInjection;
using Starling.DependencyInjection;

namespace Starling.DependencyInjection.Tests;

public sealed class StarlingBuilderTests
{
    [Fact]
    public void Builder_rejects_a_null_service_collection()
    {
        Assert.Throws<ArgumentNullException>(() => new StarlingBuilder(null!));
    }

    [Fact]
    public void State_store_override_replaces_all_existing_state_store_registrations()
    {
        var services = new ServiceCollection();
        var builder = services.AddStarling();
        services.AddSingleton<ISelectionStateStore, SecondaryStateStore>();

        builder.UseStateStore<CustomStateStore>();

        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ISelectionStateStore));
        using var provider = services.BuildServiceProvider();
        Assert.IsType<CustomStateStore>(provider.GetRequiredService<ISelectionStateStore>());
    }

    [Fact]
    public void Add_starling_preserves_an_explicit_state_store_registration()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISelectionStateStore, CustomStateStore>();

        services.AddStarling();

        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ISelectionStateStore));
    }

    [Fact]
    public void Add_starling_preserves_an_explicit_random_source_registration()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRandomSource, FixedRandomSource>();

        services.AddStarling();

        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IRandomSource));
        using var provider = services.BuildServiceProvider();
        Assert.IsType<FixedRandomSource>(provider.GetRequiredService<IRandomSource>());
    }

    [Fact]
    public void Add_starling_registers_the_default_random_source()
    {
        var services = new ServiceCollection();

        services.AddStarling();

        using var provider = services.BuildServiceProvider();
        Assert.IsType<SystemRandomSource>(provider.GetRequiredService<IRandomSource>());
    }

    [Fact]
    public void Module_configuration_is_applied_once_to_the_builder()
    {
        var services = new ServiceCollection();

        services.AddStarling().AddModule<MarkerModule>();

        using var provider = services.BuildServiceProvider();
        Assert.IsType<Marker>(provider.GetRequiredService<Marker>());
    }

    [Fact]
    public void Add_module_rejects_a_null_builder()
    {
        Assert.Throws<ArgumentNullException>(() => StarlingServiceCollectionExtensions.AddModule<MarkerModule>(null!));
    }

    private sealed class MarkerModule : IStarlingModule
    {
        public void Configure(IStarlingBuilder builder) => builder.Services.AddSingleton<Marker>();
    }

    private sealed class Marker;

    private class CustomStateStore : ISelectionStateStore
    {
        public ValueTask<VersionedSelectionState<TState>?> GetAsync<TState>(SelectionStateKey key, CancellationToken cancellationToken = default)
            where TState : class => ValueTask.FromResult<VersionedSelectionState<TState>?>(null);

        public ValueTask<bool> TrySetAsync<TState>(SelectionStateKey key, long? expectedVersion, TState value, CancellationToken cancellationToken = default)
            where TState : class => ValueTask.FromResult(true);
    }

    private sealed class SecondaryStateStore : CustomStateStore;

    private sealed class FixedRandomSource : IRandomSource
    {
        public int NextInt32(int maxExclusive) => 0;

        public long NextInt64(long maxExclusive) => 0;
    }
}
