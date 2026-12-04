# Starling architecture

## Purpose

Starling is a selection engine, not a reverse proxy, scheduler, service-discovery system, or persistence layer. A selection has one responsibility: choose one eligible candidate from one evaluated candidate snapshot.

## Core model

The dependency-free `StarlingBalancer` package provides:

1. `Candidate<TCandidate>` with a stable identifier, application value, base weight, and base priority.
2. `CandidateSet<TCandidate>` with a logical `Scope` for independent state partitions.
3. `SelectionRequest<TContext, TCandidate>` with the workload and optional affinity key.
4. `SelectionPipeline<TContext, TCandidate>`, which filters candidates and resolves effective weight, priority, and metrics before invoking a strategy.
5. `CandidateMetrics`, an application-owned observation containing active assignments, load, latency, and error rate.
6. Strategy and state-store contracts with no infrastructure dependencies.

The pipeline sorts evaluated candidates by identifier before selection. This makes deterministic algorithms reproducible despite resolver enumeration order. Its snapshot identity tracks candidate membership, so stateful rotation survives a dynamic weight update but resets when a candidate joins or leaves.

`CandidateMetrics` describes observations; it does not prescribe collection. A host can calculate active assignments from an in-memory tracker, load from a queue depth, latency from telemetry, and error rate from its own reliability window. Starling never starts that collection work itself.

## DI profile model

The `StarlingBalancer.DependencyInjection` package turns one operation into a strongly typed profile:

```text
TProfile + TContext + TCandidate
```

Each profile resolves its collaborators independently:

1. `ICandidateResolver` loads the candidate set and assigns its state scope.
2. All `IProfileCandidateEligibility` implementations remove ineligible candidates.
3. `IProfileCandidateWeightResolver` calculates a positive effective weight.
4. `IProfileCandidatePriorityResolver` derives a failover priority.
5. `IProfileCandidateMetricsResolver` supplies live application observations.
6. `IProfileSelectionKeyResolver` derives the workload affinity key.
7. `ISelectionStrategyResolver` selects the algorithm for that invocation.
8. The core pipeline returns a `SelectionResult`.

The client receives only `ILoadBalancer<TProfile, TContext, TCandidate>` and calls `SelectAsync(context)`. A profile marker type lets one host configure unrelated operations without runtime string identifiers or service location in client code. Defaults preserve the candidate base priority, use empty metrics, and use the candidate-set scope as the affinity key; applications opt into richer behavior only when a strategy needs it.

## Telemetry boundary

Selection metrics and selection telemetry are separate concerns:

- `CandidateMetrics` is decision input supplied before the strategy runs.
- `SelectionTelemetry<TContext, TCandidate>` is a completed-attempt event supplied after the pipeline finishes.

The telemetry event carries the original request, immutable evaluated candidates, the eligible-membership `SnapshotId` when selection reached a candidate snapshot, strategy name, result or exception, outcome, completion time, and duration. The core accepts `ISelectionTelemetrySink<TContext, TCandidate>`; DI profiles expose the equivalent `IProfileSelectionTelemetrySink<TProfile, TContext, TCandidate>` through `AddTelemetrySink<TSink>()`.

There is intentionally no built-in backend adapter. A future package can map the neutral event into traces, logs, meters, counters, histograms, or audit events without changing the core contracts. The pipeline catches sink failures so a telemetry outage cannot modify routing behavior. Adapter authors decide which workload values are safe to expose and which dimensions have acceptable cardinality.

`Starling.Samples.Dashboard` demonstrates a UI adapter boundary. Its in-memory map projects only `profile + scope + candidateId`, strategy outcome, evaluated metrics, and snapshot membership; it does not publish application contexts or affinity keys. Candidate disappearance is first shown as `stale` and then expired, while a still-supplied but ineligible candidate remains `filtered`. This preserves map identity under dynamic candidate resolution without claiming that the UI is part of the balancing engine.

## Strategy families

- Rotation: Round Robin and Smooth Weighted Round Robin are stateful and require an atomic state store for cross-process fairness.
- Sampling: Random and Weighted Random use `IRandomSource`; Power of Two Choices samples only two candidates before comparing their normalized observed load.
- Affinity: Rendezvous Hash provides weighted key affinity with graceful membership changes. Consistent Hash uses a weighted virtual-node ring when ring semantics are preferred.
- Observed load: Least Active, Least Load, and Adaptive Least Load consume `CandidateMetrics`. Adaptive Least Load combines load, active assignments, latency, and error rate, then normalizes by effective capacity.
- Failover: Priority Failover chooses the lowest evaluated priority among currently eligible candidates; eligibility decides whether a primary is actually available.

## State and multiple processes

Stateful strategies use this identity:

```text
profile id + strategy name + candidate-set scope
```

The default in-memory store is thread-safe inside one process. It intentionally does not claim fairness across independent processes.

