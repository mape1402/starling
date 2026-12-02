using Starling.DependencyInjection;

namespace Starling.Samples.Dashboard.Infrastructure;

public sealed class DispatchDemoTicket;
public sealed class EscalateDemoTicket;

public sealed record DemoTicket(string Id, string Team, string Category, string CustomerId);

public sealed record DemoWorker(string Id, bool IsActive, int Capacity, int Priority, IReadOnlySet<string> Skills);

public sealed class DemoCandidateResolver<TProfile> : ICandidateResolver<TProfile, DemoTicket, DemoWorker>
{
    public ValueTask<CandidateSet<DemoWorker>> ResolveAsync(DemoTicket context, CancellationToken cancellationToken = default)
    {
        var phase = DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 24;
        var luciaPresent = phase is >= 8 and < 19;
        var diegoActive = phase is < 15;
        var skills = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing", "support" };
        var candidates = new List<Candidate<DemoWorker>>
        {
            new("maria", new DemoWorker("maria", true, 5, 0, skills), 5, 0),
            new("diego", new DemoWorker("diego", diegoActive, 3, 1, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "billing" }), 3, 1)
        };

        if (luciaPresent)
        {
            candidates.Add(new Candidate<DemoWorker>("lucia", new DemoWorker("lucia", true, 2, 1, skills), 2, 1));
        }

        if (context.Team == "support")
        {
            candidates.Add(new Candidate<DemoWorker>("mateo", new DemoWorker("mateo", phase is < 20 or >= 23, 4, 2, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "support" }), 4, 2));
        }

        return ValueTask.FromResult(new CandidateSet<DemoWorker>($"team:{context.Team}", candidates));
    }
}

public sealed class DemoCandidateEligibility<TProfile> : IProfileCandidateEligibility<TProfile, DemoTicket, DemoWorker>
{
    public bool IsEligible(DemoTicket context, Candidate<DemoWorker> candidate) =>
        candidate.Value.IsActive && candidate.Value.Skills.Contains(context.Category);
}

public sealed class DemoCandidateMetricsResolver<TProfile> : IProfileCandidateMetricsResolver<TProfile, DemoTicket, DemoWorker>
{
    public CandidateMetrics GetMetrics(DemoTicket context, Candidate<DemoWorker> candidate)
    {
        var elapsedSeconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;
        var offset = candidate.Id switch
        {
            "maria" => 0d,
            "diego" => 1.8d,
            "lucia" => 3.6d,
            _ => 5.4d
        };
        var wave = (Math.Sin(elapsedSeconds + offset) + 1d) / 2d;

        return new CandidateMetrics(
            activeAssignments: (int)Math.Round(wave * candidate.BaseWeight),
            load: Math.Round(wave * 10, 2),
            latencyMilliseconds: Math.Round(18 + ((1 - wave) * 170), 1),
            errorRate: Math.Round(Math.Max(0, wave - 0.85) / 10, 3));
    }
}

public sealed class DemoSelectionKeyResolver<TProfile> : IProfileSelectionKeyResolver<TProfile, DemoTicket, DemoWorker>
{
    public string Resolve(DemoTicket context, CandidateSet<DemoWorker> candidateSet) => context.CustomerId;
}

public sealed class DashboardTelemetrySink<TProfile>(BalanceMapStore store) : IProfileSelectionTelemetrySink<TProfile, DemoTicket, DemoWorker>
{
    public ValueTask TrackAsync(SelectionTelemetry<DemoTicket, DemoWorker> telemetry, CancellationToken cancellationToken = default)
    {
        store.Record(telemetry);
        return ValueTask.CompletedTask;
    }
}

public sealed class DemoTrafficWorker(IServiceScopeFactory scopeFactory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(180));
        var ticketNumber = 0;

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            using var scope = scopeFactory.CreateScope();
            var number = Interlocked.Increment(ref ticketNumber);
            var team = number % 2 == 0 ? "billing" : "support";
            var category = number % 3 == 0 ? "billing" : "support";
            var ticket = new DemoTicket($"T-{number:0000}", team, category, $"customer-{number % 8:00}");
            if (number % 3 == 0)
            {
                var escalationBalancer = scope.ServiceProvider.GetRequiredService<ILoadBalancer<EscalateDemoTicket, DemoTicket, DemoWorker>>();
                await escalationBalancer.SelectAsync(ticket, stoppingToken);
            }
            else
            {
                var dispatchBalancer = scope.ServiceProvider.GetRequiredService<ILoadBalancer<DispatchDemoTicket, DemoTicket, DemoWorker>>();
                await dispatchBalancer.SelectAsync(ticket, stoppingToken);
            }
        }
    }
}
