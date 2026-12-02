# Starling architecture

## Purpose

Starling is a selection engine, not a reverse proxy, scheduler, service discovery system, or persistence layer. A selection has one responsibility: choose one eligible candidate from a candidate snapshot.

## Layers

### `Starling`

The core package has no infrastructure dependencies. It provides:

- `Candidate<TCandidate>` with a stable identifier, application value, and base weight.
- `CandidateSet<TCandidate>` with a logical `Scope` for independent state partitions.
- `SelectionPipeline<TContext, TCandidate>`, which filters candidates, resolves effective weights, and invokes a strategy.
- `RoundRobinStrategy` and `SmoothWeightedRoundRobinStrategy`.
- `ISelectionStateStore`, an optimistic compare-and-set state contract.

The core can be used directly when a host does not use dependency injection.

### `Starling.DependencyInjection`

The integration package turns one balancing operation into a strongly typed profile:

```text
TProfile + TContext + TCandidate
```

Each profile resolves its collaborators independently:

1. `ICandidateResolver` loads the candidate set and assigns its scope.
2. All `IProfileCandidateEligibility` implementations remove ineligible candidates.
3. `IProfileCandidateWeightResolver` computes a positive effective weight.
4. `ISelectionStrategyResolver` selects the algorithm for that invocation.
5. The core pipeline returns a `SelectionResult`.

This keeps client code limited to `SelectAsync(context)`. It also permits ten different operations to use ten unrelated candidate sources and strategies without exposing configuration at call sites.

## State and multiple processes

Stateful strategies use this identity:

```text
profile id + strategy name + candidate-set scope
```

The default in-memory store is thread-safe inside one process. It intentionally does not claim fairness across independent processes.

For a shared pool used by multiple processes, register an `ISelectionStateStore` implementation backed by infrastructure that supports atomic compare-and-set updates. A simple read followed by a write is not sufficient because concurrent processes can select the same state transition.

Membership changes are detected by the ordered candidate identifiers and reset strategy state. Effective weights may vary per workload without resetting the pool, which preserves smooth distribution across changing workload context.

## Extension guidance

- Add a profile marker type for every distinct business operation.
- Put candidate retrieval in `ICandidateResolver`; batch data access there to avoid per-candidate I/O.
- Keep eligibility and weight evaluation pure and fast.
- Use `ISelectionStrategyResolver` when the strategy depends on context; use `UseStrategy<TStrategy>()` when it is fixed.
- Keep execution, assignment persistence, and retries outside Starling.

## Verification strategy

Unit tests are kept granular: one behavior, validation rule, state transition, or algorithm property per test. The core and DI test projects enforce 100% line and branch coverage independently on every target framework.

`Starling.FunctionalTests` is intentionally separate from that gate. It exercises an application-shaped workflow end to end: DI module registration, scoped workload services, candidate resolution, eligibility, weighted distribution, optimistic state updates, and a no-eligible-candidate outcome.
