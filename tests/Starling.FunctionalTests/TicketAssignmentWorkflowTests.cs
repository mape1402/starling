using Microsoft.Extensions.DependencyInjection;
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
            builder.Services.AddScoped<TicketAssignmentWorkflow>();

            builder.AddProfile<AssignTicketToCollaborator, Ticket, Collaborator>()
                .UseCandidateResolver<CollaboratorCandidateResolver>()
                .AddEligibilityResolver<CollaboratorEligibilityResolver>()
                .UseStrategy<SmoothWeightedRoundRobinStrategy<Ticket, Collaborator>>();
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

    private sealed record Ticket(string Id, string TeamId, string Category);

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

    private sealed class CollaboratorCandidateResolver(CollaboratorDirectory directory) : ICandidateResolver<AssignTicketToCollaborator, Ticket, Collaborator>
    {
        public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default)
        {
            var candidates = directory.FindByTeam(context.TeamId)
                .Select(collaborator => new Candidate<Collaborator>(collaborator.Id, collaborator, collaborator.Capacity));

            return ValueTask.FromResult(new CandidateSet<Collaborator>($"team:{context.TeamId}", candidates));
        }
    }

    private sealed class CollaboratorEligibilityResolver : IProfileCandidateEligibility<AssignTicketToCollaborator, Ticket, Collaborator>
    {
        public bool IsEligible(Ticket context, Candidate<Collaborator> candidate) =>
            candidate.Value.IsActive && candidate.Value.Skills.Contains(context.Category);
    }
}
