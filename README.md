# Starling

[![Build](https://github.com/mape1402/starling/actions/workflows/library-verification.yml/badge.svg)](https://github.com/mape1402/starling/actions/workflows/library-verification.yml)
[![Package](https://img.shields.io/nuget/v/StarlingBalancer.svg)](https://www.nuget.org/packages/StarlingBalancer)
[![Downloads](https://img.shields.io/nuget/dt/StarlingBalancer.svg)](https://www.nuget.org/packages/StarlingBalancer)
![Coverage](https://img.shields.io/badge/coverage-100%25-brightgreen)
![License](https://img.shields.io/github/license/mape1402/starling.svg)

![Starling workload routing engine](assets/readme-hero.png)

Starling is an extensible, infrastructure-agnostic .NET selection engine. It chooses a target for any workload without assuming HTTP, queues, persistence, hosting, or a particular meaning of load. A ticket-assignment workflow, in-process work dispatcher, multi-tenant router, and database-shard selector all use the same model.

The application owns candidate discovery, metric collection, work execution, and persistence. Starling owns only candidate evaluation and selection.

## Packages

```bash
dotnet add package StarlingBalancer
dotnet add package StarlingBalancer.DependencyInjection
dotnet add package StarlingBalancer.Redis
dotnet add package StarlingBalancer.PangoLease
dotnet add package StarlingBalancer.CrowCast
dotnet add package StarlingBalancer.Retries
dotnet add package StarlingBalancer.Retries.Redis
dotnet add package StarlingBalancer.Retries.PangoLease
dotnet add package StarlingBalancer.Retries.CrowCast
```

- `StarlingBalancer` contains the dependency-free selection pipeline, state contract, and built-in strategies.
- `StarlingBalancer.DependencyInjection` resolves configured profiles, their candidates, evaluation policies, keys, and strategies through `Microsoft.Extensions.DependencyInjection`.
- `StarlingBalancer.Redis`, `StarlingBalancer.PangoLease`, and `StarlingBalancer.CrowCast` are optional adapters for hosts that configure those infrastructure libraries independently.
- `StarlingBalancer.Retries` adds opt-in, profile-scoped durable retry orchestration; its Redis, PangoLease, and CrowCast adapters follow the same ownership rule.

All Starling packages target `net8.0`, `net9.0`, and `net10.0`.

## Getting started

Install the core DI package and configure one strongly typed profile. Starling keeps candidate discovery and strategy selection in the module while client code only submits its workload:

```bash
dotnet add package StarlingBalancer.DependencyInjection
```

```csharp
services.AddStarling()
    .AddProfile<AssignTicket, Ticket, Collaborator>()
    .UseCandidateResolver<CollaboratorResolver>()
    .UseStrategy<AdaptiveLeastLoadStrategy<Ticket, Collaborator>>();

public sealed class TicketAssignmentService(
    ILoadBalancer<AssignTicket, Ticket, Collaborator> balancer)
{
    public async Task<SelectionResult<Collaborator>> AssignAsync(
        Ticket ticket,
        CancellationToken cancellationToken)
    {
        var selection = await balancer.SelectAsync(ticket, cancellationToken);

        if (!selection.HasTarget)
            throw new InvalidOperationException(selection.Reason);

        return selection;
    }
}
```

For a complete runnable workflow with weighted candidates, dynamic rosters, health metrics, affinity, and priority failover, see [`Starling.Samples.Tickets`](samples/Starling.Samples.Tickets).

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

## Horizontal scaling adapters

Distributed infrastructure is configured by the library that owns it. Starling only composes its adapters through the `Use...()` methods; it never creates Redis connections, PangoLease providers, or CrowCast transports itself.

```csharp
using CrowCast.DependencyInjection;
using PangoLease.CrowCast;
using PangoLease.DependencyInjection;
using PangoLease.Redis;
using StackExchange.Redis;
using Starling.CrowCast;
using Starling.DependencyInjection;
using Starling.Retries;

services.AddSingleton<IConnectionMultiplexer>(
    _ => ConnectionMultiplexer.Connect(configuration.GetConnectionString("Redis")!));

services.AddPangoLeaseRedis(
    provider => provider.GetRequiredService<IConnectionMultiplexer>());

var crowCast = services.AddCrowCast(options =>
{
    options.ClusterName = "ticketing";
});

// Configure CrowCast transport and discovery here.
crowCast.AddPangoLeaseLifecycleMessages();
crowCast.AddStarlingMessages();
crowCast.AddStarlingRetryMessages();

// Optional: PangoLease's own CrowCast lifecycle adapter remains configured by PangoLease.
services.AddPangoLeaseCrowCast<RedisPangoLeaseProvider>();

services.AddStarling()
    .UseRedis()
    .UsePangoLease()
    .UseCrowCast()
    .WithRetries(retries => retries
        .UseRedis()
        .UsePangoLease()
        .UseCrowCast())
    .AddModule<TicketingModule>();
```

- `StarlingBalancer.Redis` contributes a Redis compare-and-set `ISelectionStateStore` for global Round Robin and Smooth Weighted Round Robin state. It requires an existing `IConnectionMultiplexer`.
- `StarlingBalancer.PangoLease` contributes `IPangoLeaseLoadBalancer<TProfile, TContext, TCandidate>`. It requires an existing `IPangoLeaseProvider`, claims a candidate slot, and returns an `IAsyncDisposable` lease that must remain alive for the protected work.
- `StarlingBalancer.CrowCast` contributes advisory candidate-set invalidations. Register its wire contracts through `crowCast.AddStarlingMessages()`; when retries use CrowCast, also call `crowCast.AddStarlingRetryMessages()`. Compose the corresponding publishers through `.UseCrowCast()`.

PangoLease is the authority for candidate capacity and fencing tokens. CrowCast is intentionally advisory: a delayed, duplicated, or lost gossip message never grants or revokes a claim.

The application that changes a dynamic candidate source publishes `StarlingCandidateSetInvalidated`; its peers register `IStarlingCandidateSetInvalidationHandler` in their normal DI container to clear or refresh their own resolver caches. Starling intentionally does not impose a cache implementation.

Use the PangoLease-aware contract only when the workload needs a distributed capacity claim:

```csharp
await using var assignment = await leaseBalancer.ReserveAsync(ticket, cancellationToken);

if (!assignment.HasTarget)
{
    return;
}

await assignment.Lease!.RenewAsync(cancellationToken);
await ticketRepository.AssignAsync(ticket.Id, assignment.Target!.Id, assignment.FencingToken!.Value, cancellationToken);
```

## Durable retries

Retries are an explicit extension rather than an implicit loop inside `ILoadBalancer`. A selection that produces no target is therefore visible and can be persisted, retried, or dead-lettered according to the profile's application policy. The worker never owns the actual operation: the application provides the handler and supplies a stable idempotency key when it queues work.

```csharp
services.AddStarling()
    .WithRetries(retries => retries
        .UseRedis()
        .UsePangoLease()
        .UseCrowCast()
        .ConfigureWorker(options => options.ClaimLeaseDuration = TimeSpan.FromMinutes(2)))
    .AddProfile<AssignTicket, Ticket, Collaborator>()
    .UseCandidateResolver<CollaboratorResolver>()
    .UseStrategy<AdaptiveLeastLoadStrategy<Ticket, Collaborator>>()
    .EnableRetries(retries => retries
        .UseHandler<AssignTicketRetryHandler>()
        .UsePolicy<TicketRetryPolicy>());

await dispatcher.EnqueueAsync(ticket, $"ticket:{ticket.Id}", cancellationToken);
```

`IStarlingRetryStore` owns durable state transitions (`Pending → Claimed → Succeeded`, `Rescheduled`, or `DeadLettered`) and idempotency. `StarlingBalancer.Retries.Redis` makes those transitions atomic across instances. `StarlingBalancer.Retries.PangoLease` reserves a candidate capacity slot for the whole handler execution and exposes its fencing token through `RetryExecutionContext`; it is not a queue lock. `StarlingBalancer.Retries.CrowCast` only announces new work to wake peer workers — Redis remains the authority, so gossip loss or duplication cannot duplicate execution.

The runnable [`Starling.Samples.Retries`](samples/Starling.Samples.Retries) demonstrates a controlled no-target result being rescheduled and assigned once a dynamic candidate becomes available.

Stochastic strategies depend on `IRandomSource`, which is registered automatically and can be replaced for deterministic tests or host-specific randomness.

## Boundaries

Starling deliberately does not execute work, persist assignments, poll health checks, discover infrastructure, make HTTP calls, or require a database, cache, or DI container. Those behaviors remain in application code or optional integrations.

## Quality gates

Every Starling package maintains 100% line and branch coverage on `net8.0`, `net9.0`, and `net10.0`. Tests are intentionally small and behavior-focused; the separate functional suite validates capacity distribution, affinity, live-health routing, priority failover, and controlled no-selection outcomes through complete DI profiles.

`Starling.IntegrationTests` uses a real Redis instance for state compare-and-set, atomic retry claims, and PangoLease capacity claims across independent DI containers, plus a running CrowCast host with a loopback transport. Set `STARLING_REDIS_CONNECTION` before running it locally; CI supplies Redis as a service. `Starling.Samples.FunctionalTests` executes the Tickets and Retries console samples and starts the Dashboard host, validating its page and live map API.

## License

MIT. See [LICENSE](LICENSE).
