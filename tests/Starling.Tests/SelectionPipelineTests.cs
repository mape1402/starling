using Starling.Strategies;

namespace Starling.Tests;

public sealed class SelectionPipelineTests
{
    [Fact]
    public async Task RoundRobin_rotates_candidates_in_stable_identifier_order()
    {
        var pipeline = new SelectionPipeline<string, string>(new RoundRobinStrategy<string, string>(new InMemorySelectionStateStore()));
        var request = CreateRequest("support", ("bravo", 1), ("alpha", 1));

        var first = await pipeline.SelectAsync(request);
        var second = await pipeline.SelectAsync(request);
        var third = await pipeline.SelectAsync(request);

        Assert.Equal("alpha", first.Target!.Id);
        Assert.Equal("bravo", second.Target!.Id);
        Assert.Equal("alpha", third.Target!.Id);
    }

    [Fact]
    public async Task RoundRobin_keeps_independent_state_for_each_scope()
    {
        var pipeline = new SelectionPipeline<string, string>(new RoundRobinStrategy<string, string>(new InMemorySelectionStateStore()));
        var firstScope = CreateRequest("first", ("alpha", 1), ("bravo", 1));
        var secondScope = CreateRequest("second", ("alpha", 1), ("bravo", 1));

        await pipeline.SelectAsync(firstScope);
        var firstScopeSecondSelection = await pipeline.SelectAsync(firstScope);
        var secondScopeFirstSelection = await pipeline.SelectAsync(secondScope);

        Assert.Equal("bravo", firstScopeSecondSelection.Target!.Id);
        Assert.Equal("alpha", secondScopeFirstSelection.Target!.Id);
    }

    [Fact]
    public async Task RoundRobin_resets_when_the_evaluated_snapshot_changes()
    {
        var pipeline = new SelectionPipeline<string, string>(new RoundRobinStrategy<string, string>(new InMemorySelectionStateStore()));
        var original = CreateRequest("support", ("alpha", 1), ("bravo", 1));
        var changed = CreateRequest("support", ("alpha", 1), ("charlie", 1));

        await pipeline.SelectAsync(original);
        await pipeline.SelectAsync(original);
        var afterChange = await pipeline.SelectAsync(changed);

        Assert.Equal("alpha", afterChange.Target!.Id);
    }

    [Fact]
    public async Task SmoothWeightedRoundRobin_distributes_by_effective_weight()
    {
        var pipeline = new SelectionPipeline<string, string>(new SmoothWeightedRoundRobinStrategy<string, string>(new InMemorySelectionStateStore()));
        var request = CreateRequest("support", ("alpha", 5), ("bravo", 1));

        var results = new List<string>();
        for (var index = 0; index < 6; index++)
        {
            results.Add((await pipeline.SelectAsync(request)).Target!.Id);
        }

        Assert.Equal(5, results.Count(id => id == "alpha"));
        Assert.Equal(1, results.Count(id => id == "bravo"));
    }

    [Fact]
    public async Task SelectionPipeline_returns_controlled_result_when_no_candidate_is_eligible()
    {
        var pipeline = new SelectionPipeline<string, string>(
            new RoundRobinStrategy<string, string>(new InMemorySelectionStateStore()),
            [new RejectAllEligibility()]);

        var result = await pipeline.SelectAsync(CreateRequest("support", ("alpha", 1)));

        Assert.False(result.HasTarget);
        Assert.Equal("No eligible candidates were available.", result.Reason);
    }

    [Fact]
    public async Task RoundRobin_remains_fair_under_concurrent_calls()
    {
        var pipeline = new SelectionPipeline<string, string>(new RoundRobinStrategy<string, string>(new InMemorySelectionStateStore()));
        var request = CreateRequest("support", ("alpha", 1), ("bravo", 1));

        var selections = await Task.WhenAll(Enumerable.Range(0, 200).Select(async _ => await pipeline.SelectAsync(request)));

        Assert.Equal(100, selections.Count(result => result.Target!.Id == "alpha"));
        Assert.Equal(100, selections.Count(result => result.Target!.Id == "bravo"));
    }

    private static SelectionRequest<string, string> CreateRequest(string scope, params (string Id, int Weight)[] candidates)
    {
        return new SelectionRequest<string, string>(
            "tests.ticket-assignment",
            "context",
            new CandidateSet<string>(scope, candidates.Select(candidate => new Candidate<string>(candidate.Id, candidate.Id, candidate.Weight))));
    }

    private sealed class RejectAllEligibility : ICandidateEligibility<string, string>
    {
        public bool IsEligible(string context, Candidate<string> candidate) => false;
    }
}
