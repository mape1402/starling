using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using Starling.DependencyInjection;
using Starling.Strategies;

namespace Starling.FunctionalTests;

public sealed class TicketAssignmentWorkflowTests
{
    [Fact]
    public async Task Concurrent_ticket_assignments_are_distributed_by_capacity()
    {
        var services = new ServiceCollection();
        services.AddStarling().AddModule<TicketingModule>();

        using var provider = services.BuildServiceProvider();
        var assignments = await Task.WhenAll(Enumerable.Range(0, 60).Select(index => AssignAsync(provider, new Ticket($"T-{index:D3}", "support", "billing"))));

        Assert.Equal(40, assignments.Count(assignment => assignment.CollaboratorId == "maria"));
        Assert.Equal(20, assignments.Count(assignment => assignment.CollaboratorId == "diego"));
        Assert.All(assignments, assignment => Assert.Equal("smooth-weighted-round-robin", assignment.Strategy));
    }

    [Fact]
    public async Task Ineligible_ticket_returns_a_controlled_unassigned_outcome()
    {
        var services = new ServiceCollection();
        services.AddStarling().AddModule<TicketingModule>();

        using var provider = services.BuildServiceProvider();
        var assignment = await AssignAsync(provider, new Ticket("T-404", "support", "legal"));

        Assert.Null(assignment.CollaboratorId);
        Assert.Equal("No eligible candidates were available.", assignment.Reason);
    }

    [Fact]
    public async Task Sticky_routing_keeps_the_same_ticket_key_on_the_same_collaborator()
    {
        var services = new ServiceCollection();
        services.AddStarling().AddModule<TicketingModule>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var balancer = scope.ServiceProvider.GetRequiredService<ILoadBalancer<RouteStickyTicket, Ticket, Collaborator>>();
        var ticket = new Ticket("T-sticky", "support", "billing");

        var first = await balancer.SelectAsync(ticket);
        var second = await balancer.SelectAsync(ticket);

        Assert.True(first.HasTarget);
        Assert.Equal(first.Target!.Id, second.Target!.Id);
        Assert.Equal("rendezvous-hash", first.Strategy);
    }

    [Fact]
    public async Task Health_aware_routing_uses_live_application_metrics()
    {
        var services = new ServiceCollection();
        services.AddStarling().AddModule<TicketingModule>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var balancer = scope.ServiceProvider.GetRequiredService<ILoadBalancer<RouteHealthyTicket, Ticket, Collaborator>>();

        var selection = await balancer.SelectAsync(new Ticket("T-health", "support", "billing"));

        Assert.Equal("diego", selection.Target!.Id);
        Assert.Equal("adaptive-least-load", selection.Strategy);
    }

    [Fact]
    public async Task Priority_failover_moves_to_the_next_eligible_collaborator()
    {
        var services = new ServiceCollection();
        services.AddStarling().AddModule<TicketingModule>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var balancer = scope.ServiceProvider.GetRequiredService<ILoadBalancer<RoutePriorityTicket, Ticket, Collaborator>>();

        var primary = await balancer.SelectAsync(new Ticket("T-primary", "support", "billing"));
        var fallback = await balancer.SelectAsync(new Ticket("T-fallback", "support", "billing", true));

        Assert.Equal("maria", primary.Target!.Id);
        Assert.Equal("diego", fallback.Target!.Id);
        Assert.Equal("priority-failover", fallback.Strategy);
    }

    [Fact]
    public async Task Ticket_assignment_emits_a_provider_neutral_telemetry_event()
    {
        var services = new ServiceCollection();
        services.AddStarling().AddModule<TicketingModule>();

        using var provider = services.BuildServiceProvider();
        var probe = provider.GetRequiredService<TelemetryProbe>();

        await AssignAsync(provider, new Ticket("T-telemetry", "support", "billing"));

        var telemetry = Assert.Single(probe.Events);
        Assert.Equal(SelectionTelemetryOutcome.Selected, telemetry.Outcome);
        Assert.Equal("smooth-weighted-round-robin", telemetry.Strategy);
        Assert.Equal("maria", telemetry.SelectedCandidateId);
        Assert.Equal(2, telemetry.EligibleCandidateCount);
    }

    private static async Task<TicketAssignment> AssignAsync(ServiceProvider provider, Ticket ticket)
    {
        using var scope = provider.CreateScope();
        var workflow = scope.ServiceProvider.GetRequiredService<TicketAssignmentWorkflow>();
        return await workflow.AssignAsync(ticket);
    }

