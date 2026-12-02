using Microsoft.Extensions.DependencyInjection;
using Starling;
using Starling.DependencyInjection;
using Starling.Strategies;

var services = new ServiceCollection();
services.AddStarling().AddModule<TicketingBalancingModule>();

using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var assignments = scope.ServiceProvider.GetRequiredService<TicketRoutingService>();

var ticket = new Ticket("T-100", "customer-42", "support", "billing", false);
Console.WriteLine(await assignments.AssignByCapacityAsync(ticket));
Console.WriteLine(await assignments.AssignByCapacityAsync(ticket with { Id = "T-101" }));
Console.WriteLine(await assignments.RouteStickyAsync(ticket));
Console.WriteLine(await assignments.RouteStickyAsync(ticket));
Console.WriteLine(await assignments.AssignHealthiestAsync(ticket));
Console.WriteLine(await assignments.AssignUrgentAsync(ticket));
Console.WriteLine(await assignments.AssignUrgentAsync(ticket with { Id = "T-102", IsPrimaryUnavailable = true }));

public sealed class TicketingBalancingModule : IStarlingModule
{
    public void Configure(IStarlingBuilder builder)
    {
        builder.Services.AddScoped<TicketRoutingService>();
        builder.Services.AddSingleton<CollaboratorRoster>();

        builder.AddProfile<AssignTicketByCapacity, Ticket, Collaborator>()
            .UseCandidateResolver<CollaboratorCandidateResolver<AssignTicketByCapacity>>()
            .AddEligibilityResolver<CollaboratorEligibilityResolver<AssignTicketByCapacity>>()
            .UseWeightResolver<CollaboratorWeightResolver<AssignTicketByCapacity>>()
            .UseStrategy<SmoothWeightedRoundRobinStrategy<Ticket, Collaborator>>();

        builder.AddProfile<RouteTicketByAffinity, Ticket, Collaborator>()
            .UseCandidateResolver<CollaboratorCandidateResolver<RouteTicketByAffinity>>()
            .AddEligibilityResolver<CollaboratorEligibilityResolver<RouteTicketByAffinity>>()
            .UseSelectionKeyResolver<CustomerSelectionKeyResolver<RouteTicketByAffinity>>()
            .UseStrategy<RendezvousHashStrategy<Ticket, Collaborator>>();

        builder.AddProfile<AssignTicketByHealth, Ticket, Collaborator>()
            .UseCandidateResolver<CollaboratorCandidateResolver<AssignTicketByHealth>>()
            .AddEligibilityResolver<CollaboratorEligibilityResolver<AssignTicketByHealth>>()
            .UseMetricsResolver<CollaboratorMetricsResolver<AssignTicketByHealth>>()
            .UseStrategy<AdaptiveLeastLoadStrategy<Ticket, Collaborator>>();

        builder.AddProfile<AssignUrgentTicket, Ticket, Collaborator>()
            .UseCandidateResolver<CollaboratorCandidateResolver<AssignUrgentTicket>>()
            .AddEligibilityResolver<UrgentTicketEligibilityResolver>()
            .UseStrategy<PriorityFailoverStrategy<Ticket, Collaborator>>();
    }
}

public sealed class TicketRoutingService(
    ILoadBalancer<AssignTicketByCapacity, Ticket, Collaborator> capacityBalancer,
    ILoadBalancer<RouteTicketByAffinity, Ticket, Collaborator> affinityBalancer,
    ILoadBalancer<AssignTicketByHealth, Ticket, Collaborator> healthBalancer,
    ILoadBalancer<AssignUrgentTicket, Ticket, Collaborator> urgentBalancer)
{
    public Task<string> AssignByCapacityAsync(Ticket ticket) => DescribeAsync(ticket, capacityBalancer);

    public Task<string> RouteStickyAsync(Ticket ticket) => DescribeAsync(ticket, affinityBalancer);

    public Task<string> AssignHealthiestAsync(Ticket ticket) => DescribeAsync(ticket, healthBalancer);

    public Task<string> AssignUrgentAsync(Ticket ticket) => DescribeAsync(ticket, urgentBalancer);

    private static async Task<string> DescribeAsync<TProfile>(Ticket ticket, ILoadBalancer<TProfile, Ticket, Collaborator> balancer)
    {
        var selection = await balancer.SelectAsync(ticket);
        return selection.HasTarget
            ? $"{ticket.Id} assigned to {selection.Target!.Value.Name} via {selection.Strategy}."
            : $"{ticket.Id} could not be assigned: {selection.Reason}";
    }
}

public sealed class AssignTicketByCapacity;

public sealed class RouteTicketByAffinity;

public sealed class AssignTicketByHealth;

public sealed class AssignUrgentTicket;

public sealed record Ticket(string Id, string CustomerId, string TeamId, string Category, bool IsPrimaryUnavailable);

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

public sealed class CollaboratorCandidateResolver<TProfile>(CollaboratorRoster roster) : ICandidateResolver<TProfile, Ticket, Collaborator>
{
    public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default)
    {
        var candidates = roster.ForTeam(context.TeamId)
            .Select(collaborator => new Candidate<Collaborator>(
                collaborator.Id,
                collaborator,
                collaborator.Capacity,
                collaborator.Id == "maria" ? 0 : 1));

        return ValueTask.FromResult(new CandidateSet<Collaborator>($"team:{context.TeamId}", candidates));
    }
}

public sealed class CollaboratorEligibilityResolver<TProfile> : IProfileCandidateEligibility<TProfile, Ticket, Collaborator>
{
    public bool IsEligible(Ticket context, Candidate<Collaborator> candidate) =>
        candidate.Value.IsActive && candidate.Value.Skills.Contains(context.Category);
}

public sealed class UrgentTicketEligibilityResolver : IProfileCandidateEligibility<AssignUrgentTicket, Ticket, Collaborator>
{
    public bool IsEligible(Ticket context, Candidate<Collaborator> candidate) =>
        candidate.Value.IsActive && candidate.Value.Skills.Contains(context.Category) && (!context.IsPrimaryUnavailable || candidate.Id != "maria");
}

public sealed class CollaboratorWeightResolver<TProfile> : IProfileCandidateWeightResolver<TProfile, Ticket, Collaborator>
{
    public int GetWeight(Ticket context, Candidate<Collaborator> candidate) => candidate.BaseWeight;
}

public sealed class CustomerSelectionKeyResolver<TProfile> : IProfileSelectionKeyResolver<TProfile, Ticket, Collaborator>
{
    public string Resolve(Ticket context, CandidateSet<Collaborator> candidateSet) => context.CustomerId;
}

public sealed class CollaboratorMetricsResolver<TProfile> : IProfileCandidateMetricsResolver<TProfile, Ticket, Collaborator>
{
    public CandidateMetrics GetMetrics(Ticket context, Candidate<Collaborator> candidate) => candidate.Id switch
    {
        "maria" => new CandidateMetrics(activeAssignments: 4, load: 4, latencyMilliseconds: 250, errorRate: 0.1),
        "diego" => new CandidateMetrics(activeAssignments: 1, load: 0.5, latencyMilliseconds: 20, errorRate: 0),
        _ => CandidateMetrics.Empty
    };
}
