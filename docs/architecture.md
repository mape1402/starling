# Starling architecture

## Purpose

Starling is a selection engine, not a reverse proxy, scheduler, service-discovery system, or persistence layer. A selection has one responsibility: choose one eligible candidate from one evaluated candidate snapshot.

## Core model

The dependency-free `Starling` package provides:

1. `Candidate<TCandidate>` with a stable identifier, application value, base weight, and base priority.
2. `CandidateSet<TCandidate>` with a logical `Scope` for independent state partitions.
3. `SelectionRequest<TContext, TCandidate>` with the workload and optional affinity key.
4. `SelectionPipeline<TContext, TCandidate>`, which filters candidates and resolves effective weight, priority, and metrics before invoking a strategy.
5. `CandidateMetrics`, an application-owned observation containing active assignments, load, latency, and error rate.
6. Strategy and state-store contracts with no infrastructure dependencies.

The pipeline sorts evaluated candidates by identifier before selection. This makes deterministic algorithms reproducible despite resolver enumeration order. Its snapshot identity tracks candidate membership, so stateful rotation survives a dynamic weight update but resets when a candidate joins or leaves.

`CandidateMetrics` describes observations; it does not prescribe collection. A host can calculate active assignments from an in-memory tracker, load from a queue depth, latency from telemetry, and error rate from its own reliability window. Starling never starts that collection work itself.

## DI profile model

The `Starling.DependencyInjection` package turns one operation into a strongly typed profile:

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

Hash, random, priority, and metrics strategies are stateless from Starling's perspective. Their operational state belongs in application resolvers, not in the strategy itself.

## Extension guidance

- Add a profile marker type for every distinct business operation.
- Put candidate retrieval in `ICandidateResolver`; batch data access there to avoid per-candidate I/O.
- Keep eligibility and evaluation resolvers pure and fast; cache or collect external observations outside a strategy.
- Use `ISelectionStrategyResolver` when the strategy depends on context; use `UseStrategy<TStrategy>()` when it is fixed.
- Keep execution, assignment persistence, retries, and health polling outside Starling.

## Verification strategy

Unit tests are granular: one behavior, validation rule, state transition, or algorithm property per test. The core and DI test projects enforce 100% line and branch coverage independently on every target framework.

`Starling.FunctionalTests` is intentionally separate from that gate. It exercises application-shaped workflows end to end: DI module registration, scoped workload services, candidate resolution, eligibility, weighted distribution, affinity, live-health routing, priority failover, provider-neutral telemetry emission, optimistic state updates, and a no-eligible-candidate outcome.
