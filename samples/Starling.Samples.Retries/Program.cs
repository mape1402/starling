using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Starling;
using Starling.DependencyInjection;
using Starling.Retries;
using Starling.Strategies;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton<CollaboratorRoster>();
builder.Services.AddSingleton<RetrySampleResult>();
builder.Services.AddStarling()
    .WithRetries(retries => retries.ConfigureWorker(options =>
    {
        options.IdleDelay = TimeSpan.FromMilliseconds(20);
        options.ClaimLeaseDuration = TimeSpan.FromSeconds(5);
    }))
    .AddProfile<AssignTicket, Ticket, Collaborator>()
    .UseCandidateResolver<CollaboratorResolver>()
    .UseStrategy<RoundRobinStrategy<Ticket, Collaborator>>()
    .EnableRetries(retries => retries
        .UseHandler<TicketAssignmentHandler>()
        .UsePolicy<ShortRetryPolicy>());

using var host = builder.Build();
await host.StartAsync();

var result = host.Services.GetRequiredService<RetrySampleResult>();
await using (var scope = host.Services.CreateAsyncScope())
{
    var dispatcher = scope.ServiceProvider.GetRequiredService<IStarlingRetryDispatcher<AssignTicket, Ticket>>();
    var scheduled = await dispatcher.EnqueueAsync(new Ticket("T-200"), "ticket:T-200");
    Console.WriteLine($"Retry {scheduled.RetryId:N} queued while no collaborator is available.");
}

await Task.Delay(TimeSpan.FromMilliseconds(100));
host.Services.GetRequiredService<CollaboratorRoster>().Open();
Console.WriteLine("A collaborator became available.");

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
Console.WriteLine(await result.Completion.Task.WaitAsync(timeout.Token));
await host.StopAsync();

public sealed class AssignTicket;

public sealed record Ticket(string Id);

public sealed record Collaborator(string Name);

public sealed class CollaboratorRoster
{
    private int _isOpen;

    public void Open() => Interlocked.Exchange(ref _isOpen, 1);

    public bool IsOpen => Volatile.Read(ref _isOpen) == 1;
}

public sealed class CollaboratorResolver(CollaboratorRoster roster) : ICandidateResolver<AssignTicket, Ticket, Collaborator>
{
    public ValueTask<CandidateSet<Collaborator>> ResolveAsync(Ticket context, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Candidate<Collaborator>> candidates = roster.IsOpen
            ? [new Candidate<Collaborator>("maria", new Collaborator("María"))]
            : [];
        return ValueTask.FromResult(new CandidateSet<Collaborator>("demo", candidates));
    }
}

public sealed class ShortRetryPolicy : IRetryPolicy<AssignTicket, Ticket>
{
    public RetryPolicyDecision Decide(RetryWorkItem<Ticket> work, RetryFailure failure, DateTimeOffset now) =>
        work.Attempt >= 8
            ? RetryPolicyDecision.DeadLetter($"Ticket {work.Context.Id} exhausted retries: {failure.Reason}")
            : RetryPolicyDecision.Reschedule(now.AddMilliseconds(30));
}

public sealed class TicketAssignmentHandler(RetrySampleResult result) : IStarlingRetryHandler<AssignTicket, Ticket, Collaborator>
{
    public ValueTask<RetryExecutionResult> ExecuteAsync(
        RetryExecutionContext<AssignTicket, Ticket, Collaborator> context,
        CancellationToken cancellationToken = default)
    {
        result.Completion.TrySetResult($"{context.Work.Context.Id} assigned to {context.Target.Value.Name} on attempt {context.Work.Attempt}.");
        return ValueTask.FromResult(RetryExecutionResult.Succeeded());
    }
}

public sealed class RetrySampleResult
{
    public TaskCompletionSource<string> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}
