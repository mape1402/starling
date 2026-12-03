using Microsoft.Extensions.DependencyInjection;
using PangoLease.DependencyInjection;
using Starling.DependencyInjection;
using Starling.PangoLease;
using Starling.Strategies;

namespace Starling.PangoLease.Tests;

public sealed class PangoLeaseLoadBalancerTests
{
    [Fact]
    public async Task Reserved_selections_fall_back_when_a_candidate_has_no_available_capacity()
    {
        var services = new ServiceCollection();
        services.AddPangoLeaseLocal();
        services.AddStarling()
            .UsePangoLease()
            .AddProfile<AssignTicket, Ticket, Collaborator>()
            .UseCandidateResolver<CollaboratorResolver>()
            .UseStrategy<RoundRobinStrategy<Ticket, Collaborator>>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var balancer = scope.ServiceProvider.GetRequiredService<IPangoLeaseLoadBalancer<AssignTicket, Ticket, Collaborator>>();

        await using var first = await balancer.ReserveAsync(new Ticket("support"));
        await using var second = await balancer.ReserveAsync(new Ticket("support"));
        var third = await balancer.ReserveAsync(new Ticket("support"));

        Assert.Equal("alpha", first.Target!.Id);
        Assert.Equal("bravo", second.Target!.Id);
        Assert.True(first.FencingToken > 0);
        Assert.False(third.HasTarget);
        Assert.Equal("No eligible candidates were available.", third.Result.Reason);
    }

    [Fact]
    public async Task Custom_reservation_resolver_can_expose_multiple_candidate_slots()
    {
        var services = new ServiceCollection();
        services.AddPangoLeaseLocal();
        services.AddStarling()
            .UsePangoLease()
            .AddProfile<AssignTicket, Ticket, Collaborator>()
            .UseCandidateResolver<SingleCollaboratorResolver>()
            .UsePangoLeaseReservationResolver<AssignTicket, Ticket, Collaborator, CapacityResolver>()
            .UseStrategy<RoundRobinStrategy<Ticket, Collaborator>>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var balancer = scope.ServiceProvider.GetRequiredService<IPangoLeaseLoadBalancer<AssignTicket, Ticket, Collaborator>>();

        await using var first = await balancer.ReserveAsync(new Ticket("support"));
        await using var second = await balancer.ReserveAsync(new Ticket("support"));
        var third = await balancer.ReserveAsync(new Ticket("support"));

        Assert.True(first.HasTarget);
        Assert.True(second.HasTarget);
        Assert.False(third.HasTarget);
    }

    [Fact]
    public void Use_pango_lease_requires_a_preconfigured_provider()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddStarling().UsePangoLease());

        Assert.Equal("UsePangoLease requires IPangoLeaseProvider to be registered before AddStarling().UsePangoLease().", exception.Message);
    }

    private sealed class AssignTicket;

    private sealed record Ticket(string Team);

    private sealed record Collaborator(string Name);

    private sealed class CollaboratorResolver : ICandidateResolver<AssignTicket, Ticket, Collaborator>
    {
        public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new CandidateSet<Collaborator>("team:" + context.Team,
            [
                new Candidate<Collaborator>("alpha", new Collaborator("Alpha")),
                new Candidate<Collaborator>("bravo", new Collaborator("Bravo"))
            ]));
    }

    private sealed class SingleCollaboratorResolver : ICandidateResolver<AssignTicket, Ticket, Collaborator>
    {
        public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new CandidateSet<Collaborator>("team:" + context.Team,
            [new Candidate<Collaborator>("alpha", new Collaborator("Alpha"))]));
    }

    private sealed class CapacityResolver : IPangoLeaseCandidateReservationResolver<AssignTicket, Ticket, Collaborator>
    {
        public PangoLeaseCandidateReservation Resolve(Ticket context, string scope, Candidate<Collaborator> candidate) =>
            new PangoLeaseCandidateReservation("tests:" + scope + ":" + candidate.Id, capacity: 2);
    }
}
