using Microsoft.Extensions.DependencyInjection;
using Starling;
using Starling.DependencyInjection;
using Starling.Strategies;

var services = new ServiceCollection();
services.AddStarling().AddModule<TicketingBalancingModule>();

using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var assignments = scope.ServiceProvider.GetRequiredService<TicketAssignmentService>();

foreach (var ticket in new[]
         {
             new Ticket("T-100", "support", "billing", false),
             new Ticket("T-101", "support", "billing", false),
             new Ticket("T-102", "support", "billing", false)
         })
{
    Console.WriteLine(await assignments.AssignAsync(ticket));
}

public sealed class TicketingBalancingModule : IStarlingModule
{
    public void Configure(IStarlingBuilder builder)
    {
        builder.Services.AddScoped<TicketAssignmentService>();
        builder.Services.AddSingleton<CollaboratorRoster>();

        builder.AddProfile<AssignTicketToCollaborator, Ticket, Collaborator>()
            .UseCandidateResolver<CollaboratorCandidateResolver>()
            .AddEligibilityResolver<CollaboratorEligibilityResolver>()
            .UseWeightResolver<CollaboratorWeightResolver>()
            .UseStrategy<SmoothWeightedRoundRobinStrategy<Ticket, Collaborator>>();
    }
}

public sealed class TicketAssignmentService(ILoadBalancer<AssignTicketToCollaborator, Ticket, Collaborator> balancer)
{
    public async Task<string> AssignAsync(Ticket ticket)
    {
        var selection = await balancer.SelectAsync(ticket);

        return selection.HasTarget
            ? $"{ticket.Id} assigned to {selection.Target!.Value.Name} via {selection.Strategy}."
            : $"{ticket.Id} could not be assigned: {selection.Reason}";
    }
}

public sealed class AssignTicketToCollaborator;

public sealed record Ticket(string Id, string TeamId, string Category, bool IsPriority);

public sealed record Collaborator(string Id, string Name, bool IsActive, int Capacity, IReadOnlySet<string> Skills);

public sealed class CollaboratorRoster
{
    public IReadOnlyList<Collaborator> ForTeam(string teamId) =>
    [
        new Collaborator("maria", "María", true, 2, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing", "support" }),
        new Collaborator("diego", "Diego", true, 1, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing" }),
        new Collaborator("lucia", "Lucía", false, 3, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing", "support" })
    ];
}

public sealed class CollaboratorCandidateResolver(CollaboratorRoster roster) : ICandidateResolver<AssignTicketToCollaborator, Ticket, Collaborator>
{
    public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default)
    {
        var candidates = roster.ForTeam(context.TeamId)
            .Select(collaborator => new Candidate<Collaborator>(collaborator.Id, collaborator, collaborator.Capacity));

        return ValueTask.FromResult(new CandidateSet<Collaborator>($"team:{context.TeamId}", candidates));
    }
}

public sealed class CollaboratorEligibilityResolver : IProfileCandidateEligibility<AssignTicketToCollaborator, Ticket, Collaborator>
{
    public bool IsEligible(Ticket context, Candidate<Collaborator> candidate) =>
        candidate.Value.IsActive && candidate.Value.Skills.Contains(context.Category);
}

public sealed class CollaboratorWeightResolver : IProfileCandidateWeightResolver<AssignTicketToCollaborator, Ticket, Collaborator>
{
    public int GetWeight(Ticket context, Candidate<Collaborator> candidate) =>
        context.IsPriority ? checked(candidate.BaseWeight * 2) : candidate.BaseWeight;
}
