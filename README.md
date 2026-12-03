# Starling

![Starling logo](assets/icon-full.png)

Starling is an extensible, infrastructure-agnostic .NET selection engine. It chooses a target for any workload without assuming HTTP, queues, persistence, hosting, or a particular meaning of load. A ticket-assignment workflow, in-process work dispatcher, multi-tenant router, and database-shard selector all use the same model.

The application owns candidate discovery, metric collection, work execution, and persistence. Starling owns only candidate evaluation and selection.

## Packages

```bash
dotnet add package Starling
dotnet add package Starling.DependencyInjection
```

- `Starling` contains the dependency-free selection pipeline, state contract, and built-in strategies.
- `Starling.DependencyInjection` resolves configured profiles, their candidates, evaluation policies, keys, and strategies through `Microsoft.Extensions.DependencyInjection`.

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
    .UseMetricsResolver<CollaboratorMetricsResolver>()
    .UseSelectionKeyResolver<CustomerSelectionKeyResolver>()
    .UseStrategy<AdaptiveLeastLoadStrategy<Ticket, Collaborator>>();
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

The client neither finds candidates nor knows which strategy applies. See the runnable [`Starling.Samples.Tickets`](samples/Starling.Samples.Tickets) sample and [architecture guide](docs/architecture.md).

## Live balance map sample

`Starling.Samples.Dashboard` is a .NET 10 Razor Pages sample that uses the Zoorce Web UI shell to render a live balance map plus traffic, candidates, events, and alerts views. It is deliberately a host-side integration, not part of either Starling package:

```bash
dotnet run --project samples/Starling.Samples.Dashboard
```

The sample turns `SelectionTelemetry` into a bounded browser projection over Server-Sent Events. It identifies each node by `profile + scope + candidateId`, never serializes workload contexts or selection keys, and represents dynamic membership as `eligible`, `filtered`, or temporarily `stale`. The host-side projection keeps a short traffic window and recent decision events for its operational views. Its adapter is intentionally small: a production host can replace the in-memory projection and SSE transport with a secured API, SignalR, OpenTelemetry, or its own event pipeline without coupling the engine to a UI provider.

## Evaluation model

`Candidate<T>` carries the application-owned target, stable identifier, `BaseWeight`, and `BasePriority` (lower wins). For every selection, Starling builds an immutable evaluated snapshot:

- `ICandidateResolver` supplies the operation's candidate set and state scope.
- Every eligibility resolver may reject a candidate.
- Weight and priority resolvers derive effective capacity and failover order.
- A metrics resolver supplies `CandidateMetrics` (`ActiveAssignments`, `Load`, latency, and error rate) for load-aware algorithms.
- A selection-key resolver supplies the workload affinity key for hash-based algorithms.
- A strategy resolver may choose an algorithm dynamically from the workload and candidate set.

Resolvers are profile-scoped. Ten operations can share a host registration while independently choosing their candidate source, evaluation policy, affinity key, strategy, and state scope.

## Telemetry-ready, provider-neutral

`CandidateMetrics` is input to a routing decision. `SelectionTelemetry<TContext, TCandidate>` is the outcome of that decision. It contains the request, evaluated snapshot, stable profile/scope/candidate counts, an eligible-membership `SnapshotId` when a strategy received a snapshot, strategy name, result or exception, outcome (`Selected`, `NoTarget`, `Faulted`, or `Cancelled`), completion time, and duration.

Core consumers can pass `ISelectionTelemetrySink<TContext, TCandidate>` instances to `SelectionPipeline`. DI consumers register one or more sinks on the profile:

```csharp
builder.AddProfile<AssignTicketToCollaborator, Ticket, Collaborator>()
    // Candidate, evaluation, and strategy configuration...
    .AddTelemetrySink<TicketSelectionTelemetrySink>();
```

The sink contract has no dependency on logging, OpenTelemetry, Prometheus, or any vendor SDK. A future adapter can turn the event into traces, counters, histograms, logs, or audit records without changing the selection engine. Sink exceptions are deliberately isolated so observability cannot change a selection outcome. Adapters own their own PII and metric-cardinality policy; Starling does not emit raw data by itself.

## Built-in strategies

| Goal | Strategy | Selection input |
| --- | --- | --- |
| Fair rotation | `RoundRobinStrategy<TContext, TCandidate>` | candidate membership |
| Smooth capacity distribution | `SmoothWeightedRoundRobinStrategy<TContext, TCandidate>` | effective weight |
| Uniform sampling | `RandomStrategy<TContext, TCandidate>` | random source |
| Probabilistic capacity distribution | `WeightedRandomStrategy<TContext, TCandidate>` | effective weight, random source |
| Primary / standby failover | `PriorityFailoverStrategy<TContext, TCandidate>` | effective priority |
| Key affinity with minimal disruption | `RendezvousHashStrategy<TContext, TCandidate>` | selection key, effective weight |
| Ring-based key affinity | `ConsistentHashStrategy<TContext, TCandidate>` | selection key, effective weight |
| Fewest concurrent assignments | `LeastActiveStrategy<TContext, TCandidate>` | active assignments |
| Lowest capacity-normalized load | `LeastLoadStrategy<TContext, TCandidate>` | load, active assignments, weight |
| Fast load-aware sampling | `PowerOfTwoChoicesStrategy<TContext, TCandidate>` | load, active assignments, weight, random source |
| Composite live-health routing | `AdaptiveLeastLoadStrategy<TContext, TCandidate>` | load, active assignments, latency, error rate, weight |

`RoundRobinStrategy` and `SmoothWeightedRoundRobinStrategy` are stateful and use a profile-and-scope state key. The built-in `InMemorySelectionStateStore` is thread-safe but process-local. Hosts that need fairness across processes implement `ISelectionStateStore` with atomic compare-and-set semantics and register it through `UseStateStore<TStateStore>()`.

Stochastic strategies depend on `IRandomSource`, which is registered automatically and can be replaced for deterministic tests or host-specific randomness.

## Boundaries

Starling deliberately does not execute work, persist assignments, poll health checks, discover infrastructure, make HTTP calls, or require a database, cache, or DI container. Those behaviors remain in application code or optional integrations.

## Quality gates

The core and DI packages each maintain 100% line and branch coverage on `net8.0`, `net9.0`, and `net10.0`. Tests are intentionally small and behavior-focused; the separate functional suite validates capacity distribution, affinity, live-health routing, priority failover, and controlled no-selection outcomes through complete DI profiles.

## License

MIT. See [LICENSE](LICENSE).
