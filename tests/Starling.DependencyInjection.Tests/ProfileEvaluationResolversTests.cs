using Microsoft.Extensions.DependencyInjection;
using Starling.DependencyInjection;

namespace Starling.DependencyInjection.Tests;

public sealed class ProfileEvaluationResolversTests
{
    [Fact]
    public async Task A_profile_evaluates_custom_priority_metrics_and_affinity_key_before_selection()
    {
        var services = new ServiceCollection();
        services.AddStarling()
            .AddProfile<Profile, WorkItem, Worker>()
            .UseCandidateResolver<CandidateResolver>()
            .UsePriorityResolver<PriorityResolver>()
            .UseMetricsResolver<MetricsResolver>()
            .UseSelectionKeyResolver<SelectionKeyResolver>()
            .AddTelemetrySink<TelemetrySink>()
            .UseStrategy<RecordingStrategy>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var balancer = scope.ServiceProvider.GetRequiredService<ILoadBalancer<Profile, WorkItem, Worker>>();

        var result = await balancer.SelectAsync(new WorkItem("T-100"));
        var strategy = provider.GetRequiredService<RecordingStrategy>();
        var telemetrySink = Assert.IsType<TelemetrySink>(scope.ServiceProvider.GetServices<IProfileSelectionTelemetrySink<Profile, WorkItem, Worker>>().Single());

        Assert.Equal("alpha", result.Target!.Id);
        Assert.NotNull(strategy.Context);
        Assert.Equal("ticket:T-100", strategy.Context!.SelectionKey);
        Assert.Equal(4, strategy.Context.Candidates.Single(candidate => candidate.Candidate.Id == "alpha").EffectivePriority);
        Assert.Equal(3, strategy.Context.Candidates.Single(candidate => candidate.Candidate.Id == "bravo").Metrics.ActiveAssignments);
        Assert.Equal(SelectionTelemetryOutcome.Selected, Assert.Single(telemetrySink.Events).Outcome);
    }

    private sealed class Profile;

    private sealed record WorkItem(string Id);

    private sealed record Worker(string Id);

    private sealed class CandidateResolver : ICandidateResolver<Profile, WorkItem, Worker>
    {
        public ValueTask<CandidateSet<Worker>> ResolveAsync(WorkItem context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new CandidateSet<Worker>("workers", [new Candidate<Worker>("bravo", new Worker("bravo")), new Candidate<Worker>("alpha", new Worker("alpha"))]));
    }

    private sealed class PriorityResolver : IProfileCandidatePriorityResolver<Profile, WorkItem, Worker>
    {
        public int GetPriority(WorkItem context, Candidate<Worker> candidate) => candidate.Id == "alpha" ? 4 : 9;
    }

    private sealed class MetricsResolver : IProfileCandidateMetricsResolver<Profile, WorkItem, Worker>
    {
        public CandidateMetrics GetMetrics(WorkItem context, Candidate<Worker> candidate) => new(activeAssignments: candidate.Id == "bravo" ? 3 : 1);
    }

    private sealed class SelectionKeyResolver : IProfileSelectionKeyResolver<Profile, WorkItem, Worker>
    {
        public string Resolve(WorkItem context, CandidateSet<Worker> candidateSet) => $"ticket:{context.Id}";
    }

    private sealed class RecordingStrategy : ISelectionStrategy<WorkItem, Worker>
    {
        public string Name => "recording";

        public SelectionContext<WorkItem, Worker>? Context { get; private set; }

        public ValueTask<SelectionResult<Worker>> SelectAsync(SelectionContext<WorkItem, Worker> context, CancellationToken cancellationToken = default)
        {
            Context = context;
            return ValueTask.FromResult(SelectionResult<Worker>.Selected(context.Candidates[0].Candidate, Name));
        }
    }

    private sealed class TelemetrySink : IProfileSelectionTelemetrySink<Profile, WorkItem, Worker>
    {
        public List<SelectionTelemetry<WorkItem, Worker>> Events { get; } = [];

        public ValueTask TrackAsync(SelectionTelemetry<WorkItem, Worker> telemetry, CancellationToken cancellationToken = default)
        {
            Events.Add(telemetry);
            return ValueTask.CompletedTask;
        }
    }
}