    private sealed class TicketingModule : IStarlingModule
    {
        public void Configure(IStarlingBuilder builder)
        {
            builder.Services.AddSingleton<CollaboratorDirectory>();
            builder.Services.AddSingleton<TelemetryProbe>();
            builder.Services.AddScoped<TicketAssignmentWorkflow>();

            builder.AddProfile<AssignTicketToCollaborator, Ticket, Collaborator>()
                .UseCandidateResolver<CollaboratorCandidateResolver<AssignTicketToCollaborator>>()
                .AddEligibilityResolver<CollaboratorEligibilityResolver<AssignTicketToCollaborator>>()
                .AddTelemetrySink<TicketTelemetrySink>()
                .UseStrategy<SmoothWeightedRoundRobinStrategy<Ticket, Collaborator>>();

            builder.AddProfile<RouteStickyTicket, Ticket, Collaborator>()
                .UseCandidateResolver<CollaboratorCandidateResolver<RouteStickyTicket>>()
                .AddEligibilityResolver<CollaboratorEligibilityResolver<RouteStickyTicket>>()
                .UseSelectionKeyResolver<TicketSelectionKeyResolver<RouteStickyTicket>>()
                .UseStrategy<RendezvousHashStrategy<Ticket, Collaborator>>();

            builder.AddProfile<RouteHealthyTicket, Ticket, Collaborator>()
                .UseCandidateResolver<CollaboratorCandidateResolver<RouteHealthyTicket>>()
                .AddEligibilityResolver<CollaboratorEligibilityResolver<RouteHealthyTicket>>()
                .UseMetricsResolver<CollaboratorMetricsResolver<RouteHealthyTicket>>()
                .UseStrategy<AdaptiveLeastLoadStrategy<Ticket, Collaborator>>();

            builder.AddProfile<RoutePriorityTicket, Ticket, Collaborator>()
                .UseCandidateResolver<CollaboratorCandidateResolver<RoutePriorityTicket>>()
                .AddEligibilityResolver<PriorityCollaboratorEligibilityResolver>()
                .UseStrategy<PriorityFailoverStrategy<Ticket, Collaborator>>();
        }
    }

    private sealed class TicketAssignmentWorkflow(ILoadBalancer<AssignTicketToCollaborator, Ticket, Collaborator> balancer)
    {
        public async Task<TicketAssignment> AssignAsync(Ticket ticket)
        {
            var selection = await balancer.SelectAsync(ticket);

            return selection.HasTarget
                ? new TicketAssignment(ticket.Id, selection.Target!.Value.Id, selection.Strategy, null)
                : new TicketAssignment(ticket.Id, null, selection.Strategy, selection.Reason);
        }
    }

    private sealed class AssignTicketToCollaborator;

    private sealed class RouteStickyTicket;

    private sealed class RouteHealthyTicket;

    private sealed class RoutePriorityTicket;

    private sealed record Ticket(string Id, string TeamId, string Category, bool IsPrimaryUnavailable = false);

    private sealed record Collaborator(string Id, bool IsActive, int Capacity, IReadOnlySet<string> Skills);

    private sealed record TicketAssignment(string TicketId, string? CollaboratorId, string Strategy, string? Reason);

    private sealed class CollaboratorDirectory
    {
        public IReadOnlyList<Collaborator> FindByTeam(string teamId) =>
        [
            new Collaborator("maria", true, 2, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing", "support" }),
            new Collaborator("diego", true, 1, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing" }),
            new Collaborator("lucia", false, 3, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing", "support" })
        ];
    }

    private sealed class CollaboratorCandidateResolver<TProfile>(CollaboratorDirectory directory) : ICandidateResolver<TProfile, Ticket, Collaborator>
    {
        public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default)
        {
            var candidates = directory.FindByTeam(context.TeamId)
                .Select(collaborator => new Candidate<Collaborator>(collaborator.Id, collaborator, collaborator.Capacity, collaborator.Id == "maria" ? 0 : 1));

            return ValueTask.FromResult(new CandidateSet<Collaborator>($"team:{context.TeamId}", candidates));
        }
    }

    private sealed class CollaboratorEligibilityResolver<TProfile> : IProfileCandidateEligibility<TProfile, Ticket, Collaborator>
    {
        public bool IsEligible(Ticket context, Candidate<Collaborator> candidate) =>
            candidate.Value.IsActive && candidate.Value.Skills.Contains(context.Category);
    }

    private sealed class PriorityCollaboratorEligibilityResolver : IProfileCandidateEligibility<RoutePriorityTicket, Ticket, Collaborator>
    {
        public bool IsEligible(Ticket context, Candidate<Collaborator> candidate) =>
            candidate.Value.IsActive && candidate.Value.Skills.Contains(context.Category) && (!context.IsPrimaryUnavailable || candidate.Id != "maria");
    }

    private sealed class TicketSelectionKeyResolver<TProfile> : IProfileSelectionKeyResolver<TProfile, Ticket, Collaborator>
    {
        public string Resolve(Ticket context, CandidateSet<Collaborator> candidateSet) => context.Id;
    }

    private sealed class CollaboratorMetricsResolver<TProfile> : IProfileCandidateMetricsResolver<TProfile, Ticket, Collaborator>
    {
        public CandidateMetrics GetMetrics(Ticket context, Candidate<Collaborator> candidate) => candidate.Id switch
        {
            "maria" => new CandidateMetrics(activeAssignments: 4, load: 4, latencyMilliseconds: 250, errorRate: 0.1),
            "diego" => new CandidateMetrics(activeAssignments: 1, load: 0.5, latencyMilliseconds: 20, errorRate: 0),
            _ => CandidateMetrics.Empty
        };
    }

    private sealed class TelemetryProbe
    {
        public ConcurrentQueue<SelectionTelemetry<Ticket, Collaborator>> Events { get; } = [];
    }

    private sealed class TicketTelemetrySink(TelemetryProbe probe) : IProfileSelectionTelemetrySink<AssignTicketToCollaborator, Ticket, Collaborator>
    {
        public ValueTask TrackAsync(SelectionTelemetry<Ticket, Collaborator> telemetry, CancellationToken cancellationToken = default)
        {
            probe.Events.Enqueue(telemetry);
            return ValueTask.CompletedTask;
        }
    }
}
