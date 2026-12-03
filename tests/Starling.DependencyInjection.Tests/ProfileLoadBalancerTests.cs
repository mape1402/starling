using Microsoft.Extensions.DependencyInjection;
using Starling.DependencyInjection;
using Starling.Strategies;

namespace Starling.DependencyInjection.Tests;

public sealed class ProfileLoadBalancerTests
{
    [Fact]
    public async Task Client_selects_without_passing_candidates_or_strategy()
    {
        var services = new ServiceCollection();
        services.AddStarling()
            .AddProfile<AssignTicketToCollaborator, Ticket, Collaborator>()
            .UseCandidateResolver<CollaboratorCandidateResolver>()
            .AddEligibilityResolver<ActiveCollaboratorEligibility>()
            .UseWeightResolver<TicketPriorityWeightResolver>()
            .UseStrategy<SmoothWeightedRoundRobinStrategy<Ticket, Collaborator>>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var balancer = scope.ServiceProvider.GetRequiredService<ILoadBalancer<AssignTicketToCollaborator, Ticket, Collaborator>>();

        var selections = new List<SelectionResult<Collaborator>>();
        for (var index = 0; index < 5; index++)
        {
            selections.Add(await balancer.SelectAsync(new Ticket("support", true)));
        }

        Assert.All(selections, result => Assert.True(result.HasTarget));
        Assert.DoesNotContain(selections, result => result.Target!.Id == "inactive");
        Assert.Equal(4, selections.Count(result => result.Target!.Id == "primary"));
        Assert.Equal(1, selections.Count(result => result.Target!.Id == "secondary"));
    }

    [Fact]
    public async Task Profiles_keep_candidate_resolvers_and_strategies_isolated()
    {
        var services = new ServiceCollection();
        services.AddStarling()
            .AddProfile<AssignTicketToCollaborator, Ticket, Collaborator>()
            .UseCandidateResolver<CollaboratorCandidateResolver>()
            .AddEligibilityResolver<ActiveCollaboratorEligibility>()
            .UseStrategy<RoundRobinStrategy<Ticket, Collaborator>>();

        services.AddStarling()
            .AddProfile<AssignTicketToEscalation, Ticket, Collaborator>()
            .UseCandidateResolver<EscalationCandidateResolver>()
            .UseStrategy<SmoothWeightedRoundRobinStrategy<Ticket, Collaborator>>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var collaborators = scope.ServiceProvider.GetRequiredService<ILoadBalancer<AssignTicketToCollaborator, Ticket, Collaborator>>();
        var escalation = scope.ServiceProvider.GetRequiredService<ILoadBalancer<AssignTicketToEscalation, Ticket, Collaborator>>();

        var collaboratorResult = await collaborators.SelectAsync(new Ticket("support", false));
        var escalationResult = await escalation.SelectAsync(new Ticket("support", false));

        Assert.Equal("primary", collaboratorResult.Target!.Id);
        Assert.Equal("on-call", escalationResult.Target!.Id);
        Assert.Equal("round-robin", collaboratorResult.Strategy);
        Assert.Equal("smooth-weighted-round-robin", escalationResult.Strategy);
    }

    [Fact]
    public async Task Strategy_resolver_can_choose_a_strategy_from_the_workload_context()
    {
        var services = new ServiceCollection();
        services.AddStarling()
            .AddProfile<AssignTicketDynamically, Ticket, Collaborator>()
            .UseCandidateResolver<DynamicCandidateResolver>()
            .UseStrategyResolver<PriorityStrategyResolver>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var balancer = scope.ServiceProvider.GetRequiredService<ILoadBalancer<AssignTicketDynamically, Ticket, Collaborator>>();

        var standard = await balancer.SelectAsync(new Ticket("support", false));
        var priority = await balancer.SelectAsync(new Ticket("support", true));

        Assert.Equal("round-robin", standard.Strategy);
        Assert.Equal("smooth-weighted-round-robin", priority.Strategy);
    }

