using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Starling.DependencyInjection;
using Starling.PangoLease;
using Starling.PangoLease.Internal;

namespace Starling.PangoLease.Tests;

public sealed class PangoLeaseAdapterTests
{
    [Fact]
    public void Default_reservation_resolver_creates_an_exclusive_stable_resource()
    {
        var resolver = new ExclusiveCandidateReservationResolver<Profile, Context, string>();

        var reservation = resolver.Resolve(new Context(), "team:support", new Candidate<string>("maria", "Maria"));

        Assert.Equal(1, reservation.Capacity);
        Assert.StartsWith("starling:capacity:v1:", reservation.Resource, StringComparison.Ordinal);
        Assert.EndsWith(":7465616D3A737570706F7274:6D61726961", reservation.Resource, StringComparison.Ordinal);
    }

    [Fact]
    public void Default_reservation_resolver_validates_scope_and_candidate()
    {
        var resolver = new ExclusiveCandidateReservationResolver<Profile, Context, string>();

        Assert.Throws<ArgumentException>(() => resolver.Resolve(new Context(), "", new Candidate<string>("maria", "Maria")));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(new Context(), "team:support", null!));
    }

    [Fact]
    public async Task Adapter_falls_back_after_a_distributed_claim_is_unavailable()
    {
        var executor = new CandidateExecutor(
            ProfileSelectionFactory.ResultFor("alpha", "team:support"),
            ProfileSelectionFactory.ResultFor("bravo", "team:support"),
            ProfileSelectionFactory.NoTargetFor("team:support"));
        var resolver = new FixedReservationResolver();
        var provider = LeaseProviderProxy.Create(null, PangoLeaseModelsTests.CreateLease().Connection);
        var balancer = new PangoLeaseLoadBalancer<Profile, Context, string>(executor, resolver, provider.Connection);

        await using var selection = await balancer.ReserveAsync(new Context());

        Assert.True(selection.HasTarget);
        Assert.Equal("bravo", selection.Target!.Id);
        Assert.Equal(["tests:alpha:slot:0", "tests:bravo:slot:0"], provider.Proxy.Resources);
        Assert.Equal(2, executor.Exclusions.Count);
        Assert.Empty(executor.Exclusions[0]);
        Assert.Equal(["alpha"], executor.Exclusions[1]);
    }

    [Fact]
    public async Task Adapter_returns_no_target_without_acquiring_a_lease()
    {
        var executor = new CandidateExecutor(ProfileSelectionFactory.NoTargetFor("team:support"));
        var provider = LeaseProviderProxy.Create(PangoLeaseModelsTests.CreateLease().Connection);
        var balancer = new PangoLeaseLoadBalancer<Profile, Context, string>(executor, new FixedReservationResolver(), provider.Connection);

        var selection = await balancer.ReserveAsync(new Context());

        Assert.False(selection.HasTarget);
        Assert.Empty(provider.Proxy.Resources);
    }

    [Fact]
    public async Task Adapter_rejects_a_null_reservation()
    {
        var executor = new CandidateExecutor(ProfileSelectionFactory.ResultFor("alpha", "team:support"));
        var provider = LeaseProviderProxy.Create();
        var balancer = new PangoLeaseLoadBalancer<Profile, Context, string>(executor, new NullReservationResolver(), provider.Connection);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await balancer.ReserveAsync(new Context()));

        Assert.Contains("returned null", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Adapter_validates_its_dependencies_when_reserving()
    {
        var noTargetExecutor = new CandidateExecutor(ProfileSelectionFactory.NoTargetFor("team:support"));
        var targetExecutor = new CandidateExecutor(ProfileSelectionFactory.ResultFor("alpha", "team:support"));
        var provider = LeaseProviderProxy.Create();

        var missingExecutor = new PangoLeaseLoadBalancer<Profile, Context, string>(null!, new FixedReservationResolver(), provider.Connection);
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await missingExecutor.ReserveAsync(new Context()));

        var missingResolver = new PangoLeaseLoadBalancer<Profile, Context, string>(noTargetExecutor, null!, provider.Connection);
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await missingResolver.ReserveAsync(new Context()));

        var missingProvider = new PangoLeaseLoadBalancer<Profile, Context, string>(targetExecutor, new FixedReservationResolver(), null!);
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await missingProvider.ReserveAsync(new Context()));
    }

    [Fact]
    public void Pango_extensions_only_connect_registered_infrastructure()
    {
        Assert.Throws<ArgumentNullException>(() => StarlingPangoLeaseBuilderExtensions.UsePangoLease(null!));
        Assert.Throws<ArgumentNullException>(() => StarlingPangoLeaseProfileBuilderExtensions.UsePangoLeaseReservationResolver<Profile, Context, string, FixedReservationResolver>(null!));

        var services = new ServiceCollection();
        var profile = services.AddStarling().AddProfile<Profile, Context, string>();
        profile.UsePangoLeaseReservationResolver<Profile, Context, string, FixedReservationResolver>(ServiceLifetime.Singleton);

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IPangoLeaseCandidateReservationResolver<Profile, Context, string>) &&
            descriptor.ImplementationType == typeof(FixedReservationResolver) &&
            descriptor.Lifetime == ServiceLifetime.Singleton);
    }

    private sealed class Profile;

    private sealed class Context;

    private sealed class CandidateExecutor(params ProfileSelection<string>[] selections)
        : IProfileSelectionExecutor<Profile, Context, string>
    {
        private readonly Queue<ProfileSelection<string>> _selections = new(selections);

        public List<string[]> Exclusions { get; } = [];

        public ValueTask<ProfileSelection<string>> SelectWithExclusionsAsync(Context context, IReadOnlySet<string>? excludedCandidateIds = null, CancellationToken cancellationToken = default)
        {
            Exclusions.Add(excludedCandidateIds?.OrderBy(static id => id, StringComparer.Ordinal).ToArray() ?? []);
            return ValueTask.FromResult(_selections.Dequeue());
        }
    }

    private sealed class FixedReservationResolver : IPangoLeaseCandidateReservationResolver<Profile, Context, string>
    {
        public PangoLeaseCandidateReservation Resolve(Context context, string scope, Candidate<string> candidate) =>
            new("tests:" + candidate.Id, 1);
    }

    private sealed class NullReservationResolver : IPangoLeaseCandidateReservationResolver<Profile, Context, string>
    {
        public PangoLeaseCandidateReservation Resolve(Context context, string scope, Candidate<string> candidate) => null!;
    }

    private class LeaseProviderProxy : DispatchProxy
    {
        private readonly Queue<global::PangoLease.IPangoLease?> _leases = [];

        public List<string> Resources { get; } = [];

        public static (global::PangoLease.IPangoLeaseProvider Connection, LeaseProviderProxy Proxy) Create(params global::PangoLease.IPangoLease?[] leases)
        {
            var connection = DispatchProxy.Create<global::PangoLease.IPangoLeaseProvider, LeaseProviderProxy>();
            var proxy = (LeaseProviderProxy)(object)connection;
            foreach (var lease in leases)
            {
                proxy._leases.Enqueue(lease);
            }

            return (connection, proxy);
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != "TryAcquireAsync")
            {
                throw new NotSupportedException(targetMethod?.Name);
            }

            Resources.Add((string)args![0]!);
            return new ValueTask<global::PangoLease.IPangoLease>(_leases.Count == 0 ? null! : _leases.Dequeue()!);
        }
    }
}

file static class ProfileSelectionFactory
{
    public static ProfileSelection<string> ResultFor(string candidateId, string scope) =>
        new(SelectionResult<string>.Selected(new Candidate<string>(candidateId, candidateId), "round-robin"), scope);

    public static ProfileSelection<string> NoTargetFor(string scope) =>
        new(SelectionResult<string>.NoTarget("round-robin", "No candidates were eligible."), scope);
}