For a shared pool used by multiple processes, register an `ISelectionStateStore` implementation backed by infrastructure that supports atomic compare-and-set updates. A simple read followed by a write is not sufficient because concurrent processes can select the same state transition.

`StarlingBalancer.Redis` is the first distributed implementation. It uses Redis Lua compare-and-set operations for the same version semantics as the in-memory store. Redis connection configuration remains owned by StackExchange.Redis registration; `.UseRedis()` only installs Starling's state-store adapter.

## Distributed capacity claims

Selection-state fairness and candidate capacity are separate concerns. A distributed cursor prevents independent replicas from advancing the same round-robin transition, but it cannot stop several replicas from simultaneously observing a low-load candidate.

`StarlingBalancer.PangoLease` adds `IPangoLeaseLoadBalancer<TProfile, TContext, TCandidate>`. It selects a candidate, attempts a PangoLease slot claim, excludes candidates whose capacity is exhausted, and returns the held lease with the selection. The caller owns that lease for the protected work and must release it through `await using` or explicitly. A custom `IPangoLeaseCandidateReservationResolver` defines the resource and capacity; Starling never treats a routing weight as a concurrency limit.

The extension requires a preconfigured `IPangoLeaseProvider`. It does not configure PangoLease or choose a provider. Fencing tokens must reach the system that persists or executes the assignment so a stale lease holder can be rejected.

The current claim adapter protects capacity. Stateful strategies may advance their local proposal before a rejected candidate is excluded, so rejected capacity attempts are visible as skipped rotation turns rather than completed work assignments. A future proposal/commit strategy protocol can make cursor advancement transactional with the claim without changing the existing selection contract.

## CrowCast advisory invalidation

`StarlingBalancer.CrowCast` publishes and consumes compact candidate-set invalidation messages. It is useful for refreshing local resolver caches after topology or capacity configuration changes. Its message contracts are registered through `CrowCastBuilder.AddStarlingMessages()`, while `.UseCrowCast()` only registers Starling adapters against an existing `ICrowCast`.

CrowCast does not decide capacity, state, ownership, or retry order. Its eventual-delivery semantics mean that PangoLease and the state-store backend remain authoritative during a partition or a missed message.

## Durable retry orchestration

`StarlingBalancer.Retries` is an opt-in execution extension layered on top of a normal profile. The application registers an `IStarlingRetryHandler` and an `IRetryPolicy`, then enqueues context with a stable idempotency key through `IStarlingRetryDispatcher`. A worker persists the state transition, selects a candidate, optionally holds a PangoLease reservation for the handler lifetime, and completes, reschedules, or dead-letters the work.

The in-memory store is useful for local processes and tests. `StarlingBalancer.Retries.Redis` uses atomic Lua transitions for idempotent scheduling, claims, lease expiry recovery, completion, rescheduling, and dead-lettering across replicas. `StarlingBalancer.Retries.CrowCast` is advisory only: it wakes peer workers after scheduling but never carries payloads or becomes the source of truth. `StarlingBalancer.Retries.PangoLease` protects the selected execution capacity and exposes the fencing token to the handler.

Retry telemetry is provider-neutral and sink failures cannot change durable retry behavior. Dynamic candidate rosters therefore remain application-owned: a no-target selection is persisted and the policy decides when to try again after the roster changes.

Hash, random, priority, and metrics strategies are stateless from Starling's perspective. Their operational state belongs in application resolvers, not in the strategy itself.

## Extension guidance

- Add a profile marker type for every distinct business operation.
- Put candidate retrieval in `ICandidateResolver`; batch data access there to avoid per-candidate I/O.
- Keep eligibility and evaluation resolvers pure and fast; cache or collect external observations outside a strategy.
- Use `ISelectionStrategyResolver` when the strategy depends on context; use `UseStrategy<TStrategy>()` when it is fixed.
- Keep the business operation, assignment persistence, and health polling in application code; use `StarlingBalancer.Retries` when durable retry coordination is needed.

## Verification strategy

Unit tests are granular: one behavior, validation rule, state transition, or algorithm property per test. Every Starling package enforces 100% line and branch coverage independently on every target framework.

`Starling.FunctionalTests` is intentionally separate from that gate. It exercises application-shaped workflows end to end: DI module registration, scoped workload services, candidate resolution, eligibility, weighted distribution, affinity, live-health routing, priority failover, provider-neutral telemetry emission, optimistic state updates, and a no-eligible-candidate outcome.

`Starling.IntegrationTests` is also separate from coverage. It validates real Redis compare-and-set state, atomic retry claims, distributed PangoLease capacity claims across independent service providers, and Starling plus retry notification delivery through a started CrowCast host. `Starling.Samples.FunctionalTests` executes the Tickets and Retries executables and starts the Dashboard sample through its HTTP host.