    [Fact]
    public async Task Profile_selection_executor_excludes_previously_rejected_candidates()
    {
        var services = new ServiceCollection();
        services.AddStarling()
            .AddProfile<AssignTicketToEscalation, Ticket, Collaborator>()
            .UseCandidateResolver<EscalationCandidateResolver>()
            .UseStrategy<RoundRobinStrategy<Ticket, Collaborator>>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var executor = scope.ServiceProvider.GetRequiredService<IProfileSelectionExecutor<AssignTicketToEscalation, Ticket, Collaborator>>();

        var selection = await executor.SelectWithExclusionsAsync(
            new Ticket("support", false),
            new HashSet<string>(StringComparer.Ordinal) { "on-call" });

        Assert.False(selection.Result.HasTarget);
        Assert.Equal("escalation:support", selection.Scope);
    }

    private sealed class AssignTicketToCollaborator;

    private sealed class AssignTicketToEscalation;

    private sealed class AssignTicketDynamically;

    private sealed record Ticket(string TeamId, bool IsPriority);

    private sealed record Collaborator(string Id, bool IsActive, int Capacity);

    private sealed class CollaboratorCandidateResolver : ICandidateResolver<AssignTicketToCollaborator, Ticket, Collaborator>
    {
        public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default)
        {
            Candidate<Collaborator>[] candidates =
            [
                new("primary", new Collaborator("primary", true, 2), 2),
                new("secondary", new Collaborator("secondary", true, 1), 1),
                new("inactive", new Collaborator("inactive", false, 100), 100)
            ];

            return ValueTask.FromResult(new CandidateSet<Collaborator>($"team:{context.TeamId}", candidates));
        }
    }

    private sealed class EscalationCandidateResolver : ICandidateResolver<AssignTicketToEscalation, Ticket, Collaborator>
    {
        public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default)
        {
            Candidate<Collaborator>[] candidates = [new("on-call", new Collaborator("on-call", true, 1))];
            return ValueTask.FromResult(new CandidateSet<Collaborator>($"escalation:{context.TeamId}", candidates));
        }
    }

    private sealed class DynamicCandidateResolver : ICandidateResolver<AssignTicketDynamically, Ticket, Collaborator>
    {
        public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default)
        {
            Candidate<Collaborator>[] candidates =
            [
                new("primary", new Collaborator("primary", true, 2), 2),
                new("secondary", new Collaborator("secondary", true, 1), 1)
            ];

            return ValueTask.FromResult(new CandidateSet<Collaborator>($"dynamic:{context.TeamId}", candidates));
        }
    }

    private sealed class ActiveCollaboratorEligibility : IProfileCandidateEligibility<AssignTicketToCollaborator, Ticket, Collaborator>
    {
        public bool IsEligible(Ticket context, Candidate<Collaborator> candidate) => candidate.Value.IsActive;
    }

    private sealed class TicketPriorityWeightResolver : IProfileCandidateWeightResolver<AssignTicketToCollaborator, Ticket, Collaborator>
    {
        public int GetWeight(Ticket context, Candidate<Collaborator> candidate) => context.IsPriority ? candidate.BaseWeight * candidate.Value.Capacity : candidate.BaseWeight;
    }

    private sealed class PriorityStrategyResolver : ISelectionStrategyResolver<AssignTicketDynamically, Ticket, Collaborator>
    {
        private readonly RoundRobinStrategy<Ticket, Collaborator> _roundRobin;
        private readonly SmoothWeightedRoundRobinStrategy<Ticket, Collaborator> _weightedRoundRobin;

        public PriorityStrategyResolver(ISelectionStateStore stateStore)
        {
            _roundRobin = new RoundRobinStrategy<Ticket, Collaborator>(stateStore);
            _weightedRoundRobin = new SmoothWeightedRoundRobinStrategy<Ticket, Collaborator>(stateStore);
        }

        public ISelectionStrategy<Ticket, Collaborator> Resolve(Ticket context, CandidateSet<Collaborator> candidateSet) =>
            context.IsPriority ? _weightedRoundRobin : _roundRobin;
    }
}
