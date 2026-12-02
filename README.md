# Starling

![Starling logo](assets/icon-full.png)

Starling is an extensible, infrastructure-agnostic .NET selection engine. It chooses a target for any workload without assuming HTTP, queues, persistence, hosting, or a particular meaning of load.

The application owns candidate discovery, work execution, and persistence. Starling owns only candidate evaluation and selection.

## Packages

```bash
dotnet add package Starling
dotnet add package Starling.DependencyInjection
```

- `Starling` contains the dependency-free selection pipeline, state contract, and built-in strategies.
- `Starling.DependencyInjection` resolves a configured profile, its candidates, eligibility, weights, and strategy through `Microsoft.Extensions.DependencyInjection`.

Both packages target `net8.0`, `net9.0`, and `net10.0`.

## DI-first usage

Register a reusable module once in every host process:

```csharp
services.AddStarling()
    .AddModule<TicketingBalancingModule>();
```

The module owns the profile configuration:

```csharp
builder.AddProfile<AssignTicketToCollaborator, Ticket, Collaborator>()
    .UseCandidateResolver<CollaboratorCandidateResolver>()
    .AddEligibilityResolver<CollaboratorEligibilityResolver>()
    .UseWeightResolver<CollaboratorWeightResolver>()
    .UseStrategy<SmoothWeightedRoundRobinStrategy<Ticket, Collaborator>>();
```

Client code receives a typed balancer and passes only its workload:

```csharp
public sealed class TicketAssignmentService(
    ILoadBalancer<AssignTicketToCollaborator, Ticket, Collaborator> balancer)
{
    public async Task AssignAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        var selection = await balancer.SelectAsync(ticket, cancellationToken);

        if (!selection.HasTarget)
            throw new InvalidOperationException(selection.Reason);

        ticket.AssignTo(selection.Target!.Value.Id);
    }
}
```

See the runnable [`Starling.Samples.Tickets`](samples/Starling.Samples.Tickets) sample and [architecture guide](docs/architecture.md).

## Built-in strategies

- `RoundRobinStrategy<TContext, TCandidate>` rotates candidates in stable identifier order.
- `SmoothWeightedRoundRobinStrategy<TContext, TCandidate>` distributes work smoothly using effective candidate weights.

Both strategies use a profile-and-scope state key. The built-in `InMemorySelectionStateStore` is thread-safe but process-local. Hosts that need fairness across processes can implement `ISelectionStateStore` with atomic compare-and-set semantics and register it through `UseStateStore<TStateStore>()`.

## Boundaries

Starling deliberately does not execute work, persist assignments, poll health checks, discover infrastructure, make HTTP calls, or require a database, cache, or DI container. Those behaviors remain in application code or optional integrations.

## Quality gates

The core and DI packages each maintain 100% line and branch coverage on `net8.0`, `net9.0`, and `net10.0`. Tests are intentionally small and behavior-focused; the separate functional suite validates concurrent ticket assignment through a complete DI profile.

## License

MIT. See [LICENSE](LICENSE).
